using System.Diagnostics;
using System.Net.Sockets;
using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Settings.UI.Library.Utilities;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using AppSettings = MouseWithoutBorders.Class.Settings;
using Clipboard = MouseWithoutBorders.Core.Clipboard;

namespace MouseWithoutBorders.UnitTests;

internal static partial class Program
{
    private static void BulkPayloads()
    {
        byte[] bytes = new byte[1024 * 1024 + 1];
        new Random(19).NextBytes(bytes);
        foreach (bool file in new[] { false, true })
        {
            using var channels = new Channels(clipboard: true);
            using var input = new MemoryStream(bytes, writable: false);
            using var output = new MemoryStream();
            var pacer = new TransferPacer(new PeerSession(), CancellationToken.None);
            if (file)
            {
                SocketStuff.SendClipboardFilePayload(channels.Sender, input, null, pacer: pacer);
            }
            else
            {
                SocketStuff.SendClipboardMemoryPayload(channels.Sender, bytes, pacer: pacer);
            }

            long last = -1;
            Check(Clipboard.ReceivePayload(channels.Receiver, output, bytes.Length, () =>
            {
                Check(output.Length > last);
                last = output.Length;
            }));
            Check(last == bytes.Length && output.GetBuffer().AsSpan(0, bytes.Length).SequenceEqual(bytes));
        }

        using var empty = new Channels(clipboard: true);
        using var zero = new MemoryStream();
        SocketStuff.SendClipboardFilePayload(empty.Sender, zero, null);
        Check(Clipboard.ReceivePayload(empty.Receiver, zero, 0, () => { }));
    }

    private static void BulkCommitAndCancellation()
    {
        string path = Path.Combine(AppContext.BaseDirectory, $"test-{Guid.NewGuid():N}.bin");
        byte[] data = [1, 7, 3, 4, 5];
        try
        {
            foreach (int size in new[] { 4, 6, 5 })
            {
                using var channels = new Channels(clipboard: true);
                string staging;
                int reports = 0;
                using (var output = new ReceivedDestinationFile(path, File.Delete, (temp, final) => File.Move(temp, final)))
                {
                    staging = output.Stream.Name;
                    Check(File.Exists(staging));
                    channels.Sender.Write(data);
                    channels.Sender.CompleteWriting();
                    bool ok = Clipboard.ReceivePayload(channels.Receiver, null, size, () =>
                    {
                        Check(output.Stream.Length == size);
                        reports++;
                    }, output);
                    Check(ok == (size == data.Length) && reports == (ok ? 1 : 0));
                }

                Check(!File.Exists(staging) && File.Exists(path) == (size == data.Length));
            }

            Check(File.ReadAllBytes(path).SequenceEqual(data));
            using var cancel = new CancellationTokenSource();
            using var pair = new Channels(clipboard: true);
            using var staged = new ReceivedDestinationFile(path, File.Delete, (_, _) => throw new InvalidOperationException("Committed a canceled transfer"));
            pair.Sender.Write(data);
            pair.Sender.CompleteWriting();
            try
            {
                Clipboard.ReceivePayload(pair.Receiver, null, data.Length, cancel.Cancel, staged, cancel.Token);
                throw new InvalidOperationException("Cancellation ignored");
            }
            catch (OperationCanceledException)
            {
                Check(File.ReadAllBytes(path).SequenceEqual(data));
            }

            Check(!BulkTransfer.TryStart("canceled", cancel.Token, () => { }));
            try
            {
                SocketStuff.WriteClipboardPayload(pair.Sender, new MemoryStream(data), cancel.Token, null);
                throw new InvalidOperationException("Canceled producer read a new chunk");
            }
            catch (OperationCanceledException)
            {
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void PacingBudget()
    {
        var pacer = new TransferPacer(null, default);
        const int chunk = 64 * 1024;
        Check(pacer.Schedule(0, chunk, active: true, delayed: false) == 0);
        Check(pacer.Schedule(0, chunk, active: true, delayed: false) == 8);
        // A coarse 16 ms wakeup already paid for the second write.
        Check(pacer.Schedule(16, chunk, active: true, delayed: false) == 0);
        Check(pacer.Schedule(200, chunk, active: true, delayed: true) == 0);
        Check(pacer.Schedule(200, chunk, active: true, delayed: true) == 0);
        Check(pacer.Schedule(200, chunk, active: true, delayed: true) > 0);
        Check(pacer.Schedule(201, chunk, active: false, delayed: true) == 0);
        for (int i = 0; i < 200; i++)
        {
            Check(pacer.Schedule(202 + i, chunk, active: false, delayed: false) == 0);
        }

        var peer = new PeerSession();
        peer.MarkInput();
        using var cancel = new CancellationTokenSource();
        var real = new TransferPacer(peer, cancel.Token);
        cancel.Cancel();
        try
        {
            real.BeforeWrite(chunk);
            throw new InvalidOperationException("Canceled throttle not interrupted");
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static void BulkWorkerIsolation()
    {
        using var finished = new ManualResetEventSlim();
        bool correct = false;
        Check(BulkTransfer.TryStart("DWB test transfer", default, () =>
        {
            var worker = System.Threading.Thread.CurrentThread;
            correct = worker.IsBackground && !worker.IsThreadPoolThread &&
                worker.Priority == (LatencyOptions.PrioritizeInput ? ThreadPriority.BelowNormal : ThreadPriority.Normal) &&
                ExecutionContext.IsFlowSuppressed();
            finished.Set();
        }));
        Check(finished.Wait(3000) && correct);
        Check(Clipboard.ExecuteClipboardReceive(() =>
        {
            Check(!Clipboard.ExecuteClipboardReceive(() => throw new InvalidOperationException("Receive gate bypassed"), 0));
        }, 0));
        Check(Clipboard.ExecuteClipboardReceive(() => { }, 0));
    }

    private static void LatestUiOnly()
    {
        List<int> applied = new();
        Queue<Action> callbacks = new();
        object first = new(), next = new();
        void Post(object _, Action action) => callbacks.Enqueue(action);
        var update = new LatestUiUpdate<int>(applied.Add);
        for (int i = 0; i < 1000; i++)
        {
            update.Post(first, i, Post);
        }

        update.Post(first, int.MinValue, Post);
        Check(!update.IsIdle && callbacks.Count == 1);
        callbacks.Dequeue()();
        Check(applied.SequenceEqual([int.MinValue]) && update.IsIdle);
        update.Post(first, 1, Post);
        update.Post(next, 2, Post);
        callbacks.Dequeue()();
        callbacks.Dequeue()();
        Check(applied.SequenceEqual([int.MinValue, 2]) && update.IsIdle);
        update.Post(next, 3, (_, _) => throw new ObjectDisposedException("test"));
        Check(update.IsIdle);
    }

    private static void MessageSocketOptions()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        SocketStuff.ConfigureMessageSocket(socket);
        Check(socket.NoDelay && socket.SendTimeout == 500);
        Check(socket.SendBufferSize >= (LatencyOptions.TuneSendBuffer ? 16384 : 320000));
        Check(socket.ReceiveBufferSize >= (LatencyOptions.TuneBuffers ? 65536 : 320000));

        if (!LatencyOptions.Qos)
        {
            Check(SocketQos.TryAttach(socket) == null);
        }
    }

    private static void FileTransferCachePathTests()
    {
        // Validation: empty/whitespace
        Check(FileTransferPathHelper.TryValidateCustomPath(null, out string norm, out string err) && norm == string.Empty && err == null);
        Check(FileTransferPathHelper.TryValidateCustomPath("   ", out norm, out err) && norm == string.Empty && err == null);
        Check(FileTransferPathHelper.TryValidateCustomPath("\"\"", out norm, out err) && norm == string.Empty && err == null);

        // Validation: quotes, trailing slash, and drive root preservation
        Check(FileTransferPathHelper.TryValidateCustomPath(" \"D:\\Cache\\DWB\\\" ", out norm, out err) && norm == @"D:\Cache\DWB" && err == null);
        Check(FileTransferPathHelper.TryValidateCustomPath(@"D:\", out norm, out err) && norm == @"D:\" && err == null);

        // Validation: reject relative, UNC, device, wildcard, invalid chars
        Check(!FileTransferPathHelper.TryValidateCustomPath(@"relative\path", out _, out _));
        Check(!FileTransferPathHelper.TryValidateCustomPath(@"\\server\share\dir", out _, out _));
        Check(!FileTransferPathHelper.TryValidateCustomPath(@"\\.\NUL", out _, out _));
        Check(!FileTransferPathHelper.TryValidateCustomPath(@"D:\Bad*Path", out _, out _));
        Check(!FileTransferPathHelper.TryValidateCustomPath(@"D:\Bad?Path", out _, out _));
        Check(!FileTransferPathHelper.TryValidateCustomPath("D:\\Bad\0Path", out _, out _));

        // Resolution helpers
        string desktop = @"C:\Users\Test\Desktop";
        string programFiles = @"C:\Program Files";

        Check(FileTransferPathHelper.ResolveDragDropDirectory(string.Empty, () => desktop) == @"C:\Users\Test\Desktop\DWB\");
        Check(FileTransferPathHelper.ResolveDragDropDirectory(@"E:\Drops\", () => desktop) == @"E:\Drops\");
        Check(FileTransferPathHelper.ResolveClipboardCacheDirectory(string.Empty, isSystemDesktop: false, "DWB", () => programFiles, () => desktop) == @"C:\Users\Test\Desktop\DWB\ScreenCaptures\");
        Check(FileTransferPathHelper.ResolveClipboardCacheDirectory(@"E:\Drops\", isSystemDesktop: false, "DWB", () => programFiles, () => desktop) == @"E:\Drops\ClipboardCache\");
        // System desktop MUST ignore custom path for SocketStuff.SendFile security check.
        Check(FileTransferPathHelper.ResolveClipboardCacheDirectory(@"E:\Drops\", isSystemDesktop: true, "DWB", () => programFiles, () => desktop) == @"C:\Program Files\DWB\ScreenCaptures\");

        // Settings round-trip + legacy JSON missing FileTransferCachePath
        var io = new MemorySettings();
        var model = new MouseWithoutBordersSettings();
        var utils = new SettingsUtils(io);
        var settings = new AppSettings(utils, model, new PassthroughPairingKeyCodec());
        Check(settings.FileTransferCachePath == string.Empty);

        settings.FileTransferCachePath = " \"D:\\Transfers\\\" ";
        io.Release.Set();
        settings.SaveSettings(synchronous: true);
        var reloaded = utils.DeserializeSettings<MouseWithoutBordersSettings>(io.Json);
        Check(reloaded.Properties.FileTransferCachePath.Value == @"D:\Transfers");

        string legacyJson = """{"version":"1.0","name":"DWB","properties":{"TransferFile":{"value":true}}}""";
        var legacy = utils.DeserializeSettings<MouseWithoutBordersSettings>(legacyJson);
        settings.ApplyLoadedSettings(legacy, () => { }, () => { }, () => { }, () => { }, legacyJson);
        Check(settings.FileTransferCachePath == string.Empty);
    }

    private static void TransferProgressTests()
    {
        const long freq = 10_000_000; // 10 MHz synthetic clock
        List<TransferProgressSnapshot> events = [];
        void Handler(TransferProgressSnapshot s) => events.Add(s);

        TransferProgressTracker.Updated += Handler;
        try
        {
            int canceledCount = 0;
            using (var session = TransferProgressTracker.BeginSession(
                TransferDirection.Receiving,
                "PEER-PC",
                string.Empty,
                0,
                null,
                () => canceledCount++,
                startTicks: 0,
                frequency: freq))
            {
                Check(events.Count == 1 && events[0].Phase == TransferPhase.Connecting && events[0].ProgressRatio < 0 && events[0].CanCancel);

                session.UpdateMetadata("video.mp4", 1000, @"D:\Drops\", timestampTicks: 0);
                Check(events[^1].Phase == TransferPhase.Transferring && events[^1].FileName == "video.mp4" && events[^1].TotalBytes == 1000);

                int beforeThrottle = events.Count;
                // 0 bytes emits immediately (boundary).
                session.ReportBytes(0, timestampTicks: 0);
                Check(events.Count == beforeThrottle + 1);

                // Within 80ms window should be throttled.
                session.ReportBytes(100, timestampTicks: freq * 20 / 1000);
                Check(events.Count == beforeThrottle + 1);

                // After 200ms (>= 150ms speed window and >= 80ms emit window) emits with speed and ETA.
                session.ReportBytes(500, timestampTicks: freq * 200 / 1000);
                var mid = events[^1];
                Check(Math.Abs(mid.ProgressRatio - 0.5) < 0.001);
                Check(mid.BytesPerSecond > 2000 && mid.EstimatedRemaining.HasValue && mid.EstimatedRemaining.Value.TotalSeconds > 0);

                // Completion sets 100%, average speed, CanCancel == false.
                session.Complete(@"D:\Drops\", timestampTicks: freq * 500 / 1000);
                var done = events[^1];
                Check(done.Phase == TransferPhase.Completed && done.ProgressRatio == 1.0 && done.BytesTransferred == 1000 && !done.CanCancel && done.BytesPerSecond > 0);

                // RequestCancel after completion must be a no-op.
                Check(!TransferProgressTracker.RequestCancel(session.TransferId) && canceledCount == 0);
            }

            // Stale session cannot cancel or overwrite a newer session.
            int firstCanceled = 0, secondCanceled = 0;
            using var first = TransferProgressTracker.BeginSession(TransferDirection.Sending, "PC-A", "a.bin", 100, null, () => firstCanceled++, startTicks: 0, frequency: freq);
            using var second = TransferProgressTracker.BeginSession(TransferDirection.Sending, "PC-B", "b.bin", 200, null, () => secondCanceled++, startTicks: 0, frequency: freq);
            Check(!TransferProgressTracker.RequestCancel(first.TransferId) && firstCanceled == 0);
            first.ReportBytes(50, timestampTicks: freq);
            Check(events[^1].TransferId == second.TransferId);
            Check(TransferProgressTracker.RequestCancel(second.TransferId) && secondCanceled == 1);
            Check(!TransferProgressTracker.RequestCancel(second.TransferId) && secondCanceled == 1);
            second.Cancel();
            Check(events[^1].Phase == TransferPhase.Canceled && !events[^1].CanCancel);

            // Dispose on unfinished session transitions cleanly to Failed.
            var abandoned = TransferProgressTracker.BeginSession(TransferDirection.Receiving, "PC-C", "c.bin", 100, null, null, startTicks: 0, frequency: freq);
            abandoned.Dispose();
            Check(events[^1].TransferId == abandoned.TransferId && events[^1].Phase == TransferPhase.Failed && !events[^1].CanCancel);

            // Formatting checks
            Check(TransferProgressTracker.FormatBytes(512) == "512 B");
            Check(TransferProgressTracker.FormatBytes(2048) == "2.0 KB");
            Check(TransferProgressTracker.FormatBytes(5 * 1024 * 1024) == "5.0 MB");
            Check(TransferProgressTracker.FormatSpeed(0) == "--");
            Check(TransferProgressTracker.FormatSpeed(10 * 1024 * 1024) == "10.0 MB/s");

            // Loopback WriteClipboardPayload + ReceivePayload byte progress reporting
            byte[] payload = new byte[256 * 1024 + 17];
            new Random(42).NextBytes(payload);
            using var channels = new Channels(clipboard: true);
            using var input = new MemoryStream(payload, writable: false);
            using var output = new MemoryStream();
            long lastSent = -1;
            long lastReceived = -1;
            SocketStuff.SendClipboardFilePayload(channels.Sender, input, null, reportBytes: b => lastSent = b);
            Check(Clipboard.ReceivePayload(channels.Receiver, output, payload.Length, () => { }, reportBytes: b => lastReceived = b));
            Check(lastSent == payload.Length && lastReceived == payload.Length);
        }
        finally
        {
            TransferProgressTracker.Updated -= Handler;
        }
    }
}
