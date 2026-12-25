// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;

using MouseWithoutBorders.Core;

namespace MouseWithoutBorders.Class;

// One immutable location per switch. Only local repositioning is deferred to
// the helper thread. Remote anchors are sent during the switch itself.
internal sealed record MouseLocation(ID Target, long Generation, Point Position, bool Pixels)
{
    internal Point ToPixels(MyRectangle bounds) => Pixels ? Position : new Point(
        bounds.Left + (int)((long)Position.X * (bounds.Right - bounds.Left) / 65535),
        bounds.Top + (int)((long)Position.Y * (bounds.Bottom - bounds.Top) / 65535));

    internal static int Normalize(int value, int origin, int size) =>
        (int)Math.Clamp(((long)value - origin) * 65535 / Math.Max(1, size), 0, 65535);

    internal MessagePacket Anchor(MyRectangle bounds) => new()
    {
        Type = PackageType.Mouse,
        Des = Target,
        Md = new MOUSEDATA
        {
            dwFlags = WM.WM_MOUSEMOVE,
            X = Pixels ? Normalize(Position.X, bounds.Left, bounds.Right - bounds.Left) : Math.Clamp(Position.X, 0, 65535),
            Y = Pixels ? Normalize(Position.Y, bounds.Top, bounds.Bottom - bounds.Top) : Math.Clamp(Position.Y, 0, 65535),
        },
    };
}
