using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.PowerToys.Settings.UI.Library;

namespace MouseWithoutBorders.Class;

// Published as one immutable object. A callback may retain it across a reload
// without retaining a mutable settings list, shortcut, or property wrapper.
internal sealed class InputSettings(MouseWithoutBordersProperties properties)
{
    internal int EasyMouse { get; } = properties.EasyMouse.Value;
    internal bool MoveMouseRelatively { get; } = properties.MoveMouseRelatively;
    internal bool DrawMouse { get; } = properties.DrawMouseCursor;
    internal bool HideMouse { get; } = properties.HideMouseAtScreenEdge;
    internal bool TransferFile { get; } = properties.TransferFile;
    internal bool BlockMouseAtCorners { get; } = properties.BlockMouseAtScreenCorners;
    internal bool MatrixOneRow { get; } = properties.MatrixOneRow;
    internal bool MatrixCircle { get; } = properties.WrapMouse;
    internal string MachineMatrixString { get; } = string.Join(",", properties.MachineMatrixString);
    internal ImmutableArray<string> Matrix { get; } = properties.MachineMatrixString
        .Select(static name => name?.Trim() ?? string.Empty).ToImmutableArray();
    internal FrozenSet<string> Machines { get; } = properties.MachineMatrixString
        .Where(static name => !string.IsNullOrWhiteSpace(name)).Select(static name => name.Trim())
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    internal bool DisableEasyMouseWhenForegroundWindowIsFullscreen { get; } = properties.DisableEasyMouseWhenForegroundWindowIsFullscreen;
    internal FrozenSet<string> ExcludedApps { get; } = properties.EasyMouseFullscreenSwitchBlockExcludedApps?.Value?
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase) ?? FrozenSet<string>.Empty;
    internal int HotKeySwitchMachine { get; } = properties.HotKeySwitchMachine.Value;
    internal InputShortcut HotKeySwitch2AllPC { get; } = new(properties.Switch2AllPCShortcut);
    internal InputShortcut HotKeyToggleEasyMouse { get; } = new(properties.ToggleEasyMouseShortcut);
    internal InputShortcut HotKeyLockMachine { get; } = new(properties.LockMachineShortcut);
    internal InputShortcut HotKeyReconnect { get; } = new(properties.ReconnectShortcut);
}

internal readonly record struct InputShortcut(bool Win, bool Ctrl, bool Alt, bool Shift, int Code)
{
    internal InputShortcut(HotkeySettings value)
        : this(value?.Win ?? false, value?.Ctrl ?? false, value?.Alt ?? false, value?.Shift ?? false, value?.Code ?? 0)
    {
    }

    internal bool Matches(int vkCode, bool winDown, bool ctrlDown, bool altDown, bool shiftDown) =>
        (Win || Ctrl || Alt || Shift || Code != 0) && vkCode == Code &&
        (!Win || winDown) && (!Alt || altDown) && (!Shift || shiftDown) && (!Ctrl || ctrlDown);
}
