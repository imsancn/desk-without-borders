using System;
using System.Collections.Generic;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Core;

// Ownership is recorded only on successful injection. Paired sockets may
// deliver a down and its up on different connections of the same peer.
internal sealed class InputState
{
    private readonly Dictionary<int, (TcpSk Owner, MessagePacket Release)> held = new();

    internal static int Key(in MessagePacket packet, out bool up)
    {
        up = false;
        if (packet.Type == PackageType.Keyboard)
        {
            up = (packet.Kd.dwFlags & (int)WM.LLKHF.UP) != 0;
            return packet.Kd.wVk is > 0 and <= 255 ? packet.Kd.wVk : 0;
        }

        if (packet.Type != PackageType.Mouse)
        {
            return 0;
        }

        up = packet.Md.dwFlags is WM.WM_LBUTTONUP or WM.WM_RBUTTONUP or WM.WM_MBUTTONUP or WM.WM_XBUTTONUP;
        return packet.Md.dwFlags switch
        {
            WM.WM_LBUTTONDOWN or WM.WM_LBUTTONUP => -1,
            WM.WM_RBUTTONDOWN or WM.WM_RBUTTONUP => -2,
            WM.WM_MBUTTONDOWN or WM.WM_MBUTTONUP => -3,
            WM.WM_XBUTTONDOWN or WM.WM_XBUTTONUP => packet.Md.WheelDelta == 2 ? -5 : -4,
            _ => 0,
        };
    }

    internal void Inject(TcpSk source, MessagePacket packet, Func<MessagePacket, bool> inject)
    {
        int key = Key(packet, out bool up);
        lock (held)
        {
            if (source.IsRetired || (up && held.TryGetValue(key, out var down) && down.Owner.Peer != source.Peer) ||
                !inject(packet) || key == 0)
            {
                return;
            }

            if (up)
            {
                held.Remove(key);
                return;
            }

            if (key > 0)
            {
                packet.Kd.dwFlags |= (int)WM.LLKHF.UP;
            }
            else
            {
                // Each WM_*BUTTONUP immediately follows its matching down.
                packet.Md.dwFlags++;
            }

            held[key] = (source, packet);
        }
    }

    internal void Release(TcpSk source, bool wholePeer, Func<MessagePacket, bool> inject)
    {
        lock (held)
        {
            foreach (var (key, press) in held)
            {
                if (press.Owner == source || (wholePeer && press.Owner.Peer == source.Peer))
                {
                    held.Remove(key);
                    inject(press.Release);
                }
            }
        }
    }
}
