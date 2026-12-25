using System;
using System.Drawing;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Core;

internal enum ScreenEdge
{
    None,
    Left,
    Right,
    Top,
    Bottom,
}

internal static class ScreenNavigation
{
    private const int JumpPixels = 2;
    internal const int SwitchDelayMs = 100;

    // Use a one-pixel edge. Preserve horizontal precedence at a corner.
    internal static ScreenEdge EdgeAt(int x, int y, MyRectangle bounds, ReadOnlySpan<Point> blockedCorners)
    {
        var edge = x <= bounds.Left ? ScreenEdge.Left :
            x >= bounds.Right - 1 ? ScreenEdge.Right :
            y <= bounds.Top ? ScreenEdge.Top :
            y >= bounds.Bottom - 1 ? ScreenEdge.Bottom : ScreenEdge.None;
        if (edge == ScreenEdge.None || bounds.Right <= bounds.Left || bounds.Bottom <= bounds.Top)
        {
            return ScreenEdge.None;
        }

        foreach (var corner in blockedCorners)
        {
            if (Math.Abs((long)corner.X - x) < 100 && Math.Abs((long)corner.Y - y) < 100)
            {
                return ScreenEdge.None;
            }
        }

        return edge;
    }

    internal static ID Resolve(string name, ID local, string localName, ReadOnlySpan<TcpSk> routes)
    {
        if (string.IsNullOrEmpty(name))
        {
            return ID.NONE;
        }

        if (string.Equals(name, localName, StringComparison.OrdinalIgnoreCase))
        {
            return local;
        }

        foreach (TcpSk route in routes)
        {
            if (route.Available && name.AsSpan().Equals(route.MachineName.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return (ID)route.MachineId;
            }
        }

        return ID.NONE;
    }

    // A single row skips missing/offline peers. A two-row layout always
    // addresses the adjacent cell, including when wrapping at the outer edge.
    internal static int Neighbor(ReadOnlySpan<ID> slots, ID current, ScreenEdge edge, bool oneRow, bool wrap)
    {
        if (current is ID.NONE or ID.ALL || edge == ScreenEdge.None || slots.Length != MachineStuff.MAX_MACHINE)
        {
            return -1;
        }

        int index = 0;
        while (index < slots.Length && slots[index] != current)
        {
            index++;
        }

        if (index == slots.Length)
        {
            return -1;
        }

        bool horizontal = edge is ScreenEdge.Left or ScreenEdge.Right;
        bool forward = edge is ScreenEdge.Right or ScreenEdge.Bottom;
        if (!oneRow)
        {
            // Column is bit 0 and row is bit 1.
            int bit = horizontal ? 1 : 2;
            return wrap || forward == ((index & bit) == 0) ? index ^ bit : -1;
        }

        if (horizontal)
        {
            int step = forward ? 1 : -1;
            int next = index;
            for (int distance = 1; distance < slots.Length; distance++)
            {
                next += step;
                if (next < 0 || next >= slots.Length)
                {
                    if (!wrap)
                    {
                        break;
                    }

                    next = forward ? 0 : slots.Length - 1;
                }

                if (slots[next] is not (ID.NONE or ID.ALL) && slots[next] != current)
                {
                    return next;
                }
            }
        }

        return -1;
    }

    internal static Point EntryPoint(ScreenEdge edge, int x, int y, MyRectangle bounds)
    {
        switch (edge)
        {
            case ScreenEdge.Left: x = bounds.Right - JumpPixels; break;
            case ScreenEdge.Right: x = bounds.Left + JumpPixels; break;
            case ScreenEdge.Top: y = bounds.Bottom - JumpPixels; break;
            case ScreenEdge.Bottom: y = bounds.Top + JumpPixels; break;
            default: return Point.Empty;
        }

        return new Point(MouseLocation.Normalize(x, bounds.Left, bounds.Right - bounds.Left),
            MouseLocation.Normalize(y, bounds.Top, bounds.Bottom - bounds.Top));
    }
}
