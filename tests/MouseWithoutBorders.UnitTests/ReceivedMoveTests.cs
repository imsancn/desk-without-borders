using System.Diagnostics;
using System.Drawing;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders.UnitTests;

internal static partial class Program
{
    private static MessagePacket Delta(int x, int y)
    {
        static int Encode(int n) => checked(n + (n < 0 ? -Event.MOVE_MOUSE_RELATIVE : Event.MOVE_MOUSE_RELATIVE));
        return Motion(Encode(x), Encode(y));
    }

    private static void DiagnosticIntervals()
    {
        Check(Common.Sk == null && !PerformanceDiagnostics.Enabled);
        PerformanceDiagnostics.ResetPeaks();
        PerformanceDiagnostics.SetEnabled(true);
        try
        {
            long ms = Stopwatch.Frequency / 1000;
            PerformanceDiagnostics.RecordTcpSend("peer", 392 * ms, 606 * ms, success: true, input: true);
            PerformanceDiagnostics.RecordRxSample("peer", 98254);
            Check(SpinWait.SpinUntil(() =>
            {
                var sample = PerformanceDiagnostics.GetSnapshot();
                return sample.History.Any(p => p.RxBacklogFrames == 1965) && sample.SendMaxMs == 392;
            }, 4000));
            PerformanceDiagnostics.RecordTcpSend("peer", ms, 0, success: true, input: true);
            Check(SpinWait.SpinUntil(() => PerformanceDiagnostics.GetSnapshot().History.Any(p => p.SendMaxMs == 1), 4000));
            var snap = PerformanceDiagnostics.GetSnapshot();
            Check(snap.CurrentRttMs == null && snap.SendMaxMs == 392 && snap.SendQueueWaitMaxMs == 606);
            Check(snap.IntervalSendMaxMs <= 1 && snap.RxBacklogFrames == 0 && snap.MaxRxBacklogFrames == 1965);
            Check(snap.History[^1].RxBacklogFrames == 0);
        }
        finally
        {
            PerformanceDiagnostics.SetEnabled(false);
            PerformanceDiagnostics.ResetPeaks();
        }

        var report = new PerformanceSnapshot
        {
            UsingWinRtInjector = true,
            Peers = [new PeerMetricSnapshot
            {
                MachineName = "sample-peer",
                RelativeMoves = 1965, AbsoluteMoves = 15682, CoalescedMoves = 14493, BatchedMoves = 1960, MoveBatches = 139, BatchFallbacks = 2,
                TcpConnections = [(true, default), (false, default)],
                ReceiveLatency = new(1, 0, 0.6, 0.6, 0.6, 0.6),
                ReceiveBatchLatency = new(1, 1, 3, 3, 3, 3),
            }],
        };
        var previous = LanguageManager.CurrentMode;
        try
        {
            foreach (var mode in new[] { AppLanguage.ZhCn, AppLanguage.EnUs })
            {
                LanguageManager.SetLanguage(mode);
                string text = report.FormatDiagnosticReport();
                Check(text.Contains("TCP C") && text.Contains("TCP S") && text.Contains("1965") && text.Contains("14493") && text.Contains("139"));
                Check(text.Contains("WinRT"));
                Check(text.Contains(mode == AppLanguage.ZhCn ? "整批" : "whole batch"));
            }
        }
        finally
        {
            LanguageManager.SetLanguage(previous);
        }
    }

    private static void MoveBatchOrder()
    {
        List<int> order = [];
        List<int> runs = [];
        var peer = new PeerSession();
        var buffer = new ReceivedMouseMoves(packets =>
        {
            runs.Add(packets.Length);
            foreach (var packet in packets)
            {
                Check(packet.Packet.IsMove && packet.Src == (ID)1 && packet.Des == (ID)2);
                Check(ReceivedMouseMoves.Relative(packet.Md) == ReceivedMouseMoves.Relative(packets[0].Md));
            }

            Span<MOUSEDATA> moves = stackalloc MOUSEDATA[ReceivedMouseMoves.Capacity];
            int n = Receiver.AcceptMoves(packets, peer, moves);
            for (int i = 0; i < n; i++)
            {
                order.Add(ReceivedMouseMoves.Relative(moves[i]) ? ReceivedMouseMoves.Decode(moves[i].X) : moves[i].X);
            }
        });

        void Offer(MessagePacket packet, int id, bool queued = true, int bytes = 1024)
        {
            var data = new DATA { Packet = packet, Id = id };
            bool buffered = buffer.TryQueue(data, (ID)1, (ID)2, bytes);
            Check(queued == buffered);
            if (!buffered)
            {
                order.Add(id);
            }
        }

        Offer(Motion(1), 1, false, 0);
        Check(order.SequenceEqual([1]), "Idle input was delayed");
        for (int i = 2; i <= 5; i++)
        {
            Offer(Delta(i, -1), i);
        }

        Offer(Delta(99, 1), 3); // A duplicate must not move the cursor.
        Offer(Motion(6), 6);
        Offer(Button(WM.WM_LBUTTONDOWN), 7, false);
        Offer(Motion(8), 8);
        Offer(Button(WM.WM_LBUTTONUP), 9, false);
        Offer(Delta(10, 0), 10);
        Offer(Key(), 11, false);
        Offer(Key(true), 12, false);
        Offer(Motion(13), 13);
        Offer(Button(WM.WM_MOUSEWHEEL, 120), 14, false);
        Offer(Delta(15, 2), 15);
        Offer(new MessagePacket { Type = PackageType.MachineSwitched }, 16, false);
        Offer(Motion(17), 17);
        Offer(new MessagePacket { Type = PackageType.ClipboardText }, 18, false);
        var other = Motion(19);
        other.Src = (ID)3;
        Offer(other, 19, false);
        var all = Motion(20);
        all.Des = ID.ALL;
        Offer(all, 20, false);
        Offer(Delta(21, 1), 21);
        buffer.Flush();
        buffer.Flush();
        Check(order.SequenceEqual(Enumerable.Range(1, 21)) && runs[0] == 5 && runs[1] == 1);
        Check(!peer.Accept(new MessagePacket { Type = PackageType.Mouse, Id = 5, Md = Delta(5, -1).Md }, Environment.TickCount64));

        using var a = new TcpSk(false, null, SocketStatus.Connected, "A") { Peer = peer };
        using var b = new TcpSk(true, null, SocketStatus.Connected, "A") { Peer = peer };
        var input = new InputState();
        Check(input.CanBatchMoves);
        input.Inject(a, Button(WM.WM_LBUTTONDOWN), _ => true);
        input.Inject(b, Key(vk: 17), _ => true);
        Check(!input.CanBatchMoves);
        input.Inject(b, Button(WM.WM_LBUTTONUP), _ => true);
        Check(!input.CanBatchMoves);
        input.Release(a, wholePeer: true, _ => true);
        Check(input.CanBatchMoves);
    }

    private static void MoveBatchEdges()
    {
        var bounds = new MyRectangle { Left = -1920, Right = 1920, Top = -100, Bottom = 1080 };
        MOUSEDATA[] moves = [Delta(1, 1).Md, Delta(0, 2).Md, Delta(1, 0).Md, Delta(-1, 1).Md];
        var middle = new Point(-500, 500);
        Check(ReceivedMouseMoves.InteriorRun(moves, middle, bounds) == 3);
        moves[2] = Delta(-1, 0).Md;
        Check(ReceivedMouseMoves.InteriorRun(moves, middle, bounds) == 2);
        moves[1] = Delta(0, -1).Md;
        Check(ReceivedMouseMoves.InteriorRun(moves, middle, bounds) == 1);
        foreach (var cursor in new[] { new Point(-1919, 500), new Point(1918, 500), new Point(0, -99), new Point(0, 1078) })
        {
            Check(ReceivedMouseMoves.InteriorRun(moves, cursor, bounds) == 0);
        }

        moves[0] = Motion(int.MinValue, int.MaxValue).Md;
        Check(ReceivedMouseMoves.InteriorRun(moves, middle, bounds) == 0);
        Check(ReceivedMouseMoves.InteriorRun(moves, middle, new MyRectangle()) == 0);
        Check(ReceivedMouseMoves.Relative(Delta(0, -2).Md) && !ReceivedMouseMoves.Relative(Motion(65535, 65535).Md));
    }

    private static void MoveBatchSubmission()
    {
        var bounds = new MyRectangle { Right = 1920, Bottom = 1080 };
        MOUSEDATA[] moves = [Delta(1, -1).Md, Delta(2, -2).Md, Delta(3, 0).Md, Delta(4, -4).Md];
        for (int result = 0; result <= moves.Length; result++)
        {
            List<int> delivered = [];
            int attempts = 0, fallbacks = 0;
            int Submit(ReadOnlySpan<MOUSEDATA> group, bool relative)
            {
                Check(relative && group.Length == (attempts++ == 0 ? moves.Length : 1));
                int accepted = group.Length > 1 ? result : 1;
                foreach (var move in group[..accepted])
                {
                    int i = delivered.Count;
                    var native = InputSimulation.MoveInput64(move, relative);
                    Check(native.type == 0 && native.mi.dwFlags == (int)NativeMethods.MOUSEEVENTF.MOVE);
                    Check(native.mi.dwExtraInfo == InputSimulation.InjectionMarker && native.mi.dy == (i == 2 ? 0 : -i - 1));
                    delivered.Add(native.mi.dx);
                }

                return accepted;
            }

            var pending = new ReceivedMouseMoves.Pending(moves);
            while (!pending.IsEmpty)
            {
                int sent = pending.SubmitNext(new Point(500, 500), bounds, Submit, out bool fallback);
                Check(sent >= 1);
                if (fallback)
                {
                    fallbacks++;
                }
            }

            Check(attempts == 1 + moves.Length - result && fallbacks == (result == moves.Length ? 0 : 1));
            Check(delivered.SequenceEqual([1, 2, 3, 4]));
        }

        var edge = new ReceivedMouseMoves.Pending(moves);
        int step = edge.SubmitNext(new Point(1918, 500), bounds, (group, _) =>
        {
            Check(group.Length == 1, "Batched at edge");
            return 0; // Even a rejected single move only gets one attempt.
        }, out bool failed);
        Check(!failed && step == 1);

        var absolute = new ReceivedMouseMoves.Pending([Motion(1).Md, Motion(2).Md, Motion(3).Md, Motion(4).Md]);
        Check(absolute.SubmitNext(default, bounds, (group, relative) =>
        {
            Check(!relative && group.Length == 1 && group[0].X == 4);
            return group.Length;
        }, out failed) == 4 && !failed && absolute.IsEmpty);

        var absolutePair = new ReceivedMouseMoves.Pending([Motion(10).Md, Motion(20).Md]);
        Check(absolutePair.SubmitNext(default, bounds, (group, relative) =>
        {
            Check(!relative && group.Length == 1 && group[0].X == 20);
            return group.Length;
        }, out failed) == 2 && !failed && absolutePair.IsEmpty);

        var absoluteDrag = new ReceivedMouseMoves.Pending([Motion(1).Md, Motion(2).Md, Motion(3).Md]) { Batch = false };
        List<int> dragPoints = [];
        while (!absoluteDrag.IsEmpty)
        {
            _ = absoluteDrag.SubmitNext(default, bounds, (group, relative) =>
            {
                Check(!relative && group.Length == 1);
                dragPoints.Add(group[0].X);
                return group.Length;
            }, out failed);
            Check(!failed);
        }

        Check(dragPoints.SequenceEqual([1, 2, 3]));

        // Reversal inside a batch splits into [3, 3] with Batch kept enabled.
        MOUSEDATA[] revInner = [Delta(1, 0).Md, Delta(0, 0).Md, Delta(2, 0).Md, Delta(-1, 0).Md, Delta(-2, 0).Md, Delta(-3, 0).Md];
        Point cursor = new(500, 500);
        List<int> groups = [];
        List<int> dxValues = [];
        int fallbacksInner = 0;
        var pendingInner = new ReceivedMouseMoves.Pending(revInner);
        while (!pendingInner.IsEmpty)
        {
            _ = pendingInner.SubmitNext(cursor, bounds, (group, relative) =>
            {
                Check(relative);
                groups.Add(group.Length);
                foreach (var move in group)
                {
                    int dx = ReceivedMouseMoves.Decode(move.X);
                    int dy = ReceivedMouseMoves.Decode(move.Y);
                    dxValues.Add(dx);
                    cursor.X += dx;
                    cursor.Y += dy;
                }

                return group.Length;
            }, out bool fallback);
            if (fallback)
            {
                fallbacksInner++;
            }
        }

        Check(groups.SequenceEqual([3, 3]) && fallbacksInner == 0 && pendingInner.Batch);
        Check(dxValues.SequenceEqual([1, 0, 2, -1, -2, -3]) && cursor.X == 497);

        // Reversal at index 1 splits into [1, 3] with Batch kept enabled.
        MOUSEDATA[] revAtOne = [Delta(1, 0).Md, Delta(-1, 0).Md, Delta(-2, 0).Md, Delta(-3, 0).Md];
        cursor = new(500, 500);
        groups.Clear();
        dxValues.Clear();
        int fallbacksAtOne = 0;
        var pendingAtOne = new ReceivedMouseMoves.Pending(revAtOne);
        while (!pendingAtOne.IsEmpty)
        {
            _ = pendingAtOne.SubmitNext(cursor, bounds, (group, relative) =>
            {
                Check(relative);
                groups.Add(group.Length);
                foreach (var move in group)
                {
                    int dx = ReceivedMouseMoves.Decode(move.X);
                    dxValues.Add(dx);
                    cursor.X += dx;
                }

                return group.Length;
            }, out bool fallback);
            if (fallback)
            {
                fallbacksAtOne++;
            }
        }

        Check(groups.SequenceEqual([1, 3]) && fallbacksAtOne == 0 && pendingAtOne.Batch);
        Check(dxValues.SequenceEqual([1, -1, -2, -3]) && cursor.X == 495);

        // Y-axis reversal with constant X splits into [2, 2].
        MOUSEDATA[] revY = [Delta(1, 2).Md, Delta(1, 0).Md, Delta(1, -1).Md, Delta(1, -2).Md];
        cursor = new(500, 500);
        groups.Clear();
        int fallbacksY = 0;
        var pendingY = new ReceivedMouseMoves.Pending(revY);
        while (!pendingY.IsEmpty)
        {
            _ = pendingY.SubmitNext(cursor, bounds, (group, relative) =>
            {
                Check(relative);
                groups.Add(group.Length);
                foreach (var move in group)
                {
                    cursor.X += ReceivedMouseMoves.Decode(move.X);
                    cursor.Y += ReceivedMouseMoves.Decode(move.Y);
                }

                return group.Length;
            }, out bool fallback);
            if (fallback)
            {
                fallbacksY++;
            }
        }

        Check(groups.SequenceEqual([2, 2]) && fallbacksY == 0 && pendingY.Batch);
        Check(cursor == new Point(504, 499));

        // Partial acceptance on first run of a reversal batch disables Batch and never replays.
        MOUSEDATA[] revPartial = [Delta(1, 0).Md, Delta(2, 0).Md, Delta(3, 0).Md, Delta(-1, 0).Md, Delta(-2, 0).Md];
        groups.Clear();
        dxValues.Clear();
        int fallbacksPartial = 0;
        int partialCalls = 0;
        var pendingPartial = new ReceivedMouseMoves.Pending(revPartial);
        while (!pendingPartial.IsEmpty)
        {
            _ = pendingPartial.SubmitNext(new Point(500, 500), bounds, (group, relative) =>
            {
                Check(relative);
                groups.Add(group.Length);
                int accept = partialCalls++ == 0 ? 1 : group.Length;
                foreach (var move in group[..accept])
                {
                    dxValues.Add(ReceivedMouseMoves.Decode(move.X));
                }

                return accept;
            }, out bool fallback);
            if (fallback)
            {
                fallbacksPartial++;
            }
        }

        Check(groups.SequenceEqual([3, 1, 1, 1, 1]) && fallbacksPartial == 1 && !pendingPartial.Batch);
        Check(dxValues.SequenceEqual([1, 2, 3, -1, -2]));

        // Approaching screen edge mid-batch stops before the edge and drops to singles near it.
        MOUSEDATA[] edgeApproach = [Delta(1, 0).Md, Delta(1, 0).Md, Delta(1, 0).Md, Delta(1, 0).Md];
        cursor = new(1860, 500);
        groups.Clear();
        int fallbacksEdge = 0;
        int edgeStep = 0;
        var pendingEdge = new ReceivedMouseMoves.Pending(edgeApproach);
        while (!pendingEdge.IsEmpty)
        {
            _ = pendingEdge.SubmitNext(cursor, bounds, (group, relative) =>
            {
                Check(relative);
                groups.Add(group.Length);
                return group.Length;
            }, out bool fallback);
            if (fallback)
            {
                fallbacksEdge++;
            }

            if (edgeStep++ == 0)
            {
                cursor = new(1910, 500);
            }
        }

        Check(groups.SequenceEqual([2, 1, 1]) && fallbacksEdge == 0);

        // Dynamic Batch = false mid-drain forces remaining moves to submit one by one.
        groups.Clear();
        int fallbacksDynamic = 0;
        var pendingDynamic = new ReceivedMouseMoves.Pending(revInner);
        while (!pendingDynamic.IsEmpty)
        {
            _ = pendingDynamic.SubmitNext(new Point(500, 500), bounds, (group, relative) =>
            {
                Check(relative);
                groups.Add(group.Length);
                return group.Length;
            }, out bool fallback);
            if (fallback)
            {
                fallbacksDynamic++;
            }

            pendingDynamic.Batch = false;
        }

        Check(groups.SequenceEqual([3, 1, 1, 1]) && fallbacksDynamic == 0 && !pendingDynamic.Batch);
    }

    private static void MoveBatchRetirementAndContention()
    {
        // CanBatchMoves must return false without blocking while another thread holds the lock.
        using var owner = new TcpSk(true, null, SocketStatus.Connected, "A") { Peer = new() };
        var input = new InputState();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var injector = Task.Run(() => input.Inject(owner, Button(WM.WM_LBUTTONDOWN), _ =>
        {
            entered.Set();
            Check(release.Wait(2000));
            return true;
        }));
        try
        {
            Check(entered.Wait(2000));
            var watch = Stopwatch.StartNew();
            Check(!input.CanBatchMoves && watch.ElapsedMilliseconds < 250, "CanBatchMoves blocked or returned true");
        }
        finally
        {
            release.Set();
            Check(injector.Wait(2000));
        }

        Check(!input.CanBatchMoves);
        input.Release(owner, wholePeer: true, _ => true);
        Check(input.CanBatchMoves);

        // ProcessMoves must ignore a retired socket without consuming or deduplicating packets.
        using var senderCapture = new Capture(pause: false);
        var retiredPeer = new PeerSession();
        using var retired = new TcpSk(true, null, SocketStatus.Connected, "A") { Peer = retiredPeer, Sender = senderCapture.Writer };
        retired.Retire();
        DATA[] single = [new() { Packet = Delta(1, 0), Id = 1, Src = (ID)1, Des = (ID)2 }];
        DATA[] quad = Enumerable.Range(2, 4)
            .Select(id => new DATA { Packet = Delta(id, 0), Id = id, Src = (ID)1, Des = (ID)2 })
            .ToArray();
        Receiver.ProcessMoves(single, retired, null);
        Receiver.ProcessMoves(quad, retired, null);
        foreach (var pkt in single.Concat(quad))
        {
            Check(retiredPeer.Accept(pkt.Packet, Environment.TickCount64), $"Retired socket consumed packet {pkt.Id}");
        }

        // Mid-batch retirement during flush must prevent a following click in the same buffered drain.
        using var activeCapture = new Capture(pause: false);
        using var pair = new Channels();
        var reader = new MessageFrameReader();
        for (int i = 1; i <= 4; i++)
        {
            pair.Sender.Write(Frame(Delta(i, 0), i));
        }

        pair.Sender.Write(Frame(Button(WM.WM_LBUTTONDOWN), 5));
        using var active = new TcpSk(true, null, SocketStatus.Connected, "A") { Peer = new(), MachineId = 1, Sender = activeCapture.Writer };
        Check(active.Available);
        int flushedMoves = 0;
        bool clickDelivered = false;
        var batch = new ReceivedMouseMoves(span =>
        {
            flushedMoves += span.Length;
            active.Retire();
        });
        DATA packet = reader.Read(pair.Receiver);
        do
        {
            if (!active.Available)
            {
                break;
            }

            if (!batch.TryQueue(packet, (ID)active.MachineId, (ID)2, pair.Receiver.BufferedBytes))
            {
                if (!active.Available)
                {
                    break;
                }

                clickDelivered = true;
            }
        }
        while (reader.TryReadBufferedMessage(pair.Receiver, out packet));
        batch.Flush();
        Check(flushedMoves == 4 && !clickDelivered && !active.Available);
    }

    private static void MoveBatchPartialRead()
    {
        using var pair = new Channels();
        var reader = new MessageFrameReader();
        List<int> seen = [];
        var batch = new ReceivedMouseMoves(span =>
        {
            foreach (var p in span)
            {
                seen.Add(p.Id);
            }
        });
        for (int i = 1; i <= 5; i++)
        {
            pair.Sender.Write(Frame(Delta(i, 0), i));
        }

        pair.Input.ReadBudget = 249;
        DATA packet = reader.Read(pair.Receiver);
        int calls = pair.Input.ReadCalls;
        do
        {
            Check(batch.TryQueue(packet, (ID)1, (ID)2, pair.Receiver.BufferedBytes));
        }
        while (reader.TryReadBufferedMessage(pair.Receiver, out packet));
        batch.Flush();
        Check(seen.SequenceEqual([1, 2, 3, 4]) && pair.Input.ReadCalls == calls);
        pair.Input.ReadBudget = 1;
        Check(reader.Read(pair.Receiver).Id == 5);
    }

    private static void SimulateMoves(ReadOnlySpan<DATA> packets, PeerSession peer, ref Point cursor,
        MyRectangle bounds, ReceivedMouseMoves.Submit submit)
    {
        Span<MOUSEDATA> buffer = stackalloc MOUSEDATA[ReceivedMouseMoves.Capacity];
        int count = Receiver.AcceptMoves(packets, peer, buffer);
        Check(count == packets.Length);
        var pending = new ReceivedMouseMoves.Pending(buffer[..count]);
        while (!pending.IsEmpty)
        {
            pending.SubmitNext(cursor, bounds, submit, out bool fallback);
            Check(!fallback);
        }
    }

    private static void MoveBatchBacklog()
    {
        // Reproduce the scale of the reported backlog with real 50-byte
        // records. Count desktop calls, never inject into the test session.
        const int total = 1965;
        using var pair = new Channels();
        var reader = new MessageFrameReader();
        var peer = new PeerSession();
        var bounds = new MyRectangle { Right = 1920, Bottom = 1080 };
        Point cursor = new(960, 540);
        int delivered = 0, calls = 0, max = 0;
        int dx(int i) => i / 80 % 2 == 0 ? 1 : -1;
        for (int i = 0; i < total; i++)
        {
            pair.Sender.Write(Frame(Delta(dx(i), 0), i + 1));
        }

        int Submit(ReadOnlySpan<MOUSEDATA> group, bool relative)
        {
            calls++;
            max = Math.Max(max, group.Length);
            foreach (var move in group)
            {
                var item = InputSimulation.MoveInput64(move, relative);
                Check(item.mi.dx == dx(delivered++) && item.mi.dy == 0);
                cursor.X += item.mi.dx;
            }

            return group.Length;
        }

        var batch = new ReceivedMouseMoves(packets => SimulateMoves(packets, peer, ref cursor, bounds, Submit));

        int read = 0;
        while (read < total)
        {
            var message = reader.Read(pair.Receiver);
            int count = 0;
            do
            {
                Check(message.Id == ++read);
                if (!batch.TryQueue(message, (ID)1, (ID)2, pair.Receiver.BufferedBytes))
                {
                    Check(peer.Accept(message.Packet, Environment.TickCount64));
                    Submit(new ReadOnlySpan<MOUSEDATA>(in message.Md), true);
                }
            }
            while (++count < MessageFrameReader.BatchLimit && reader.TryReadBufferedMessage(pair.Receiver, out message));
            batch.Flush();
        }

        Check(delivered == total && calls < total / 8 && max == ReceivedMouseMoves.RelativeCapacity);
        Check(cursor.X == 960 + Enumerable.Range(0, total).Sum(dx));
        Console.WriteLine($"RX backlog replay: {delivered} deltas, {calls} simulated input calls, max group {max}");
    }

    private static void MoveBatchAbsoluteCoalescing()
    {
        const int total = 1964;
        using var pair = new Channels();
        var reader = new MessageFrameReader();
        var peer = new PeerSession();
        var bounds = new MyRectangle { Right = 1920, Bottom = 1080 };
        Point cursor = default;
        int calls = 0;
        Point lastPos = default;
        bool clickSeen = false;

        for (int i = 1; i <= total; i++)
        {
            pair.Sender.Write(Frame(Motion(i, i * 2), i));
        }

        pair.Sender.Write(Frame(Button(WM.WM_LBUTTONDOWN), total + 1));

        int Submit(ReadOnlySpan<MOUSEDATA> group, bool relative)
        {
            Check(!relative && group.Length == 1);
            calls++;
            lastPos = new Point(group[0].X, group[0].Y);
            cursor = lastPos;
            return group.Length;
        }

        var batch = new ReceivedMouseMoves(packets => SimulateMoves(packets, peer, ref cursor, bounds, Submit));
        int read = 0;
        while (!clickSeen)
        {
            var message = reader.Read(pair.Receiver);
            int count = 0;
            do
            {
                if (message.Packet.IsMove)
                {
                    Check(message.Id == ++read);
                }

                if (!batch.TryQueue(message, (ID)1, (ID)2, pair.Receiver.BufferedBytes))
                {
                    Check(peer.Accept(message.Packet, Environment.TickCount64));
                    if (message.Packet.IsMove)
                    {
                        Submit(new ReadOnlySpan<MOUSEDATA>(in message.Md), false);
                    }
                    else
                    {
                        Check(read == total && message.Md.dwFlags == WM.WM_LBUTTONDOWN && lastPos == new Point(total, total * 2));
                        clickSeen = true;
                    }
                }
            }
            while (!clickSeen && ++count < MessageFrameReader.BatchLimit && reader.TryReadBufferedMessage(pair.Receiver, out message));
            batch.Flush();
        }

        Check(calls <= 40, $"Expected <= 40 coalesced calls, got {calls}");
        Check(!peer.Accept(new MessagePacket { Type = PackageType.Mouse, Id = 1, Md = Motion(1, 2).Md }, Environment.TickCount64));
        Check(!peer.Accept(new MessagePacket { Type = PackageType.Mouse, Id = total, Md = Motion(total, total * 2).Md }, Environment.TickCount64));
        Console.WriteLine($"RX absolute coalescing replay: {total} moves + click, {calls} simulated input calls");

        // Single absolute move with no buffered trailing bytes must bypass queueing.
        var idleCheck = new ReceivedMouseMoves(_ => throw new InvalidOperationException("Unexpected flush"));
        var absData = new DATA { Packet = Motion(5, 10), Id = 1, Src = (ID)1, Des = (ID)2 };
        Check(!idleCheck.TryQueue(absData, (ID)1, (ID)2, 0));

        List<int> flushedIds = [];
        var bufferedCheck = new ReceivedMouseMoves(span =>
        {
            foreach (var pkt in span)
            {
                flushedIds.Add(pkt.Id);
            }
        });
        Check(bufferedCheck.TryQueue(absData, (ID)1, (ID)2, Package.PACKAGE_SIZE));
        bufferedCheck.Flush();
        Check(flushedIds.SequenceEqual([1]));
    }
}
