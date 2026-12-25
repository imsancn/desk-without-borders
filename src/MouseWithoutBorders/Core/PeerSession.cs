using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MouseWithoutBorders.Core;

// Shared by the concurrently authenticated sockets of one peer only. Never use
// packet.Src as the session key: some drag/drop commands use it as a target.
internal sealed class PeerSession
{
    private long lastInput = -1000;
    private long lastSwitchRequest = -1000;
    private long lastDelay = -1000;
    private Task pendingClipboard;

    internal void TrackClipboardWrite(Task write) => Volatile.Write(ref pendingClipboard, write);

    // A clipboard End precedes the V/Insert down on the wire, but the STA
    // write can still be pending. Wait at most once, outside all locks, on
    // this peer's reader only. A busy desktop must not stall it indefinitely.
    internal bool WaitForPaste() =>
        Interlocked.Exchange(ref pendingClipboard, null)?.Wait(250) ?? true;

    internal bool TryRequestSwitch(long now)
    {
        long previous = Volatile.Read(ref lastSwitchRequest);
        return now - previous >= ScreenNavigation.SwitchDelayMs &&
            Interlocked.CompareExchange(ref lastSwitchRequest, now, previous) == previous;
    }

    internal void MarkInput() => Volatile.Write(ref lastInput, Environment.TickCount64);

    internal void MarkDelay() => Volatile.Write(ref lastDelay, Environment.TickCount64);

    internal long LastInput => Volatile.Read(ref lastInput);

    internal long LastDelay => Volatile.Read(ref lastDelay);

    private readonly RecentIds motion = new(4096);
    private readonly RecentIds other = new(1024);

    internal bool Accept(in MessagePacket packet, long now)
    {
        // Old peers can send the same transfer on both sockets. Assemble each
        // independently and deduplicate only a *complete* transfer's end ID.
        if (packet.Type is PackageType.ClipboardText or PackageType.ClipboardImage or PackageType.Hi)
        {
            return true;
        }

        return (packet.IsMove ? motion : other).Add(packet.Id, now);
    }

    private sealed class RecentIds(int capacity)
    {
        private const int RetentionMs = 10_000;
        private readonly HashSet<int> seen = new();
        private readonly Queue<(int Id, long Time)> order = new();

        internal bool Add(int id, long now)
        {
            lock (seen)
            {
                while (order.TryPeek(out var oldest) && now - oldest.Time >= RetentionMs)
                {
                    seen.Remove(order.Dequeue().Id);
                }

                if (!seen.Add(id))
                {
                    return false;
                }

                if (order.Count == capacity)
                {
                    seen.Remove(order.Dequeue().Id);
                }

                order.Enqueue((id, now));
                return true;
            }
        }
    }
}
