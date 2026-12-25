using System.Diagnostics;
using System.Net.Sockets;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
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
}
