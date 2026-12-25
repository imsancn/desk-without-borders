using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;

namespace MouseWithoutBorders.UnitTests;

internal static partial class Program
{
    private static MessagePacket Motion(int x, int y = 0) => new()
    {
        Type = PackageType.Mouse, Src = (ID)1, Des = (ID)2,
        Md = new() { dwFlags = WM.WM_MOUSEMOVE, X = x, Y = y },
    };

    private static MessagePacket Button(int flag, int wheel = 0) => new()
    {
        Type = PackageType.Mouse, Src = (ID)1, Des = (ID)2,
        Md = new() { dwFlags = flag, WheelDelta = wheel },
    };

    private static MessagePacket Key(bool up = false, int vk = 65) => new()
    {
        Type = PackageType.Keyboard, Src = (ID)1, Des = (ID)2,
        Kd = new() { wVk = vk, dwFlags = up ? (int)WM.LLKHF.UP : 0 },
    };

    private sealed class Capture : IDisposable
    {
        internal readonly List<MessagePacket> Packets = new();
        internal readonly ManualResetEventSlim Start = new();
        internal readonly ManualResetEventSlim Continue = new();
        internal readonly ManualResetEventSlim Failed = new();
        internal readonly OutboundInputDispatcher Writer;
        internal Exception Error;
        internal int Calls;
        internal long MaxDelay;

        internal Capture(bool pause, bool merge = false)
        {
            if (!pause)
            {
                Continue.Set();
            }

            Writer = new OutboundInputDispatcher(Write, error =>
            {
                Error = error;
                Failed.Set();
            }, merge);
        }

        private void Write(ReadOnlySpan<byte> bytes, long delay)
        {
            Calls++;
            Start.Set();
            Check(Continue.Wait(10000), "Blocked fake transport timed out");
            MaxDelay = Math.Max(MaxDelay, delay);
            while (!bytes.IsEmpty)
            {
                int length = DATA.IsExtended((PackageType)bytes[0]) ? 64 : 32;
                var packet = new DATA();
                packet.ReadFrom(bytes[..length]);
                packet.Type = (PackageType)bytes[0];
                byte sum = 0;
                foreach (byte b in bytes[2..32])
                {
                    sum += b;
                }

                Check(bytes[1] == sum && BinaryPrimitives.ReadUInt16LittleEndian(bytes[2..]) == (ushort)(Encryption.MagicNumber >> 16));
                Packets.Add(packet.Packet);
                bytes = bytes[length..];
            }
        }

        internal void Flush()
        {
            Continue.Set();
            Check(Writer.FenceAsync().WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult(), Error?.ToString());
        }

        public void Dispose()
        {
            Writer.Stop();
            Continue.Set();
            Check(Writer.Join(2000), "Sender did not terminate");
        }
    }

    private static void DispatchOrder()
    {
        using var capture = new Capture(pause: true);
        var writer = capture.Writer;
        Check(writer.Enqueue(Motion(5, -3), 1, MoveKind.Relative));
        Check(capture.Start.Wait(2000));
        Check(writer.Enqueue(Motion(-5, 3), 1, MoveKind.Relative));
        var bounds = new MyRectangle { Left = -1920, Top = -40, Right = 0, Bottom = 1040 };
        var location = new MouseLocation((ID)2, 2, new Point(-960, 500), Pixels: true);
        Check(writer.EnqueueSwitch(location.Anchor(bounds), 2, notifyClipboard: true));
        Check(writer.Enqueue(Button(WM.WM_LBUTTONDOWN), 2));
        Check(writer.Enqueue(Motion(0, 3), 2, MoveKind.Relative));
        Check(writer.Enqueue(Button(WM.WM_LBUTTONUP), 2));
        Check(writer.Enqueue(Key(), 2));
        Check(writer.Enqueue(Key(up: true), 2));
        capture.Flush();
        var packets = capture.Packets;
        Check(packets.Count == 9);
        Check(packets[0].Md.X == 100005 && packets[0].Md.Y == -100003 && packets[1].Md.X == -100005);
        Check(packets[2].Type == PackageType.MachineSwitched && packets[3].IsMove && packets[3].Md.X == 32767);
        Check(packets[4].Md.dwFlags == WM.WM_LBUTTONDOWN && packets[6].Md.dwFlags == WM.WM_LBUTTONUP);
        Check(packets[5].Md.X == 100000 && packets[5].Md.Y == 100003);
        Check(packets[7].Kd.dwFlags == 0 && packets[8].Kd.dwFlags == (int)WM.LLKHF.UP);
        Check(capture.MaxDelay > 0 && writer.Merged == 0);
    }

    private static void MergeBoundaries()
    {
        using var capture = new Capture(pause: true, merge: true);
        var writer = capture.Writer;
        Check(writer.Enqueue(Key(up: true), 1));
        Check(capture.Start.Wait(2000));
        for (int i = 0; i < 8; i++)
        {
            Check(writer.Enqueue(Motion(i), 1, MoveKind.Anchor));
        }

        void Relative(int x, int y, long generation = 1) => Check(writer.Enqueue(Motion(x, y), generation, MoveKind.Relative));
        Relative(5, -3);
        Relative(5, -3);
        Relative(-10, 6);
        Relative(-1, 0);
        Relative(-1, 0, 2);
        Relative(-32767, 0, 2);
        Check(writer.Enqueue(Button(WM.WM_XBUTTONDOWN, 2), 2));
        Relative(1, 0, 2);
        Relative(2, 0, 2);
        Check(writer.Enqueue(Button(WM.WM_XBUTTONUP, 2), 2));
        Check(writer.Enqueue(Motion(10), 2) && writer.Enqueue(Motion(11), 2));
        capture.Flush();
        var packets = capture.Packets;
        Check(writer.Merged == 2 && packets.Count == 19, $"merged {writer.Merged}, total {packets.Count}");
        Check(packets[8].Md.X == 7 && packets[9].Md.X == 100010 && packets[9].Md.Y == -100006);
        Check(packets[10].Md.X == -100010 && packets[13].Md.X == -132767 && packets[^1].Md.X == 11);
    }

    private static void QueuedMoveRecords()
    {
        foreach (bool batch in new[] { false, true })
        {
            using var channels = new Channels();
            using var started = new ManualResetEventSlim();
            using var resume = new ManualResetEventSlim();
            List<int> records = [];
            List<MessagePacket> expected = [];
            Exception failure = null;
            ulong before = Package.PackageSent.Mouse;
            var writer = new OutboundInputDispatcher((bytes, _) =>
            {
                started.Set();
                Check(resume.Wait(3000));
                records.Add(bytes.Length / Package.PACKAGE_SIZE);
                channels.Sender.Write(bytes);
                SocketStuff.CountSentFrames(bytes);
            }, e => failure = e, batchMoves: batch);
            try
            {
                void Queue(MessagePacket packet, int generation, MoveKind kind = MoveKind.Absolute)
                {
                    packet.Id = expected.Count + 1;
                    Check(writer.Enqueue(packet, generation, kind));
                    if (kind == MoveKind.Relative)
                    {
                        packet.Md = Delta(packet.Md.X, packet.Md.Y).Md;
                    }

                    expected.Add(packet);
                }

                Queue(Motion(10, 20), 1);
                Check(started.Wait(2000), "First move waited for a batch");
                for (int i = 0; i < 24; i++)
                {
                    Queue(Motion(1 - i, i), i < 20 ? 1 : 2, MoveKind.Relative);
                }

                Queue(Motion(5), 2, MoveKind.Anchor);
                for (int i = 0; i < 4; i++)
                {
                    Queue(Motion(10 + i), 2);
                }

                Queue(Button(WM.WM_LBUTTONDOWN), 2);
                Queue(Button(WM.WM_LBUTTONUP), 2);
                Queue(Button(WM.WM_MOUSEWHEEL, 120), 2);
                Queue(Key(), 2);
                Queue(Key(up: true), 2);
                var fence = writer.FenceAsync();
                resume.Set();
                Check(fence.WaitAsync(TimeSpan.FromSeconds(5)).Result && failure == null, failure?.ToString());
                Check(Package.PackageSent.Mouse - before == (ulong)expected.Count - 2);
                Check(batch ? records.SequenceEqual([1, 16, 4, 4, 1, 4, 1, 1, 1, 1, 1]) : records.Count == expected.Count);

                // Like an older receiver, consume exactly one message per
                // read, regardless of how many share a transport record.
                byte[] frame = new byte[Package.PACKAGE_SIZE];
                foreach (var packet in expected)
                {
                    channels.Receiver.ReadExactly(frame);
                    SocketStuff.ProcessReceivedDataEx(frame);
                    var actual = new DATA(frame);
                    Check(actual.Id == packet.Id && actual.Type == packet.Type && actual.Md.Equals(packet.Md));
                }
            }
            finally
            {
                resume.Set();
                writer.Stop();
                Check(writer.Join(2000));
            }
        }
    }

    private static void SlowPeerIsolation()
    {
        using var slow = new Capture(pause: true);
        using var fast = new Capture(pause: false);
        var packet = Motion(1);
        packet.Des = ID.ALL;
        Check(slow.Writer.Enqueue(packet, 1));
        Check(slow.Start.Wait(2000));
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 120; i++)
        {
            packet.Md.X = i;
            Check(slow.Writer.Enqueue(packet, 1) && fast.Writer.Enqueue(packet, 1));
        }

        fast.Flush();
        Check(fast.Packets.Count == 120 && fast.Packets[^1].Md.X == 119 && slow.Packets.Count == 0);
        Console.WriteLine($"Healthy peer completed 120 messages in {timer.Elapsed.TotalMilliseconds:F2} ms with the other writer blocked");
        System.Threading.Thread.Sleep(500);
        slow.Writer.Stop();
        slow.Continue.Set();
        Check(slow.Writer.Join(2000) && slow.Packets.Count == 1 && !slow.Writer.Enqueue(packet, 1));
    }

    private static void ExpiredInput()
    {
        using var slow = new Capture(pause: true);
        Check(slow.Writer.Enqueue(new MessagePacket { Type = PackageType.Hi }, 0));
        Check(slow.Start.Wait(2000));
        Check(slow.Writer.Enqueue(Motion(15), 1));
        Check(slow.Writer.Enqueue(Button(WM.WM_LBUTTONDOWN), 1));
        Check(slow.Writer.Enqueue(Button(WM.WM_LBUTTONUP), 1));
        var fence = slow.Writer.FenceAsync();
        System.Threading.Thread.Sleep(OutboundInputDispatcher.MaxQueueAgeMs + 25);
        slow.Continue.Set();
        Check(slow.Failed.Wait(2000) && slow.Error is IOException && slow.Writer.IsStopped);
        Check(!fence.Result && slow.Packets.Count == 1 && slow.Packets[0].Type == PackageType.Hi);
    }

    private static void UnknownWrite()
    {
        int attempts = 0;
        using var stopped = new ManualResetEventSlim();
        var writer = new OutboundInputDispatcher((_, _) =>
        {
            Interlocked.Increment(ref attempts);
            throw new IOException("Write result unknown");
        }, _ => stopped.Set());
        try
        {
            Check(writer.Enqueue(Button(WM.WM_LBUTTONDOWN), 1));
            Check(stopped.Wait(2000) && !writer.Enqueue(Button(WM.WM_LBUTTONUP), 1));
            Check(!writer.FenceAsync().Result && attempts == 1);
        }
        finally
        {
            writer.Stop();
            Check(writer.Join(2000));
        }
    }

    private static void QueueExhaustion()
    {
        using var capture = new Capture(pause: true);
        var writer = capture.Writer;
        Check(writer.Enqueue(Key(), 1) && capture.Start.Wait(2000));
        var control = new MessagePacket { Type = PackageType.Hi };
        for (int i = 0; i < OutboundInputDispatcher.Capacity - 1; i++)
        {
            Check(writer.Enqueue(control, 1));
        }

        Check(writer.Enqueue(Key(), 1)); // Filtered repeat
        Check(writer.Enqueue(Key(up: true), 1));
        Check(!writer.Enqueue(control, 1));
        Check(capture.Failed.Wait(2000) && writer.IsStopped && capture.Error is IOException);
        Check(!writer.FenceAsync().Result);
    }

    private static void ClipboardScheduling()
    {
        using var capture = new Capture(pause: true);
        var writer = capture.Writer;
        byte[] image = new byte[ClipboardAssembler.MaxBytes];
        new Random(42).NextBytes(image);
        Check(!writer.EnqueueClipboard(new byte[image.Length + 1], true, (ID)1));
        Check(writer.EnqueueClipboard(image, true, (ID)1) && capture.Start.Wait(2000));
        for (int i = 0; i < 120; i++)
        {
            Check(writer.Enqueue(Motion(i), 7));
        }

        Check(writer.Enqueue(Key(), 7));
        Check(writer.EnqueueClipboard([4, 5, 6], false, (ID)1));
        capture.Flush();
        var assembler = new ClipboardAssembler();
        int interleaved = 0, commits = 0;
        foreach (var packet in capture.Packets)
        {
            if (packet.Type is PackageType.ClipboardImage or PackageType.ClipboardText)
            {
                assembler.Append(packet, 0, 0);
            }
            else if (packet.Type == PackageType.ClipboardDataEnd)
            {
                using var content = assembler.Complete(0, 0, out bool isImage);
                if (commits++ == 0)
                {
                    Check(isImage && content.GetBuffer().AsSpan(0, image.Length).SequenceEqual(image));
                }
                else
                {
                    Check(!isImage && content.GetBuffer()[0] == 4 && content.GetBuffer()[3] == 0);
                }
            }
            else if (commits == 0)
            {
                Check(packet.IsMove);
                interleaved++;
            }
        }

        Check(commits == 2 && interleaved == OutboundInputDispatcher.MaxInterleaved && interleaved < 101);
        Check(capture.Packets.Count(p => p.IsMove) == 120 && capture.Calls < 400);
    }

    private static void ScreenEdges()
    {
        var bounds = new MyRectangle { Left = -1920, Right = 1920, Top = -40, Bottom = 1040 };
        Point[] corners = [new(1920, -40), new(-1920, 1040)];
        Check(ScreenNavigation.EdgeAt(1918, 400, bounds, []) == ScreenEdge.None);
        Check(ScreenNavigation.EdgeAt(1919, 400, bounds, []) == ScreenEdge.Right);
        Check(ScreenNavigation.EdgeAt(-1920, 400, bounds, []) == ScreenEdge.Left);
        Check(ScreenNavigation.EdgeAt(50, -40, bounds, []) == ScreenEdge.Top);
        Check(ScreenNavigation.EdgeAt(50, 1039, bounds, []) == ScreenEdge.Bottom);
        Check(ScreenNavigation.EdgeAt(1919, -40, bounds, []) == ScreenEdge.Right);
        Check(ScreenNavigation.EdgeAt(1919, 59, bounds, corners) == ScreenEdge.None);
        Check(ScreenNavigation.EdgeAt(1919, 60, bounds, corners) == ScreenEdge.Right);
        Check(ScreenNavigation.EdgeAt(-1920, 1039, bounds, corners) == ScreenEdge.None);
        Check(ScreenNavigation.EdgeAt(0, 0, new MyRectangle(), corners) == ScreenEdge.None);
        // Reversing a relative delta cannot be folded to zero before edge detection.
        int x = Math.Clamp(1918 + 5, bounds.Left, bounds.Right - 1);
        Check(ScreenNavigation.EdgeAt(x, 500, bounds, corners) == ScreenEdge.Right);
        var position = ScreenNavigation.EntryPoint(ScreenEdge.Right, x, 500, bounds);
        Check(position.X == 2 * 65535 / 3840 && position.Y == 32767);
        var location = new MouseLocation((ID)2, 1, position, Pixels: false);
        Check(location.ToPixels(bounds).X == -1919 && location.Anchor(bounds).Md.Y == 32767);
        Check(ScreenNavigation.EntryPoint(ScreenEdge.Left, -1920, 500, bounds).X == 3838 * 65535 / 3840);
        Check(ScreenNavigation.EntryPoint(ScreenEdge.Top, 0, -40, bounds).Y == 1078 * 65535 / 1080);
        Check(ScreenNavigation.EntryPoint(ScreenEdge.Bottom, 0, 1039, bounds).Y == 2 * 65535 / 1080);
    }

    private static void ScreenMatrix()
    {
        ID a = (ID)1, b = (ID)2, c = (ID)3, d = (ID)4;
        ID[] slots = [a, ID.NONE, c, d];
        int Find(ID current, ScreenEdge direction, bool oneRow = true, bool wrap = false) =>
            ScreenNavigation.Neighbor(slots, current, direction, oneRow, wrap);

        Check(Find(a, ScreenEdge.Right) == 2 && Find(c, ScreenEdge.Left) == 0);
        Check(Find(d, ScreenEdge.Right) == -1 && Find(a, ScreenEdge.Left) == -1);
        Check(Find(d, ScreenEdge.Right, wrap: true) == 0 && Find(a, ScreenEdge.Left, wrap: true) == 3);
        Check(Find(c, ScreenEdge.Bottom, wrap: true) == -1 && Find(b, ScreenEdge.Left) == -1);
        Check(Find(a, ScreenEdge.Right, false) == 1); // Never skip a blank cell in a 2x2 layout.
        slots[1] = b;
        Check(Find(c, ScreenEdge.Right, false) == 3 && Find(b, ScreenEdge.Left, false) == 0);
        Check(Find(d, ScreenEdge.Top, false) == 1 && Find(a, ScreenEdge.Bottom, false) == 2);
        Check(Find(c, ScreenEdge.Left, false) == -1 && Find(b, ScreenEdge.Right, false) == -1);
        Check(Find(c, ScreenEdge.Left, false, true) == 3 && Find(b, ScreenEdge.Right, false, true) == 0);
        Check(Find(b, ScreenEdge.Top, false, true) == 3 && Find(c, ScreenEdge.Bottom, false, true) == 0);
        Check(Find(b, ScreenEdge.Top, false) == -1 && Find(c, ScreenEdge.Bottom, false) == -1);
        Check(Find(ID.ALL, ScreenEdge.Right) == -1);

        using var capture = new Capture(pause: false);
        using var route = new TcpSk(false, null, SocketStatus.Connected, " B ") { MachineId = 2, Peer = new(), Sender = capture.Writer };
        Check(ScreenNavigation.Resolve("a", a, "A", [route]) == a);
        Check(ScreenNavigation.Resolve("b", a, "A", [route]) == b);
        Check(route.Peer.TryRequestSwitch(100) && !route.Peer.TryRequestSwitch(199) && route.Peer.TryRequestSwitch(200));
        Check(new PeerSession().TryRequestSwitch(101));
        route.Retire();
        Check(ScreenNavigation.Resolve("b", a, "A", [route]) == ID.NONE && capture.Calls == 0);
    }

    private static void BroadcastGesture()
    {
        using var first = new Capture(pause: false);
        using var second = new Capture(pause: false);
        using var b = new TcpSk(true, null, SocketStatus.Connected, "B") { MachineId = 2, Peer = new(), Sender = first.Writer };
        using var c = new TcpSk(true, null, SocketStatus.Connected, "C") { MachineId = 3, Peer = new(), Sender = second.Writer };
        using var newer = new TcpSk(true, null, SocketStatus.Connected, "B") { MachineId = 2, Peer = new(), Sender = second.Writer };
        var session = new ControlSession(ID.ALL, 9, null);
        var model = new Microsoft.PowerToys.Settings.UI.Library.MouseWithoutBordersProperties();
        model.ReplaceMachineMatrixString(["A", " B ", "", ""]);
        var initial = new InputSettings(model);
        Check(session.BroadcastGesture(Motion(5), [b, c], initial) == null);
        Check(session.BroadcastGesture(Button(WM.WM_LBUTTONDOWN), [b, c], initial).SequenceEqual([b]));
        Check(session.BroadcastGesture(Key(), [b, c], initial).SequenceEqual([b]));
        b.Retire();

        // Both routes and the configured audience change during Ctrl+drag.
        model.ReplaceMachineMatrixString(["A", "B", "C", ""]);
        var changed = new InputSettings(model);
        Check(session.BroadcastGesture(Motion(4), [newer, c], changed).SequenceEqual([b]));
        Check(session.BroadcastGesture(Button(WM.WM_LBUTTONUP), [newer, c], changed).SequenceEqual([b]));
        Check(session.BroadcastGesture(Key(up: true), [newer, c], changed).SequenceEqual([b]));
        Check(session.BroadcastGesture(Motion(4), [newer, c], changed) == null);
        Check(session.BroadcastGesture(Key(), [newer, c], changed).SequenceEqual([newer, c]));
    }

    private static void PinnedControl()
    {
        using var first = new Capture(pause: false);
        using var second = new Capture(pause: false);
        using var primary = new TcpSk(true, null, SocketStatus.Connected, "B") { MachineId = 2, Peer = new(), Sender = first.Writer };
        using var partner = new TcpSk(false, null, SocketStatus.Connected, "B") { MachineId = 2, Peer = primary.Peer, Sender = second.Writer };
        using var replacement = new TcpSk(true, null, SocketStatus.Connected, "B") { MachineId = 2, Peer = new(), Sender = second.Writer };
        var original = new ControlSession((ID)2, 1, primary);
        var local = new ControlSession((ID)1, 2, null);
        var returned = new ControlSession((ID)2, 3, primary);
        Check(original.Allows(primary) && !original.Allows(partner) && !original.Allows(replacement));
        Check(original.IsCurrentPeer(partner) && !original.IsCurrentPeer(replacement));
        Check(!original.TryRecover(partner) && original.TryRecover(primary) && !original.TryRecover(primary));
        Check(!local.TryRecover(primary) && !ReferenceEquals(returned, original));
        primary.Retire();
        Check(!returned.IsCurrentPeer(partner) && !returned.Allows(replacement));
        var reconnected = new ControlSession((ID)2, 4, replacement);
        Check(!reconnected.TryRecover(primary) && reconnected.IsCurrentPeer(replacement));
    }

    private static void FirstEventAfterSwitch()
    {
        using var capture = new Capture(pause: false, merge: true);
        var anchor = Motion(32767, 32767);
        foreach (var packet in new[] { Key(), Button(WM.WM_MOUSEWHEEL, 120), Button(WM.WM_RBUTTONDOWN) })
        {
            Check(capture.Writer.EnqueueSwitch(anchor, 7, notifyClipboard: false));
            Check(capture.Writer.Enqueue(packet, 7));
        }

        capture.Flush();
        Check(capture.Packets.Count == 6);
        for (int i = 0; i < 6; i += 2)
        {
            var position = capture.Packets[i];
            Check(position.IsMove && position.Md.X == 32767 && position.Md.Y == 32767);
        }

        Check(capture.Packets[1].Type == PackageType.Keyboard && capture.Packets[3].Md.WheelDelta == 120 &&
            capture.Packets[5].Md.dwFlags == WM.WM_RBUTTONDOWN);
    }

    private static void ExplorerDragRelease()
    {
        using var source = new TcpSk(true, null, SocketStatus.Connected, "A") { Peer = new() };
        using var other = new TcpSk(true, null, SocketStatus.Connected, "B") { Peer = new() };
        var input = new InputState();
        var down = Button(WM.WM_LBUTTONDOWN);
        List<int> releases = [];
        bool Record(MessagePacket p)
        {
            Check(p.Md.dwFlags == WM.WM_LBUTTONUP);
            releases.Add(p.Id);
            return true;
        }

        down.Id = 1;
        input.Inject(source, down, _ => true);
        input.BeginExplorerDrag(other, 10);
        Check(input.Release(source, true, Record) == null && releases.SequenceEqual([1]));

        down.Id = 2;
        input.Inject(source, down, _ => true);
        input.BeginExplorerDrag(source, 20);
        var timeout = input.Release(source, true, Record);
        Check(timeout != null && releases.Count == 1);
        Check(input.EndExplorerDrag(20, Record) && !input.EndExplorerDrag(20, Record));

        down.Id = 3;
        input.Inject(source, down, _ => true);
        input.BeginExplorerDrag(source, 30);
        var newer = input.Release(source, true, Record);
        timeout();
        Check(!input.EndExplorerDrag(20, Record)); // Old helper after a new press.
        Check(releases.SequenceEqual([1, 2]));
        newer();
        Check(!input.EndExplorerDrag(30, Record) && releases.SequenceEqual([1, 2, 3]));

        down.Id = 4;
        input.Inject(source, down, _ => true);
        input.BeginExplorerDrag(source, 40);
        Check(input.Release(source, false, Record) == null && releases.SequenceEqual([1, 2, 3, 4]));
        Check(!input.EndExplorerDrag(40, Record));
    }

    private static void StickyRoutingAndRelease()
    {
        using var first = new Capture(pause: false);
        using var second = new Capture(pause: false);
        using var fromA = new TcpSk(false, null, SocketStatus.Connected, "A") { MachineId = 1, Peer = new(), Sender = first.Writer };
        using var toA = new TcpSk(true, null, SocketStatus.Connected, "A") { MachineId = 1, Peer = fromA.Peer, Sender = second.Writer };
        using var fromB = new TcpSk(false, null, SocketStatus.Connected, "B") { MachineId = 2, Peer = new(), Sender = second.Writer };
        var candidates = new[] { fromA, toA, fromB };
        var routes = SocketStuff.SelectRoutes([], candidates);
        Check(routes.Length == 2 && routes[0] == toA);
        Check(SocketStuff.SelectRoutes([fromA], candidates)[0] == fromA);
        var input = new InputState();
        List<MessagePacket> released = new();
        bool Record(MessagePacket p) { released.Add(p); return true; }
        input.Inject(fromA, Key(), _ => true);
        input.Inject(fromA, Key(vk: 66), _ => false);
        input.Inject(fromB, Key(vk: 67), _ => true);
        input.Inject(fromA, Button(WM.WM_XBUTTONDOWN, 2), _ => true);
        input.Inject(toA, Key(up: true), _ => true);
        fromA.Retire();
        input.Release(fromA, false, Record);
        Check(released.Count == 1 && released[0].Md.dwFlags == WM.WM_XBUTTONUP && released[0].Md.WheelDelta == 2);
        input.Release(toA, true, Record);
        Check(released.Count == 1);
        input.Release(fromB, true, Record);
        Check(released.Count == 2 && released[1].Kd.wVk == 67 && released[1].Kd.dwFlags == (int)WM.LLKHF.UP);
        Check(SocketStuff.SelectRoutes([fromA], candidates)[0] == toA);

    }
}
