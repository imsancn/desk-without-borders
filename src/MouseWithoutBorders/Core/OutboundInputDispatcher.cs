using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Core;

internal enum MoveKind : byte
{
    Absolute,
    Relative,
    Anchor,
}

// A dispatcher is bound to one authenticated socket for its entire lifetime.
// There is one writer, including probes, broadcasts and instant clipboard data.
// Neither the socket nor a callback is invoked under the queue lock.
internal sealed class OutboundInputDispatcher
{
    internal delegate void SendFrames(ReadOnlySpan<byte> frames, long queuedTicks);

    internal const int Capacity = 256;
    internal const int MaxQueueAgeMs = 500;
    internal const int MaxInterleaved = 80; // Legacy receivers truncate after 100.
    internal const int MovesPerWrite = 16;
    private const int ReleaseReserve = 32;
    private const int ClipboardBatchSize = 8192;
    private const int MaxPendingCopies = 4;
    private readonly object gate = new();
    private readonly Entry[] ring = new Entry[Capacity];
    private readonly SendFrames send;
    private readonly Action<Exception> failed;
    private readonly System.Threading.Thread worker;
    private readonly bool mergeMoves;
    private readonly bool batchMoves;
    private readonly HashSet<int> pressed = new();
    private int head;
    private int count;
    private int copies;
    private bool stopped;
    private long merged;

    private readonly record struct Entry(
        MessagePacket Packet, long Generation, MoveKind Kind, long QueuedAt,
        byte[] Clipboard = null, TaskCompletionSource<bool> Completion = null);

    internal OutboundInputDispatcher(SendFrames send, Action<Exception> failed, bool mergeMoves = false, bool? batchMoves = null)
    {
        this.send = send;
        this.failed = failed;
        this.mergeMoves = mergeMoves;
        this.batchMoves = batchMoves ?? LatencyOptions.BatchQueuedMoves;
        worker = new System.Threading.Thread(Run)
        {
            IsBackground = true,
            Name = "DWB message writer",
            Priority = LatencyOptions.PrioritizeInput ? ThreadPriority.AboveNormal : ThreadPriority.Normal,
        };
        worker.UnsafeStart();
    }

    internal bool IsStopped => Volatile.Read(ref stopped);

    internal long Merged => Interlocked.Read(ref merged);

    internal bool Join(int timeoutMs) => worker.Join(timeoutMs);

    internal bool Enqueue(in MessagePacket packet, long generation, MoveKind kind = MoveKind.Absolute)
        => Offer(new Entry(packet, generation, kind, Stopwatch.GetTimestamp()));

    internal bool EnqueueSwitch(MessagePacket anchor, long generation, bool notifyClipboard)
    {
        lock (gate)
        {
            if (notifyClipboard)
            {
                var switched = new MessagePacket
                {
                    Src = anchor.Src,
                    Des = anchor.Des,
                    Type = PackageType.MachineSwitched,
                    Id = Interlocked.Increment(ref Package.PackageID),
                };
                if (!Enqueue(switched, generation))
                {
                    return false;
                }
            }

            anchor.Id = Interlocked.Increment(ref Package.PackageID);
            return Enqueue(anchor, generation, MoveKind.Anchor);
        }
    }

    internal void EnqueueMatrix(ReadOnlySpan<MessagePacket> cells)
    {
        lock (gate)
        {
            foreach (ref readonly var cell in cells)
            {
                if (!Enqueue(cell, 0))
                {
                    return;
                }
            }
        }
    }

    internal bool EnqueueClipboard(byte[] data, bool image, ID source)
    {
        if (data.Length is 0 or > ClipboardAssembler.MaxBytes)
        {
            return false;
        }

        MessagePacket packet = new()
        {
            Type = image ? PackageType.ClipboardImage : PackageType.ClipboardText,
            Des = ID.ALL,
            Src = source,
        };
        return Offer(new Entry(packet, 0, default, Stopwatch.GetTimestamp(), data));
    }

    // A fence completes only after all preceding bytes have been handed to TCP.
    // Never wait on this task from an input callback.
    internal Task<bool> FenceAsync(MessagePacket probe = default)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!Offer(new Entry(probe, 0, default, Stopwatch.GetTimestamp(), Completion: completion)))
        {
            completion.TrySetResult(false);
        }

        return completion.Task;
    }

    private bool Offer(in Entry item)
    {
        lock (gate)
        {
            if (stopped)
            {
                return false;
            }

            if (item.Clipboard != null)
            {
                if (copies >= MaxPendingCopies || count >= Capacity - ReleaseReserve)
                {
                    return false;
                }

                copies++;
            }

            int key = InputState.Key(item.Packet, out bool up);
            if (key != 0 && !up && pressed.Contains(key) && count >= Capacity - ReleaseReserve)
            {
                // Repeated key-downs may not consume the space for key-up.
                return true;
            }

            if (mergeMoves && count >= 8 && pressed.Count == 0 && TryMergeTail(item))
            {
                Interlocked.Increment(ref merged);
                return true;
            }

            // Control traffic can use surplus space, but never the last slot
            // needed by a held key. Keep a larger margin for input bursts.
            int reserve = key == 0 && !item.Packet.IsMove ? pressed.Count : Math.Max(ReleaseReserve, pressed.Count + 1);
            if (count < Capacity && (up || count < Capacity - reserve))
            {
                if (item.Packet.Type == PackageType.HideMouse)
                {
                    pressed.Clear();
                }

                if (key != 0)
                {
                    if (up)
                    {
                        pressed.Remove(key);
                    }
                    else
                    {
                        pressed.Add(key);
                    }
                }

                ring[(head + count) % Capacity] = item;
                if (++count == 1)
                {
                    Monitor.Pulse(gate);
                }

                return true;
            }

            // Never evict a click, an anchor, or its last movement. A stream
            // with no safe capacity is unusable until a fresh control session.
            StopLocked();
        }

        ThreadPool.UnsafeQueueUserWorkItem(static dispatcher =>
            dispatcher.failed(new IOException("Input queue exhausted; closing the stalled connection.")), this, preferLocal: false);
        return false;
    }

    private bool TryMergeTail(in Entry next)
    {
        if (!next.Packet.IsMove || next.Kind == MoveKind.Anchor)
        {
            return false;
        }

        ref Entry tail = ref ring[(head + count - 1) % Capacity];
        MessagePacket packet = tail.Packet;
        if (!packet.IsMove || tail.Kind != next.Kind || tail.Generation != next.Generation ||
            packet.Src != next.Packet.Src || packet.Des != next.Packet.Des)
        {
            return false;
        }

        if (next.Kind == MoveKind.Relative)
        {
            // A reversal can touch an edge even when the net delta is zero.
            // Only combine collinear, same-direction raw samples. Split, never
            // saturate, at the limit. Pointer acceleration can still differ.
            long x = packet.Md.X, y = packet.Md.Y;
            long dx = next.Packet.Md.X, dy = next.Packet.Md.Y;
            if (x * dy != y * dx || x * dx < 0 || y * dy < 0 ||
                Math.Abs(x + dx) > short.MaxValue || Math.Abs(y + dy) > short.MaxValue)
            {
                return false;
            }

            packet.Md.X = (int)(x + dx);
            packet.Md.Y = (int)(y + dy);
        }
        else
        {
            packet.Md = next.Packet.Md;
        }

        tail = tail with { Packet = packet };
        return true;
    }

    internal void Stop()
    {
        lock (gate)
        {
            StopLocked();
        }
    }

    private void StopLocked()
    {
        Volatile.Write(ref stopped, true);
        while (count != 0)
        {
            Take().Completion?.TrySetResult(false);
        }

        Monitor.PulseAll(gate);
    }

    private Entry Take()
    {
        Entry entry = ring[head];
        ring[head] = default;
        head = (head + 1) % Capacity;
        count--;
        return entry;
    }

    private void Run()
    {
        TaskCompletionSource<bool> writing = null;
        byte[] buffer = new byte[ClipboardBatchSize];
        Span<MessagePacket> following = stackalloc MessagePacket[MovesPerWrite - 1];
        try
        {
            while (true)
            {
                Entry entry;
                int extra = 0;
                lock (gate)
                {
                    while (count == 0 && !stopped)
                    {
                        Monitor.Wait(gate);
                    }

                    if (stopped)
                    {
                        return;
                    }

                    entry = Take();
                    // Reuse the record packing already used by clipboard
                    // messages. Never wait to fill a record, merge deltas,
                    // consume a fence or cross a switch/gesture boundary.
                    if (batchMoves && count >= 3 && entry.Packet.IsMove &&
                        entry.Kind != MoveKind.Anchor && entry.Completion == null)
                    {
                        while (count > 0 && extra < following.Length)
                        {
                            ref readonly Entry next = ref ring[head];
                            if (!next.Packet.IsMove || next.Kind != entry.Kind || next.Generation != entry.Generation ||
                                next.Packet.Src != entry.Packet.Src || next.Packet.Des != entry.Packet.Des ||
                                next.Completion != null || next.QueuedAt < entry.QueuedAt)
                            {
                                break;
                            }

                            following[extra++] = Take().Packet;
                        }
                    }
                }

                writing = entry.Completion;
                if (entry.Clipboard != null)
                {
                    SendClipboard(entry, buffer);
                    lock (gate)
                    {
                        copies--;
                    }
                }
                else if (entry.Packet.Type != 0)
                {
                    SendInputRecord(entry, buffer, following[..extra]);
                }

                writing?.TrySetResult(!IsStopped);
                writing = null;
            }
        }
        catch (Exception error)
        {
            writing?.TrySetResult(false);
            if (!IsStopped)
            {
                Stop();
                failed(error);
            }
        }
        finally
        {
            Array.Clear(buffer);
        }
    }

    private void SendInputRecord(in Entry entry, Span<byte> buffer, ReadOnlySpan<MessagePacket> following = default)
    {
        if (IsStopped)
        {
            return;
        }

        // A trickling socket can make progress on every write without ever
        // hitting the TCP send timeout. Never replay old gestures on recovery.
        long waited = Stopwatch.GetTimestamp() - entry.QueuedAt;
        if (entry.Packet.Type is PackageType.Mouse or PackageType.Keyboard or PackageType.MachineSwitched &&
            waited >= Stopwatch.Frequency * MaxQueueAgeMs / 1000)
        {
            throw new IOException("Queued input expired; closing the stalled connection.");
        }

        int used = EncodeFrame(entry.Packet, entry.Kind, buffer);
        foreach (ref readonly var next in following)
        {
            used += EncodeFrame(next, entry.Kind, buffer[used..]);
        }

        send(buffer[..used], waited);
    }

    private static int EncodeFrame(MessagePacket packet, MoveKind kind, Span<byte> buffer)
    {
        if (kind == MoveKind.Relative)
        {
            packet.Md.X = EncodeDelta(packet.Md.X);
            packet.Md.Y = EncodeDelta(packet.Md.Y);
        }

        Span<byte> frame = buffer[..packet.WriteTo(buffer)];
        SocketStuff.PrepareMessageFrame(frame);
        return frame.Length;
    }

    private static int EncodeDelta(int raw) => checked(raw + (raw < 0 ? -Event.MOVE_MOUSE_RELATIVE : Event.MOVE_MOUSE_RELATIVE));

    private void SendClipboard(in Entry entry, Span<byte> buffer)
    {
        ReadOnlySpan<byte> remaining = entry.Clipboard;
        var packet = entry.Packet;
        int interleaved = 0;
        while (!IsStopped)
        {
            // Pack consecutive *complete* 64-byte messages into a record. The
            // old ReadEx reader consumes them successively from its plaintext.
            int used = 0;
            bool end = false;
            while (used < buffer.Length && !end)
            {
                end = remaining.IsEmpty;
                if (end)
                {
                    packet.Type = PackageType.ClipboardDataEnd;
                }

                int size = Math.Min(remaining.Length, ClipboardAssembler.FragmentSize);
                packet.Id = Interlocked.Increment(ref Package.PackageID);
                packet.SetFragment(remaining[..size]);
                remaining = remaining[size..];
                Span<byte> frame = buffer.Slice(used, Package.PACKAGE_SIZE_EX);
                used += packet.WriteTo(frame);
                SocketStuff.PrepareMessageFrame(frame);
            }

            send(buffer[..used], 0);
            if (end)
            {
                break;
            }

            // A key (especially Paste), control, fence or another clipboard
            // group must remain behind End. Never skip over a queued item.
            while (interleaved < MaxInterleaved)
            {
                Entry input;
                lock (gate)
                {
                    if (count == 0 || ring[head].Packet.Type != PackageType.Mouse || ring[head].Kind == MoveKind.Anchor)
                    {
                        break;
                    }

                    input = Take();
                }

                SendInputRecord(input, buffer);
                interleaved++;
            }
        }

        buffer.Clear();
    }
}
