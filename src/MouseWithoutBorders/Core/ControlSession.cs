using System;
using System.Collections.Generic;
using System.Threading;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Core;

// Immutable identity of a switch. A->B->A->B must create two different B
// sessions even if both used the same socket. Only one recovery is posted.
internal sealed class ControlSession(ID target, long generation, TcpSk destination)
{
    private int recovering;

    internal ID Target { get; } = target;

    internal long Generation { get; } = generation;

    internal TcpSk Destination { get; } = destination;

    internal bool Allows(TcpSk route) => ReferenceEquals(route, Destination);

    // Only the input thread calls this. Pin the All-PC audience from the
    // first pressed key/button through the last release. A newly connected
    // peer must not get the second half of a chord, click, or drag.
    private readonly HashSet<int> held = target == ID.ALL ? new() : null;
    private TcpSk[] gesture;

    internal TcpSk[] BroadcastGesture(MessagePacket packet, ReadOnlySpan<TcpSk> current, InputSettings settings)
    {
        int key = InputState.Key(packet, out bool up);
        if (key != 0 && !up && held.Add(key) && gesture == null)
        {
            var eligible = new List<TcpSk>(current.Length);
            foreach (var route in current)
            {
                if (route.Available && settings.Machines.Contains(route.MachineName.Trim()))
                {
                    eligible.Add(route);
                }
            }

            gesture = eligible.ToArray();
        }

        var recipients = gesture;
        if (up && held.Remove(key) && held.Count == 0)
        {
            gesture = null;
        }

        return recipients;
    }

    internal bool IsCurrentPeer(TcpSk source) =>
        Target == (ID)source.MachineId && Destination != null && Destination.Available &&
        source.Available && ReferenceEquals(source.Peer, Destination.Peer);

    internal bool TryRecover(TcpSk failed) =>
        failed != null && ReferenceEquals(Destination, failed) && Interlocked.Exchange(ref recovering, 1) == 0;
}
