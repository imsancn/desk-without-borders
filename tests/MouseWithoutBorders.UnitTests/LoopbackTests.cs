using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using Clipboard = MouseWithoutBorders.Core.Clipboard;

namespace MouseWithoutBorders.UnitTests;

internal static partial class Program
{
    private const int MiB = 1024 * 1024;
    private const int FileBytes = 100 * MiB;

    // No discovery or configured DWB port. Only connect the two ends of this
    // test process, on a kernel-assigned loopback port with a temporary key.
    private sealed class Loopback : IDisposable
    {
        internal readonly AuthenticatedStream Sender;
        internal readonly AuthenticatedStream Receiver;

        internal Loopback(bool bulk, bool smallWindow = false)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            client.Connect(listener.LocalEndpoint);
            var server = listener.AcceptSocket();
            foreach (var socket in new[] { client, server })
            {
                if (bulk)
                {
                    socket.NoDelay = true;
                    socket.SendBufferSize = socket.ReceiveBufferSize = LatencyOptions.BulkBufferBytes;
                    socket.SendTimeout = 5000;
                }
                else
                {
                    SocketStuff.ConfigureMessageSocket(socket);
                }

                socket.ReceiveTimeout = 5000;
            }

            if (smallWindow)
            {
                server.ReceiveBufferSize = 4096;
            }

            string key = Guid.NewGuid().ToString("N");
            var open = Task.Run(() => AuthenticatedStream.Open(new NetworkStream(server, true), false, bulk, key));
            Sender = AuthenticatedStream.Open(new NetworkStream(client, true), true, bulk, key);
            Receiver = open.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            Sender.Dispose();
            Receiver.Dispose();
        }
    }

    private sealed class TimedFile(string path) : FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
        Common.NETWORK_STREAM_BUF_SIZE, FileOptions.SequentialScan)
    {
        internal readonly List<(long Tick, long Bytes)> Chunks = new();
        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = base.Read(buffer, offset, count);
            Chunks.Add((Stopwatch.GetTimestamp(), Position));
            return n;
        }
    }

    private static string Distribution(string name, long[] ticks)
    {
        Array.Sort(ticks);
        double Ms(double quantile) => ticks[(int)Math.Ceiling(quantile * ticks.Length) - 1] * 1000.0 / Stopwatch.Frequency;
        return $"{name} ms p50={Ms(0.50):F3} p95={Ms(0.95):F3} p99={Ms(0.99):F3} max={Ms(1):F3} >1ms={ticks.Count(t => t > Stopwatch.Frequency / 1000)}";
    }

    private static void LoopbackIdentification()
    {
        string key = Encryption.MyKey;
        try
        {
            Encryption.MyKey = Guid.NewGuid().ToString("N");
            Identify(IPAddress.Loopback, dualMode: false);
            if (Socket.OSSupportsIPv6)
            {
                Identify(IPAddress.IPv6Loopback, dualMode: false);
                Identify(IPAddress.Loopback, dualMode: true);
            }
        }
        finally
        {
            Encryption.MyKey = key;
        }

        static void Identify(IPAddress address, bool dualMode)
        {
            using var listener = new TcpListener(address, 0);
            listener.Start();
            using var client = new Socket(dualMode ? AddressFamily.InterNetworkV6 : address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            if (dualMode)
            {
                client.DualMode = true;
            }

            var endPoint = (IPEndPoint)listener.LocalEndpoint;
            client.Connect(dualMode ? address.MapToIPv6() : address, endPoint.Port);
            using var server = listener.AcceptSocket();
            SocketStuff.ConfigureMessageSocket(client);
            SocketStuff.ConfigureMessageSocket(server);
            using var fromClient = new TcpSk(true, client, SocketStatus.Connecting, "B");
            var open = Task.Run(() => SocketStuff.OpenMessageConnection(fromClient, "A", (ID)1));
            var prefix = new byte[4];
            Check(SocketStuff.TryReadProtocolPrefix(server, prefix, 5000, default));
            Check(prefix.AsSpan().SequenceEqual("MWB\x01"u8) && !prefix.SequenceEqual(PairingProtocol.MagicBytes));
            using var fromServer = new TcpSk(false, server, SocketStatus.Connecting, "A", initialPeerBytes: prefix);
            var peer = SocketStuff.OpenMessageConnection(fromServer, "B", (ID)2);
            var reply = open.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            Check(peer.Src == (ID)1 && peer.MachineName == "A" && reply.Src == (ID)2 && reply.MachineName == "B");
            fromClient.MessageStream.Write(Frame(Motion(22), 101));
            Check(SocketStuff.TcpReceiveData(fromServer, out _).Md.X == 22);
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            {
                TcpConnectionStats? stats = TcpConnectionStats.Read(client);
                Check(stats is { BytesOut: >= 50, BytesIn: > 0 }, "SIO_TCP_INFO did not report the connected stream");
                Console.WriteLine($"TCP_INFO TX={stats.Value.BytesOut} RX={stats.Value.BytesIn} retransmitted={stats.Value.BytesRetrans}");
            }

            // Retirement must unblock an outstanding read on this exact socket.
            using var reading = new ManualResetEventSlim();
            var stream = fromServer.MessageStream;
            var blocked = Task.Factory.StartNew(() =>
            {
                reading.Set();
                try
                {
                    stream.ReadByte();
                    return false;
                }
                catch (Exception error) when (error is IOException or SocketException or ObjectDisposedException)
                {
                    return true;
                }
            }, TaskCreationOptions.LongRunning);
            Check(reading.Wait(2000));
            fromServer.Retire();
            Check(blocked.Wait(2000) && blocked.Result && !fromServer.Available);
            Check(TcpConnectionStats.Read(server) == null);
            Console.WriteLine($"Identified {address.AddressFamily} (dual={dualMode}), prefix restored, read canceled");
        }
    }

    private static void LoopbackStalledReader()
    {
        // Stop reading one real TCP stream after authentication. Keep the
        // receive window small so the OS cannot absorb the entire copy.
        using var stopped = new Loopback(bulk: false, smallWindow: true);
        using var healthy = new Loopback(bulk: false);
        using var started = new ManualResetEventSlim();
        var failure = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var slow = new OutboundInputDispatcher((span, _) =>
        {
            started.Set();
            stopped.Sender.Write(span);
        }, error => failure.TrySetResult(error));
        Exception fastError = null;
        var fast = new OutboundInputDispatcher((span, _) => healthy.Sender.Write(span), e => fastError = e);
        try
        {
            var timer = Stopwatch.StartNew();
            Check(slow.EnqueueClipboard(new byte[ClipboardAssembler.MaxBytes], true, (ID)1));
            Check(started.Wait(2000));
            Check(slow.Enqueue(Key(), 1) && slow.Enqueue(Key(up: true), 1));
            var blocked = slow.FenceAsync();
            Check(!blocked.Wait(50), "The unread peer unexpectedly completed or failed early");

            const int count = 120;
            var reader = new MessageFrameReader();
            long begin = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++)
            {
                var move = Motion(i);
                move.Id = i + 1;
                move.Des = ID.ALL;
                Check(fast.Enqueue(move, 1), fastError?.Message);
            }

            for (int i = 0; i < count; i++)
            {
                var packet = reader.Read(healthy.Receiver);
                Check(packet.Id == i + 1 && packet.Md.X == i);
            }

            double delivered = Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
            Check(!blocked.IsCompleted && fastError == null, "Healthy peer waited for the stalled reader");
            var error = failure.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            Check(error.GetBaseException() is SocketException { SocketErrorCode: SocketError.TimedOut }, error.ToString());
            Check(!blocked.Result && slow.IsStopped && !stopped.Sender.CanWrite);
            Check(!slow.Enqueue(Key(), 2) && fast.FenceAsync().WaitAsync(TimeSpan.FromSeconds(2)).Result);
            Console.WriteLine($"Unread peer timed out after {timer.Elapsed.TotalMilliseconds:F1} ms; healthy peer delivered {count} frames in {delivered:F2} ms");
        }
        finally
        {
            slow.Stop();
            fast.Stop();
            stopped.Receiver.Dispose();
            Check(slow.Join(2000) && fast.Join(2000));
        }
    }

    private static void LoopbackClipboardMulticast()
    {
        // Use two independent TCP streams, one frozen copy, and real image
        // decoding. The simulated STA acknowledges writes without touching
        // the user's clipboard or injecting input.
        string text = "TXT" + string.Concat(Enumerable.Range(0, 1280).Select(n => n.ToString("D4")));
        using var encoded = new MemoryStream();
        using (var compression = new DeflateStream(encoded, CompressionLevel.Fastest, leaveOpen: true))
        {
            compression.Write(Encoding.Unicode.GetBytes(text));
        }

        byte[] compressed = encoded.ToArray();
        using var bitmap = new Bitmap(500, 256, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(499, 255, Color.Crimson);
        using var picture = new MemoryStream();
        bitmap.Save(picture, ImageFormat.Bmp);
        byte[] pixels = picture.ToArray();
        Check(pixels.Length >= 500 * 1024 && pixels.Length < 502 * 1024);

        using var first = new Loopback(bulk: false);
        using var second = new Loopback(bulk: false);
        Loopback[] links = [first, second];
        var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
        var writers = links.Select(link => new OutboundInputDispatcher(
            (span, _) => link.Sender.Write(span), errors.Enqueue)).ToArray();
        MessagePacket[] paste = [Key(vk: 17), Key(vk: 86), Key(up: true, vk: 86), Key(up: true, vk: 17)];
        try
        {
            var reads = links.Select(link => Task.Factory.StartNew(() => ReadCopies(link), TaskCreationOptions.LongRunning)).ToArray();
            foreach (byte[] bytes in new[] { compressed, pixels })
            {
                foreach (var writer in writers)
                {
                    Check(writer.EnqueueClipboard(bytes, bytes == pixels, (ID)1));
                }

                foreach (var key in paste)
                {
                    var packet = key;
                    packet.Id = Interlocked.Increment(ref Package.PackageID);
                    packet.Des = ID.ALL;
                    foreach (var writer in writers)
                    {
                        Check(writer.Enqueue(packet, 1));
                    }
                }
            }

            Check(Task.WaitAll(reads, 10000) && errors.IsEmpty, errors.FirstOrDefault()?.Message);
            Console.WriteLine($"2 recipients each decoded 10 KiB text and {pixels.Length} image bytes before paste");
        }
        finally
        {
            foreach (var writer in writers)
            {
                writer.Stop();
                Check(writer.Join(2000));
            }
        }

        void ReadCopies(Loopback link)
        {
            using var source = new TcpSk(false, null, SocketStatus.Connected, "A") { MachineId = 1, Peer = new() };
            Task applied = null;
            int copies = 0;
            int keys = 0;
            while (keys < 2 * paste.Length)
            {
                var packet = source.Frames.Read(link.Receiver);
                Check(packet.Src == (ID)1 && packet.Des == ID.ALL);
                if (!Receiver.AcceptMessage(packet, source, true, Commit))
                {
                    continue;
                }

                var expected = paste[keys % paste.Length];
                Check(copies == 1 + keys / paste.Length && packet.Type == PackageType.Keyboard);
                Check(packet.Kd.wVk == expected.Kd.wVk && packet.Kd.dwFlags == expected.Kd.dwFlags);
                if (keys % paste.Length == 1)
                {
                    Check(applied.IsCompletedSuccessfully, "Paste overtook the pending clipboard write");
                }

                keys++;
            }

            Check(copies == 2);
            Task Commit(MemoryStream content, bool image, long revision)
            {
                Check(keys == paste.Length * copies && image == (copies == 1));
                if (image)
                {
                    Check(content.GetBuffer().AsSpan(0, pixels.Length).SequenceEqual(pixels));
                    using var decoded = new Bitmap(content);
                    Check(decoded.GetPixel(499, 255).ToArgb() == Color.Crimson.ToArgb());
                }
                else
                {
                    Check(Clipboard.DecodeText(content) == text);
                }

                copies++;
                return applied = Task.Delay(25);
            }
        }
    }

    private static void LoopbackCrossTraffic()
    {
        // This stream is independent of both DWB ports and its pacing.
        // It exercises host contention only; loopback has no wireless link.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var incoming = new TcpClient(AddressFamily.InterNetwork);
        incoming.Connect((IPEndPoint)listener.LocalEndpoint);
        using var outgoing = listener.AcceptTcpClient();
        incoming.ReceiveTimeout = outgoing.SendTimeout = 5000;
        using var ready = new ManualResetEventSlim();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var receive = Task.Factory.StartNew(() =>
        {
            var stream = incoming.GetStream();
            byte[] bytes = new byte[64 * 1024];
            long total = 0;
            int n;
            while ((n = stream.Read(bytes)) > 0)
            {
                total += n;
            }

            return total;
        }, TaskCreationOptions.LongRunning);
        var send = Task.Factory.StartNew(() =>
        {
            byte[] block = new byte[64 * 1024];
            var stream = outgoing.GetStream();
            ready.Wait(stop.Token);
            long total = 0;
            while (!stop.IsCancellationRequested)
            {
                stream.Write(block);
                total += block.Length;
            }

            outgoing.Client.Shutdown(SocketShutdown.Send);
            return total;
        }, TaskCreationOptions.LongRunning);

        try
        {
            Console.WriteLine("Independent TCP load on loopback");
            SyntheticInput(new PeerSession(), ready);
            // Run both paths against the same independent stream. Keep
            // recovery time separate from the time spent stalled upstream.
            using var link = new Loopback(bulk: false);
            foreach (var (txBatch, rxBatch) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                MeasureBurstRecovery(link, txBatch, rxBatch);
            }
        }
        finally
        {
            stop.Cancel();
            Check(Task.WaitAll([send, receive], 6000));
        }

        Check(receive.Result > 0 && send.Result == receive.Result);
        Console.WriteLine($"Independent stream received {receive.Result / (double)MiB:F1} MiB");
    }

    private static void MeasureBurstRecovery(Loopback link, bool txBatch, bool rxBatch)
    {
        // Hold a writer until 192 moves and a click are pending. No user
        // input: model 0.40 ms per delta plus 0.20 ms per desktop call.
        const int count = 192;
        using var blocked = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        int writes = 0, injections = 0, delivered = 0;
        Exception failure = null;
        var writer = new OutboundInputDispatcher((bytes, _) =>
        {
            if (writes++ == 0)
            {
                blocked.Set();
                Check(release.Wait(2000));
            }

            link.Sender.Write(bytes);
        }, error => failure = error, batchMoves: txBatch);
        try
        {
            Check(writer.Enqueue(new MessagePacket { Type = PackageType.Hi }, 0) && blocked.Wait(2000));
            for (int i = 0; i < count; i++)
            {
                var move = Motion(i < count / 2 ? 1 : -1);
                move.Id = i + 1;
                Check(writer.Enqueue(move, 1, MoveKind.Relative));
            }

            Check(writer.Enqueue(Button(WM.WM_LBUTTONDOWN), 1) && writer.Enqueue(Button(WM.WM_LBUTTONUP), 1));
            var fence = writer.FenceAsync();
            var peer = new PeerSession();
            var reader = new MessageFrameReader();
            var cursor = new Point(500, 500);
            var bounds = new MyRectangle { Right = 1920, Bottom = 1080 };
            int Submit(ReadOnlySpan<MOUSEDATA> moves, bool relative)
            {
                injections++;
                long deadline = Stopwatch.GetTimestamp() + (2 * moves.Length + 1) * Stopwatch.Frequency / 5000;
                foreach (var move in moves)
                {
                    var native = InputSimulation.MoveInput64(move, relative);
                    Check(native.mi.dx == (delivered++ < count / 2 ? 1 : -1));
                    cursor.X += native.mi.dx;
                }

                while (Stopwatch.GetTimestamp() < deadline)
                {
                    System.Threading.Thread.SpinWait(16);
                }

                return moves.Length;
            }

            var group = new ReceivedMouseMoves(packets => SimulateMoves(packets, peer, ref cursor, bounds, Submit));

            long start = Stopwatch.GetTimestamp();
            release.Set();
            Check(reader.Read(link.Receiver).Type == PackageType.Hi);
            int seen = 0, clicks = 0;
            while (clicks < 2)
            {
                DATA item = reader.Read(link.Receiver);
                long drain = Stopwatch.GetTimestamp();
                int frames = 0;
                do
                {
                    if (item.Packet.IsMove)
                    {
                        Check(item.Id == ++seen);
                    }

                    if (!rxBatch || !group.TryQueue(item, (ID)1, (ID)2, link.Receiver.BufferedBytes))
                    {
                        if (item.Packet.IsMove)
                        {
                            Check(peer.Accept(item.Packet, Environment.TickCount64));
                            Submit(new ReadOnlySpan<MOUSEDATA>(in item.Md), true);
                        }
                        else
                        {
                            Check(delivered == count && cursor.X == 500, "Click overtook pending motion");
                            Check(item.Md.dwFlags == (clicks++ == 0 ? WM.WM_LBUTTONDOWN : WM.WM_LBUTTONUP));
                        }
                    }
                }
                while (++frames < MessageFrameReader.BatchLimit && Stopwatch.GetElapsedTime(drain).TotalMilliseconds < 2 &&
                    reader.TryReadBufferedMessage(link.Receiver, out item));
                group.Flush();
            }

            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Check(fence.WaitAsync(TimeSpan.FromSeconds(3)).Result && failure == null, failure?.ToString());
            Check(seen == count && delivered == count && clicks == 2);
            Check(writes == (txBatch ? 15 : count + 3));
            Check(rxBatch ? injections < count : injections == count);
            Console.WriteLine($"Recovery txBatch={txBatch} rxBatch={rxBatch}, 192 moves + click, TCP writes={writes}, simulated calls={injections}, tail={ms:F2} ms");
        }
        finally
        {
            release.Set();
            writer.Stop();
            Check(writer.Join(2000));
        }
    }

    private static Task<bool> RunTransfer(CancellationToken token, Func<bool> work)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Check(BulkTransfer.TryStart("DWB loopback bulk", token, () =>
        {
            try
            {
                completion.TrySetResult(work());
            }
            catch (Exception error)
            {
                completion.TrySetException(error);
            }
        }));

        return completion.Task;
    }

    private static void LoopbackTransfers()
    {
        string path = Path.Combine(AppContext.BaseDirectory, $"loopback-{Guid.NewGuid():N}");
        string destination = path + ".received";
        byte[] block = new byte[MiB];
        new Random(619).NextBytes(block);
        try
        {
            using (var file = File.Create(path))
            {
                for (int i = 0; i < FileBytes / block.Length; i++)
                {
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(block, i);
                    file.Write(block);
                }
            }

            foreach (bool withInput in new[] { false, true })
            {
                using var channels = new Loopback(bulk: true);
                using var source = new TimedFile(path);
                using var output = new ReceivedDestinationFile(destination, File.Delete, (temp, final) => File.Move(temp, final));
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                var peer = new PeerSession();
                var pacer = new TransferPacer(peer, stop.Token);
                int progress = 0;
                long end = 0;
                var receive = RunTransfer(stop.Token, () =>
                {
                    bool complete = Clipboard.ReceivePayload(channels.Receiver, null, FileBytes, () => progress++, output, stop.Token);
                    end = Stopwatch.GetTimestamp();
                    return complete;
                });
                using var ready = new ManualResetEventSlim();
                var write = RunTransfer(stop.Token, () =>
                {
                    ready.Wait(stop.Token);
                    SocketStuff.WriteClipboardPayload(channels.Sender, source, stop.Token, pacer);
                    channels.Sender.CompleteWriting();
                    return true;
                });

                long lastInput = 0;
                if (withInput)
                {
                    lastInput = SyntheticInput(peer, ready);
                }
                else
                {
                    ready.Set();
                }

                Check(Task.WaitAll([write, receive], 45000) && write.Result && receive.Result && progress > 0);
                var chunks = source.Chunks;
                double seconds = Stopwatch.GetElapsedTime(chunks[0].Tick, end).TotalSeconds;
                Console.WriteLine($"100 MiB {(withInput ? "with input" : "idle")} in {seconds:F3} s, {100 / seconds:F1} MiB/s, {progress} progress events");
                if (withInput)
                {
                    var active = chunks.LastOrDefault(c => c.Tick <= lastInput);
                    Console.WriteLine($"Source read {active.Bytes / (double)MiB:F1} MiB during input");
                    long resume = lastInput + Stopwatch.Frequency * TransferPacer.QuietMs / 1000;
                    var after = chunks.FirstOrDefault(c => c.Tick >= resume);
                    if (after.Tick > 0 && after.Bytes < FileBytes)
                    {
                        double remaining = (FileBytes - after.Bytes) / (double)MiB;
                        Console.WriteLine($"After quiet window: {remaining:F1} MiB at {remaining / Stopwatch.GetElapsedTime(after.Tick, end).TotalSeconds:F1} MiB/s");
                    }
                }

                using (var read = File.OpenRead(destination))
                {
                    Check(read.Length == FileBytes);
                    byte[] compare = new byte[block.Length];
                    while (read.Position < read.Length)
                    {
                        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(block, (int)(read.Position / MiB));
                        read.ReadExactly(compare);
                        Check(compare.AsSpan().SequenceEqual(block), "Payload corruption");
                    }
                }

                File.Delete(destination);
            }
        }
        finally
        {
            File.Delete(path);
            File.Delete(destination);
        }
    }

    private static long SyntheticInput(PeerSession peer, ManualResetEventSlim ready)
    {
        const int count = 1500;
        using var channels = new Loopback(bulk: false);
        var wait = new List<long>(count);
        var send = new List<long>(count);
        var started = new long[count];
        var delivery = new long[count];
        var offer = new long[count];
        int sent = 0;
        Exception fault = null;
        var writer = new OutboundInputDispatcher((frame, queued) =>
        {
            long time = Stopwatch.GetTimestamp();
            channels.Sender.Write(frame);
            if (sent > 0)
            {
                long duration = Stopwatch.GetTimestamp() - time;
                send.Add(duration);
                wait.Add(queued);
                if (Math.Max(queued, duration) >= Stopwatch.Frequency / 200)
                {
                    peer.MarkDelay();
                }
            }

            sent += frame.Length / Package.PACKAGE_SIZE;
        }, e => fault = e);
        try
        {
            using var warmed = new ManualResetEventSlim();
            var read = Task.Factory.StartNew(() =>
            {
                if (LatencyOptions.PrioritizeInput)
                {
                    System.Threading.Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;
                }

                var reader = new MessageFrameReader();
                Check(reader.Read(channels.Receiver).Id == -1);
                warmed.Set();
                for (int i = 0; i < count; i++)
                {
                    var packet = reader.Read(channels.Receiver);
                    delivery[i] = Stopwatch.GetTimestamp() - Volatile.Read(ref started[i]);
                    Check(packet.Id == i);
                    if (i % 50 < 2)
                    {
                        Check(packet.Md.dwFlags == (i % 50 == 0 ? WM.WM_LBUTTONDOWN : WM.WM_LBUTTONUP));
                    }
                    else
                    {
                        Check(packet.Md.X == 100001 && packet.Md.Y == -100002);
                    }
                }
            }, TaskCreationOptions.LongRunning);

            var warmup = Motion(0);
            warmup.Id = -1;
            Check(writer.Enqueue(warmup, 0) && warmed.Wait(3000));
            peer.MarkInput();
            ready.Set();
            long time = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++)
            {
                long target = time + i * Stopwatch.Frequency / 1000;
                while (Stopwatch.GetTimestamp() < target)
                {
                    System.Threading.Thread.SpinWait(32);
                }

                var item = (i % 50) switch
                {
                    0 => Button(WM.WM_LBUTTONDOWN),
                    1 => Button(WM.WM_LBUTTONUP),
                    _ => Motion(1, -2),
                };
                item.Id = i;
                peer.MarkInput();
                Volatile.Write(ref started[i], Stopwatch.GetTimestamp());
                Check(writer.Enqueue(item, 1, item.IsMove ? MoveKind.Relative : MoveKind.Absolute), fault?.Message);
                offer[i] = Stopwatch.GetTimestamp() - started[i];
            }

            long last = Stopwatch.GetTimestamp();
            Check(writer.FenceAsync().WaitAsync(TimeSpan.FromSeconds(5)).Result && read.Wait(5000) && sent == count + 1, fault?.Message);
            Console.WriteLine($"1 kHz synthetic input, {count} frames delivered in order, {send.Count} writes");
            Console.WriteLine(Distribution("Offer", offer));
            Console.WriteLine(Distribution("Queue", wait.ToArray()));
            Console.WriteLine(Distribution("Write", send.ToArray()));
            long tail = Math.Max(0, started[^1] + delivery[^1] - last);
            Console.WriteLine(Distribution("Enqueue to read", delivery));
            Console.WriteLine($"Release of final enqueue to last read {tail * 1000.0 / Stopwatch.Frequency:F3} ms");
            return last;
        }
        finally
        {
            ready.Set();
            writer.Stop();
            Check(writer.Join(2000));
        }
    }
}
