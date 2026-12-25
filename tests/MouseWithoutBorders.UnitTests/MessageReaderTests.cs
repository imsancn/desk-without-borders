using System.Diagnostics;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;

namespace MouseWithoutBorders.UnitTests;

internal static partial class Program
{
    // One producer and one consumer. A read budget lets tests count exact
    // transport calls and model a TCP split at any byte of the next record.
    private sealed class Pipe : Stream
    {
        private readonly Queue<byte> data = new();
        private bool end;
        internal Pipe Other;
        internal int ReadCalls;
        internal int ReadBudget = int.MaxValue;
        internal int ShortRead = int.MaxValue;
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Length => throw new NotSupportedException();
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            ReadCalls++;
            if (ReadBudget == 0)
            {
                throw new InvalidOperationException("Unexpected transport read during a buffered drain");
            }

            lock (data)
            {
                while (data.Count == 0 && !end)
                {
                    Check(Monitor.Wait(data, 5000), "Transport starved");
                }

                int n = Math.Min(Math.Min(ReadBudget, ShortRead), Math.Min(data.Count, buffer.Length));
                for (int i = 0; i < n; i++)
                {
                    buffer[i] = data.Dequeue();
                }

                ReadBudget -= n;
                return n;
            }
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            lock (Other.data)
            {
                foreach (byte b in buffer)
                {
                    Other.data.Enqueue(b);
                }

                Monitor.PulseAll(Other.data);
            }
        }

        internal void EndAfter(int bytes)
        {
            lock (data)
            {
                byte[] keep = data.Take(bytes).ToArray();
                data.Clear();
                foreach (byte b in keep)
                {
                    data.Enqueue(b);
                }

                end = true;
                Monitor.PulseAll(data);
            }
        }
    }

    private sealed class Channels : IDisposable
    {
        internal readonly Pipe Input = new();
        internal readonly AuthenticatedStream Sender;
        internal readonly AuthenticatedStream Receiver;

        internal Channels(bool clipboard = false)
        {
            var output = new Pipe { Other = Input };
            Input.Other = output;
            const string fixture = "in-memory integration fixture";
            var other = Task.Run(() => AuthenticatedStream.Open(output, true, clipboard, fixture));
            Receiver = AuthenticatedStream.Open(Input, false, clipboard, fixture);
            Sender = other.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            Sender.Dispose();
            Receiver.Dispose();
        }
    }

    private static byte[] Frame(MessagePacket packet, int id)
    {
        packet.Id = id;
        byte[] bytes = new byte[packet.Length];
        packet.WriteTo(bytes);
        SocketStuff.PrepareMessageFrame(bytes);
        return bytes;
    }

    private static void BufferedCuts()
    {
        using var channels = new Channels();
        var input = channels.Input;
        var sender = channels.Sender;
        var receiver = channels.Receiver;
        var reader = new MessageFrameReader();
        var first = Frame(Motion(12), 55);
        var second = Frame(Key(), 56);
        var extended = new DATA { Type = PackageType.Heartbeat, MachineName = "DWB-READER" };
        var big = Frame(extended.Packet, 57);
        foreach (int cut in new[] { 0, 1, 2, 10, 49, 50 })
        {
            sender.Write(first);
            sender.Write(second);
            input.ReadBudget = 50 + cut;
            Check(reader.Read(receiver).Id == 55);
            int reads = input.ReadCalls;
            bool ready = reader.TryReadBufferedMessage(receiver, out DATA packet);
            Check(ready == (cut == 50) && reads == input.ReadCalls, $"cut {cut}");
            input.ReadBudget = int.MaxValue;
            packet ??= reader.Read(receiver);
            Check(packet.Id == 56 && packet.Type == PackageType.Keyboard);
        }

        foreach (int cut in new[] { 1, 49, 50, 51, 99, 100 })
        {
            sender.Write(first);
            sender.Write(big.AsSpan(0, 32));
            sender.Write(big.AsSpan(32));
            input.ReadBudget = 50 + cut;
            Check(reader.Read(receiver).Id == 55);
            int reads = input.ReadCalls;
            bool ready = reader.TryReadBufferedMessage(receiver, out DATA packet);
            Check(ready == (cut == 100) && reads == input.ReadCalls);
            if (cut is >= 50 and < 100)
            {
                Check(reader.BufferedBytes == 32);
            }

            input.ReadBudget = int.MaxValue;
            packet ??= reader.Read(receiver);
            Check(packet.Id == 57 && packet.MachineName == "DWB-READER");
        }

        input.ShortRead = 1;
        sender.Write(big[..11]);
        sender.Write(big[11..41]);
        sender.Write(big[41..]);
        Check(reader.Read(receiver).MachineName == "DWB-READER");
        sender.CompleteWriting();
        Check(receiver.Read(new byte[1]) == 0 && receiver.Read(new byte[1]) == 0);
    }

    private static void BurstDrain()
    {
        using var channels = new Channels();
        var reader = new MessageFrameReader();
        const int total = 1000;
        for (int i = 1; i <= total; i++)
        {
            var item = i == 64 ? Button(WM.WM_LBUTTONDOWN) : i == 65 ? Button(WM.WM_LBUTTONUP) : Motion(i);
            channels.Sender.Write(Frame(item, i));
        }

        int readsBefore = channels.Input.ReadCalls;
        int n = 0;
        while (n < total)
        {
            var packet = reader.Read(channels.Receiver);
            int reads = channels.Input.ReadCalls;
            int batch = 0;
            do
            {
                n++;
                Check(packet.Id == n && packet.Md.dwFlags == (n == 64 ? WM.WM_LBUTTONDOWN : n == 65 ? WM.WM_LBUTTONUP : WM.WM_MOUSEMOVE));
            }
            while (++batch < MessageFrameReader.BatchLimit && reader.TryReadBufferedMessage(channels.Receiver, out packet));
            Check(reads == channels.Input.ReadCalls && batch <= 64);
        }

        int calls = channels.Input.ReadCalls - readsBefore;
        Check(calls == 2 && n == total);
        Console.WriteLine($"Drained {n} pre-buffered frames with {calls} transport reads");
    }

    private static void TruncatedRecord()
    {
        foreach (int cut in new[] { 1, 10, 49 })
        {
            using var channels = new Channels();
            channels.Sender.Write(Frame(Motion(1), 50));
            channels.Input.EndAfter(cut);
            try
            {
                new MessageFrameReader().Read(channels.Receiver);
                throw new InvalidOperationException("Truncated record accepted");
            }
            catch (EndOfStreamException)
            {
                Check(!channels.Receiver.CanRead);
            }
        }

        using var pair = new Channels();
        var big = Frame(new MessagePacket { Type = PackageType.ClipboardText }, 4);
        pair.Sender.Write(big[..32]);
        pair.Sender.CompleteWriting();
        try
        {
            new MessageFrameReader().Read(pair.Receiver);
            throw new InvalidOperationException("Partial message accepted");
        }
        catch (EndOfStreamException)
        {
        }
    }

    private static void InterleavedMessageStream()
    {
        using var pair = new Channels();
        using var first = new TcpSk(true, null, SocketStatus.Connected, "A") { MachineId = 1, Peer = new() };
        using var second = new TcpSk(false, null, SocketStatus.Connected, "A") { MachineId = 1, Peer = first.Peer };
        int id = 0, commits = 0;
        var fragment = new MessagePacket { Type = PackageType.ClipboardText, Src = (ID)1, Des = ID.ALL };
        foreach (int count in new[] { 0, 100, 101, 1000 })
        {
            using var source = new MemoryStream();
            string value = "TXT" + string.Concat(Enumerable.Range(0, 2500).Select(n => n.ToString("D4")));
            using (var compressed = new System.IO.Compression.DeflateStream(source, System.IO.Compression.CompressionLevel.Fastest, true))
            {
                compressed.Write(System.Text.Encoding.Unicode.GetBytes(value));
            }

            byte[] bytes = source.ToArray();
            Check(bytes.Length > ClipboardAssembler.FragmentSize);
            int frames = 0;
            for (int at = 0; at < bytes.Length; at += ClipboardAssembler.FragmentSize)
            {
                fragment.SetFragment(bytes.AsSpan(at, Math.Min(ClipboardAssembler.FragmentSize, bytes.Length - at)));
                pair.Sender.Write(Frame(fragment, ++id));
                if (frames++ == 0)
                {
                    for (int i = 0; i < count; i++)
                    {
                        pair.Sender.Write(Frame(Motion(i), ++id));
                    }
                }
            }

            var end = new MessagePacket { Type = PackageType.ClipboardDataEnd, Src = (ID)1, Des = ID.ALL };
            pair.Sender.Write(Frame(end, ++id));
            int accepted = 0;
            int before = commits;
            Task Commit(MemoryStream data, bool image, long revision)
            {
                Check(!image && MouseWithoutBorders.Core.Clipboard.DecodeText(data) == value);
                commits++;
                return Task.CompletedTask;
            }

            for (int i = 0; i < frames + count + 1; i++)
            {
                var packet = first.Frames.Read(pair.Receiver);
                if (Receiver.AcceptMessage(packet, first, true, Commit))
                {
                    Check(packet.Packet.IsMove && packet.Md.X == accepted++);
                }

                // Simulate a delayed second copy of every frame from a legacy sender.
                Check(!Receiver.AcceptMessage(packet, second, true, Commit));
                Check(commits == before + (i == frames + count ? 1 : 0));
            }

            Check(accepted == count && commits == before + 1);
        }
    }

    private static void PasteOrdering()
    {
        using var source = new TcpSk(false, null, SocketStatus.Connected, "A") { MachineId = 1, Peer = new() };
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        source.Peer.TrackClipboardWrite(pending.Task);
        int id = 0;
        foreach (var message in new[] { Motion(10), Button(WM.WM_LBUTTONUP), Key(vk: 17), Key(up: true, vk: 86) })
        {
            var packet = new DATA { Packet = message, Id = ++id };
            Check(Receiver.AcceptMessage(packet, source, true, (_, _, _) => throw new InvalidOperationException()));
        }

        // None of these events should have consumed the pending write.
        // A stuck UI costs at most one bounded wait, and only this peer.
        Check(new PeerSession().WaitForPaste());
        Check(!source.Peer.WaitForPaste() && source.Peer.WaitForPaste());
        pending.SetResult();

        var write = Task.Delay(25);
        source.Peer.TrackClipboardWrite(write);
        var insert = new DATA { Packet = Key(vk: 45), Id = ++id };
        Check(Receiver.AcceptMessage(insert, source, true, (_, _, _) => throw new InvalidOperationException()));
        Check(write.IsCompletedSuccessfully);
    }

    private static void LegacyClipboardReader()
    {
        using var channels = new Channels();
        var sender = new OutboundInputDispatcher((span, _) => channels.Sender.Write(span), e => Console.Error.WriteLine(e));
        try
        {
            var random = new Random(9);
            byte[] frame = new byte[64];
            const int limit = ClipboardAssembler.MaxBytes;
            foreach (int size in new[] { 16383, 16384, 16385, limit - 1, limit, limit + 1 })
            {
                byte[] content = new byte[size];
                random.NextBytes(content);
                bool accepted = sender.EnqueueClipboard(content, true, (ID)1);
                Check(accepted == (size <= limit));
                if (!accepted)
                {
                    continue;
                }

                Check(sender.FenceAsync().WaitAsync(TimeSpan.FromSeconds(5)).Result);
                int fragments = (size + 47) / 48;
                using var copy = new MemoryStream();
                for (int i = 0; i <= fragments; i++)
                {
                    // Legacy framing reads header and extension separately.
                    channels.Receiver.ReadExactly(frame, 0, 32);
                    SocketStuff.ProcessReceivedDataEx(frame);
                    Check(DATA.IsExtended((PackageType)frame[0]));
                    channels.Receiver.ReadExactly(frame, 32, 32);
                    if (i == fragments)
                    {
                        Check((PackageType)frame[0] == PackageType.ClipboardDataEnd);
                        break;
                    }

                    Check((PackageType)frame[0] == PackageType.ClipboardImage);
                    copy.Write(frame, 16, 48);
                }

                Check(copy.Length == fragments * 48 && copy.GetBuffer().AsSpan(0, size).SequenceEqual(content));
                Check(!copy.GetBuffer().AsSpan(size, fragments * 48 - size).ContainsAnyExcept((byte)0));
            }
        }
        finally
        {
            sender.Stop();
            Check(sender.Join(1000));
        }
    }
}
