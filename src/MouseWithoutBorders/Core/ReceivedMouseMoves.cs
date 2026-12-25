using System;
using System.Drawing;

namespace MouseWithoutBorders.Core;

// One per socket reader. Only collect moves from the current non-blocking
// drain. The caller flushes before reading any more bytes from the network.
internal sealed class ReceivedMouseMoves(ReceivedMouseMoves.Deliver deliver)
{
    internal delegate void Deliver(ReadOnlySpan<DATA> moves);
    internal delegate int Submit(ReadOnlySpan<MOUSEDATA> moves, bool relative);
    internal const int AbsoluteMinimum = 2;
    internal const int RelativeMinimum = 4;
    internal const int Minimum = RelativeMinimum;
    internal const int RelativeCapacity = 16;
    internal const int Capacity = MessageFrameReader.BatchLimit;
    private const int EdgeMargin = 16;
    private const int PointerTravelAllowance = 16;
    private readonly DATA[] buffer = new DATA[Capacity];
    private int count;

    internal static bool Relative(in MOUSEDATA move) =>
        Math.Abs((long)move.X) >= Event.MOVE_MOUSE_RELATIVE && Math.Abs((long)move.Y) >= Event.MOVE_MOUSE_RELATIVE;

    internal static int Decode(int value) => value < 0 ? value + Event.MOVE_MOUSE_RELATIVE : value - Event.MOVE_MOUSE_RELATIVE;

    // Relative switching depends on the actual cursor position. Never hide
    // a reversal (including +X, 0, -X) behind the final edge check. Leave
    // extra room for pointer speed/acceleration and use the normal per-move
    // path near an edge or if the desktop geometry is unavailable.
    internal static int InteriorRun(ReadOnlySpan<MOUSEDATA> moves, Point cursor, MyRectangle bounds)
    {
        long marginX = Math.Min((long)cursor.X - bounds.Left, (long)bounds.Right - 1 - cursor.X);
        long marginY = Math.Min((long)cursor.Y - bounds.Top, (long)bounds.Bottom - 1 - cursor.Y);
        long x = 0, y = 0;
        int i = 0;
        foreach (ref readonly var move in moves)
        {
            int dx = Decode(move.X), dy = Decode(move.Y);
            if ((dx < 0 && x > 0) || (dx > 0 && x < 0) ||
                (dy < 0 && y > 0) || (dy > 0 && y < 0))
            {
                break;
            }

            x += dx;
            y += dy;
            if (EdgeMargin + PointerTravelAllowance * Math.Abs(x) >= marginX ||
                EdgeMargin + PointerTravelAllowance * Math.Abs(y) >= marginY)
            {
                break;
            }

            i++;
        }

        return i;
    }

    // Consume exactly one submission at a time. Recheck the real cursor
    // position and connection lifetime before deciding about the next run.
    internal ref struct Pending
    {
        private ReadOnlySpan<MOUSEDATA> remaining;
        internal readonly bool IsRelative { get; }
        internal bool Batch { get; set; }
        internal readonly bool IsEmpty => remaining.IsEmpty;

        internal Pending(ReadOnlySpan<MOUSEDATA> moves)
        {
            remaining = moves;
            IsRelative = !moves.IsEmpty && Relative(moves[0]);
            Batch = moves.Length >= (IsRelative ? RelativeMinimum : AbsoluteMinimum);
        }

        internal int SubmitNext(Point cursor, MyRectangle bounds, Submit submit, out bool fallback)
        {
            fallback = false;
            if (!IsRelative && Batch && remaining.Length > 1)
            {
                // Coalesce contiguous already-buffered absolute moves to the
                // latest coordinate so the receiver injects once on the fast path.
                _ = submit(remaining[^1..], false);
                int consumed = remaining.Length;
                remaining = default;
                return consumed;
            }

            int run = Batch && remaining.Length > 1
                ? InteriorRun(remaining, cursor, bounds)
                : 1;
            int sent = 0;
            if (run > 1)
            {
                sent = submit(remaining[..run], IsRelative);
                if (sent != run)
                {
                    // Never replay a prefix already accepted by Windows.
                    fallback = true;
                    Batch = false;
                }
            }

            if (sent == 0)
            {
                // Preserve the existing one-shot behavior for single events,
                // including when the desktop rejects injected input.
                _ = submit(remaining[..1], IsRelative);
                sent = 1;
            }

            remaining = remaining[sent..];
            return sent;
        }
    }

    // False means the caller must process this message normally. In
    // particular even a clipboard fragment or key is a boundary.
    internal bool TryQueue(DATA message, ID peer, ID local, int bufferedBytes)
    {
        if (!message.Packet.IsMove || message.Src != peer || message.Des != local ||
            local is ID.ALL or ID.NONE || message.Md.WheelDelta != 0)
        {
            Flush();
            return false;
        }

        bool relative = Relative(message.Md);
        if (count > 0 && (buffer[0].Des != local || buffer[0].Src != peer ||
            Relative(buffer[0].Md) != relative))
        {
            Flush();
        }

        // This is just a cheap lower bound. Only complete, authenticated
        // messages count towards the actual threshold in the receiver.
        int minBytes = ((relative ? RelativeMinimum : AbsoluteMinimum) - 1) * Package.PACKAGE_SIZE;
        if (count == 0 && bufferedBytes < minBytes)
        {
            return false;
        }

        buffer[count++] = message;
        if (count == (relative ? RelativeCapacity : Capacity))
        {
            Flush();
        }

        return true;
    }

    internal void Flush()
    {
        if (count != 0)
        {
            int length = count;
            count = 0;
            deliver(buffer.AsSpan(0, length));
            Array.Clear(buffer, 0, length);
        }
    }
}
