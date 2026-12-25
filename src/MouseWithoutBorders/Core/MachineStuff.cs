// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

using Microsoft.PowerToys.Telemetry;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Localization;

// <summary>
//     Machine setup/switching implementation.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
namespace MouseWithoutBorders.Core;

internal static class MachineStuff
{
    private static readonly Lock McMatrixLock = new();

    internal const byte MAX_MACHINE = 4;
    private const byte MAX_SOCKET = MAX_MACHINE * 2;
    internal const long HEARTBEAT_TIMEOUT = 1500000; // 30 Mins

#pragma warning disable SA1307 // Accessible fields should begin with upper-case letter
    internal static ID desMachineID => Common.DesMachineID;
#pragma warning restore SA1307
#pragma warning disable SA1306 // Field should begin with a lower-case letter
    internal static string DesMachineName = string.Empty;
#pragma warning restore SA1306
#pragma warning disable SA1307 // Accessible fields should begin with upper-case letter
    internal static volatile ID newDesMachineID;
    internal static ID dropMachineID;
    internal static long lastJump = Environment.TickCount64;
    internal static MyRectangle desktopBounds = new();
    internal static MyRectangle primaryScreenBounds = new();
#pragma warning restore SA1307
    private static MachinePool _machinePool;

    internal static MachinePool MachinePool
    {
        get
        {
            _machinePool ??= new MachinePool();
            return _machinePool;
        }
    }

    internal static MyRectangle PrimaryScreenBounds => MachineStuff.primaryScreenBounds;

#pragma warning disable SA1306 // Field should begin with a lower-case letter
    private static MouseLocation pendingLocation;

    internal static void PublishLocation(MouseLocation location)
    {
        Interlocked.Exchange(ref pendingLocation, location);
        Common.EvSwitch.Set();
    }

    internal static MouseLocation TakeLocation() => Interlocked.Exchange(ref pendingLocation, null);
#pragma warning restore SA1306

    internal static ID NewDesMachineID
    {
        get => MachineStuff.newDesMachineID;
        set => MachineStuff.newDesMachineID = value;
    }

    internal static MyRectangle DesktopBounds => MachineStuff.desktopBounds;

    internal static Point MoveToMyNeighbourIfNeeded(
        int x, int y, ID current, InputSettings input, out ID next, bool remoteRequest = false)
    {
        next = current;
        if (Math.Abs((long)x) > 10)
        {
            Common.LastX = x;
        }

        if (Math.Abs((long)y) > 10)
        {
            Common.LastY = y;
        }

        if (current == ID.ALL || Environment.TickCount64 - Interlocked.Read(ref lastJump) < ScreenNavigation.SwitchDelayMs)
        {
            return Point.Empty;
        }

        // Local and relative input use the whole desktop. When a controller
        // maps absolute movement to a remote peer, it uses the primary screen.
        ID local = Common.MachineID;
        MyRectangle bounds = current == local ? DesktopBounds : PrimaryScreenBounds;
        var edge = ScreenNavigation.EdgeAt(x, y, bounds, input.BlockMouseAtCorners ? WinAPI.SensitivePoints : []);
        if (edge == ScreenEdge.None || input.Matrix.Length != MAX_MACHINE || Common.Sk is not { } owner)
        {
            return Point.Empty;
        }

        var routes = owner.Routes;
        Span<ID> slots = stackalloc ID[MAX_MACHINE];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = ScreenNavigation.Resolve(input.Matrix[i], local, Common.MachineName, routes);
        }

        int index = ScreenNavigation.Neighbor(slots, current, edge, input.MatrixOneRow, input.MatrixCircle);
        if (index < 0)
        {
            return Point.Empty;
        }

        ID candidate = slots[index];
        if (candidate == ID.NONE && remoteRequest && !input.MatrixOneRow && input.Matrix[index].Length > 0)
        {
            // In a fixed grid the controller might reach the adjacent PC
            // even when this receiver cannot. It will verify its own route.
            candidate = IdFromName(input.Matrix[index]);
        }

        if (candidate is ID.NONE or ID.ALL || candidate == current)
        {
            return Point.Empty;
        }

        next = candidate;
        return ScreenNavigation.EntryPoint(edge, x, y, bounds);
    }

    internal static bool RemoveDeadMachines(ID ip)
    {
        bool rv = false;

        // Here we are removing a dead machine by IP.
        foreach (MachineInf inf in MachineStuff.MachinePool.ListAllMachines())
        {
            if (inf.Id == ip)
            {
                if (MachinePool.SetMachineDisconnected(inf.Name))
                {
                    rv = true;
                }

                Logger.LogDebug("<><><><><>>><><><<><><><><><><><><><><>><><><><><><><><><><><" + Logger.MaskName(inf.Name));
            }
        }

        return rv;
    }

    internal static void RemoveDeadMachines()
    {
        // list of live/dead machines is now automatically up-to-date
        // if it changed we need to update the UI.
        // for now assume it changed.
        // Common.MachinePool.ResetIPAddressesForDeadMachines();
        // DoSomethingInUIThread(UpdateMenu);
        MachineStuff.UpdateMachinePoolStringSetting();

        // Make sure MachinePool still holds this machine.
        if (MachineStuff.MachinePool.LearnMachine(Common.MachineName))
        {
            _ = MachineStuff.MachinePool.TryUpdateMachineID(Common.MachineName, Common.MachineID, false);
        }
    }

    internal static string AddToMachinePool(DATA package)
    {
        // Log("********** AddToMachinePool called: " + package.src.ToString(CultureInfo.InvariantCulture));

        // There should be no duplicates in machine pool.
        string name = package.MachineName;

        // a few things happening here:
        // 1) find a matching machine (by name)
        // 2) update its ID and time
        // 3) logging
        // 4) updating some variables - desMachineID/newDesMachineID
        // 5) return the matched name (trimmed) - only in the event of a match
        if (MachineStuff.MachinePool.TryFindMachineByName(name, out MachineInf machineInfo))
        {
            _ = MachineStuff.MachinePool.TryUpdateMachineID(machineInfo.Name, machineInfo.Id, true);

            _ = MachineStuff.MachinePool.TryUpdateMachineID(machineInfo.Name, package.Src, true);

            RefreshDestination(machineInfo.Name, package.Src);

            return machineInfo.Name;
        }
        else
        {
            if (MachineStuff.MachinePool.LearnMachine(name))
            {
                _ = MachineStuff.MachinePool.TryUpdateMachineID(name, package.Src, true);
            }
            else
            {
                Logger.LogDebug("AddToMachinePool: could not add a new machine: " + Logger.MaskName(name));
                return "The 5th machine";
            }
        }

        // if (machineCount != saved)
        {
            // DoSomethingInUIThread(UpdateMenu);
            MachineStuff.UpdateMachinePoolStringSetting();
        }

        // NOTE(yuyoyuppe): automatically active "bidirectional" control between the machines.
        string[] st = new string[MachineStuff.MAX_MACHINE];
        Array.Fill(st, string.Empty);
        var machines = MachineStuff.MachinePool.ListAllMachines();
        for (int i = 0; i < machines.Count && i < MachineStuff.MAX_MACHINE; ++i)
        {
            if (machines[i].Id != ID.NONE && machines[i].Id != ID.ALL)
            {
                st[i] = machines[i].Name;
            }
        }

        if (!MachineStuff.MachineMatrix.SequenceEqual(st))
        {
            MachineStuff.MachineMatrix = st;
        }

        MachineStuff.SendMachineMatrix();

        Logger.LogDebug("Machine added: " + Logger.MaskName(name) + "/" + package.Src.ToString());
        UpdateClientSockets("AddToMachinePool");
        return name;
    }

    internal static void UpdateClientSockets(string logHeader)
    {
        Logger.LogDebug("UpdateClientSockets: " + logHeader);
        Common.Sk?.UpdateTCPClients();
    }

    private static SettingsForm settings;

    internal static SettingsForm Settings
    {
        get => MachineStuff.settings;
        set => MachineStuff.settings = value;
    }

    internal static void ShowSetupForm(bool reopenSockets = false, bool clearMatrix = true)
    {
        Logger.LogDebug("========== BEGIN THE SETUP EXPERIENCE ==========", true);
        if (string.IsNullOrWhiteSpace(Encryption.MyKey) || !Encryption.IsKeyValid(Encryption.MyKey, out _))
        {
            var key = Encryption.CreateRandomKey();
            Setting.Values.MyKey = key;
            Encryption.MyKey = key;
            Encryption.MagicNumber = Encryption.Get24BitHash(key);
            Encryption.GeneratedKey = true;
        }

        SetupPage2a.ResetFields();

        if (!WinAPI.IsCurrentSessionAllowed())
        {
            Logger.Log("Not physical console session.");
            _ = MessageBox.Show(
                Loc.T(
                    "请在物理控制台会话中运行桌无界。\r\n本程序不支持在远程桌面或虚拟机会话中运行。",
                    "Please run Desk without Borders in a physical console session.\r\nRemote Desktop and VM sessions are not supported."),
                Loc.AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Stop);
            return;
        }

        if (settings == null || settings.IsDisposed)
        {
            if (clearMatrix)
            {
                ClearComputerMatrix();
            }

            settings = new SettingsForm();
            settings.Show();
            settings.BringToFront();
            settings.Activate();
        }
        else
        {
            settings.WindowState = FormWindowState.Normal;
            settings.BringToFront();
            settings.Activate();
        }

        if (reopenSockets)
        {
            Common.ReopenSockets(true);
        }
    }

    internal static void CloseSetupForm()
    {
        if (settings != null)
        {
            settings.Close();
            settings = null;
        }
    }

    internal static void ShowMachineMatrix()
    {
        if (!Setting.Values.ShowOriginalUI)
        {
            return;
        }

        if (!WinAPI.IsCurrentSessionAllowed())
        {
            Common.ShowToolTip(
                Loc.T(
                    "桌无界无法在远程桌面或虚拟机会话中使用。",
                    "Desk without Borders cannot be used in Remote Desktop or VM sessions."),
                5000);
        }

#if NEW_SETTINGS_FORM
        Common.ShowSetupForm();
#else
        if (Setting.Values.FirstRun && !Setting.Values.IsPairingKeyModeMismatch && !Common.AtLeastOneSocketConnected())
        {
            MachineStuff.ShowSetupForm();
        }
        else
        {
            PowerToysTelemetry.Log.WriteEvent(new MouseWithoutBorders.Telemetry.MouseWithoutBordersOldUIOpenedEvent());

            if (Common.MatrixForm == null || Common.MatrixForm.IsDisposed)
            {
                Common.MatrixForm = new FrmMatrix();
                Common.MatrixForm.Show();

                if (Common.MainForm != null)
                {
                    Common.MainForm.NotifyIcon.Visible = false;
                    Common.MainForm.NotifyIcon.Visible = Setting.Values.ShowOriginalUI;
                }
            }
            else
            {
                Common.MatrixForm.WindowState = FormWindowState.Normal;
                Common.MatrixForm.BringToFront();
                Common.MatrixForm.Activate();
            }
        }
#endif
    }

    internal static void ShowLogsPage()
    {
        if (!WinAPI.IsCurrentSessionAllowed())
        {
            Common.ShowToolTip(
                Loc.T(
                    "桌无界无法在远程桌面或虚拟机会话中使用。",
                    "Desk without Borders cannot be used in Remote Desktop or VM sessions."),
                5000);
        }

        if (Common.MatrixForm == null || Common.MatrixForm.IsDisposed)
        {
            Common.MatrixForm = new FrmMatrix();
            Common.MatrixForm.Show();

            if (Common.MainForm != null)
            {
                Common.MainForm.NotifyIcon.Visible = false;
                Common.MainForm.NotifyIcon.Visible = Setting.Values.ShowOriginalUI;
            }
        }
        else
        {
            Common.MatrixForm.WindowState = FormWindowState.Normal;
            Common.MatrixForm.BringToFront();
            Common.MatrixForm.Activate();
        }

        Common.MatrixForm.SelectLogsPage();
    }

    private static string[] mcMatrix;

    internal static string[] MachineMatrix
    {
        get
        {
            lock (McMatrixLock)
            {
                if (mcMatrix == null)
                {
                    string s = Setting.Values.MachineMatrixString;

                    if (!string.IsNullOrEmpty(s))
                    {
                        mcMatrix = s.Split(new char[] { ',' });

                        if (mcMatrix == null || mcMatrix.Length != MAX_MACHINE)
                        {
                            mcMatrix = new string[MAX_MACHINE] { string.Empty, string.Empty, string.Empty, string.Empty };
                        }
                    }
                    else
                    {
                        mcMatrix = new string[MAX_MACHINE] { string.Empty, string.Empty, string.Empty, string.Empty };
                    }
                }

                return mcMatrix;
            }
        }

        set => SetMachineMatrix(value);
    }

    internal static void SetMachineMatrix(string[] names, bool? oneRow = null, bool? wrap = null)
    {
        lock (McMatrixLock)
        {
            if (names == null)
            {
                mcMatrix = null; // Reload from the published settings on the next read.
                return;
            }

            mcMatrix = (string[])names.Clone();
            Setting.Values.SetMachineMatrix(mcMatrix, oneRow, wrap);
        }

        Common.DoSomethingInUIThread(() =>
        {
            Common.MainForm.ChangeIcon(-1);
            Common.MainForm.UpdateNotifyIcon();
        });
    }

    internal static void UpdateMachinePoolStringSetting()
    {
        Setting.Values.MachinePoolString = MachineStuff.MachinePool.SerializedAsString();
    }

    internal static void SendMachineMatrix()
    {
        var input = Setting.Values.Input;
        if (input.Matrix.Length != MAX_MACHINE || Common.Sk is not { } owner || owner.ConnectionLifetime.IsCancellationRequested)
        {
            return;
        }

        var package = new DATA
        {
            Des = ID.ALL,
            Type = PackageType.Matrix
                | (input.MatrixCircle ? PackageType.MatrixSwapFlag : 0)
                | (input.MatrixOneRow ? 0 : PackageType.MatrixTwoRowFlag),
        };

        Span<MessagePacket> cells = stackalloc MessagePacket[MAX_MACHINE];
        for (int i = 0; i < cells.Length; i++)
        {
            package.MachineName = input.Matrix[i];
            package.Src = (ID)(i + 1);
            package.Id = Interlocked.Increment(ref Package.PackageID);
            cells[i] = package.Packet;
        }

        foreach (TcpSk route in owner.Routes)
        {
            if (route.Available && input.Machines.Contains(route.MachineName.Trim()))
            {
                route.Sender.EnqueueMatrix(cells);
            }
        }
    }

    internal static void UpdateMachineMatrix(string[] names, PackageType type)
    {
        SetMachineMatrix(names, (type & PackageType.MatrixTwoRowFlag) == 0,
            (type & PackageType.MatrixSwapFlag) != 0);
        InitAndCleanup.ReopenSocketDueToReadError = true;
        UpdateClientSockets(nameof(UpdateMachineMatrix));
        Setting.Values.Changed = true;
    }

    internal static void RefreshDestination(string name, ID id)
    {
        if (id == desMachineID || !string.Equals(name, DesMachineName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var owner = Common.Sk;
        long generation = Common.ControlGeneration;
        Common.DoSomethingInTheInputCallbackThread(() =>
        {
            if (generation == Common.ControlGeneration && ReferenceEquals(owner, Common.Sk) &&
                owner?.FindRoute(id) is { } route && string.Equals(route.MachineName, name, StringComparison.OrdinalIgnoreCase))
            {
                SwitchToMachine(name);
            }
        }, blocking: false);
    }

    internal static void SwitchToMachine(string name)
    {
        Common.DoSomethingInTheInputCallbackThread(() =>
        {
            ID id = ScreenNavigation.Resolve(name.Trim(), Common.MachineID, Common.MachineName,
                Common.Sk is { } owner ? owner.Routes : []);
            Point center = Common.GetHiddenCursorPosition();
            if (Event.TrySwitch(id, center, byMouse: false))
            {
                Common.UpdateMultipleModeIconAndMenu();
            }
        }, blocking: false);
    }

    internal static void SwitchToMultipleMode(bool multipleMode, bool centerScreen)
    {
        if (Common.InputCallbackForm != null && System.Threading.Thread.CurrentThread.ManagedThreadId != Common.InputCallbackThreadID)
        {
            Common.DoSomethingInTheInputCallbackThread(() => SwitchToMultipleMode(multipleMode, centerScreen), blocking: false);
            return;
        }

        if (multipleMode)
        {
            PowerToysTelemetry.Log.WriteEvent(new MouseWithoutBorders.Telemetry.MouseWithoutBordersMultipleModeEvent());
        }

        ID target = multipleMode ? ID.ALL : Common.MachineID;
        if (desMachineID != target && desMachineID != Common.MachineID && desMachineID != ID.NONE)
        {
            Common.SendPackage(desMachineID, PackageType.HideMouse);
        }

        NewDesMachineID = Common.DesMachineID = target;
        if (centerScreen)
        {
            Common.MoveMouseToCenter();
        }

        InitAndCleanup.ReleaseAllKeys();
        Common.UpdateMultipleModeIconAndMenu();
    }

    internal static bool CheckSecondInstance(bool sendMessage = false)
    {
        int h;

        if ((h = NativeMethods.FindWindow(null, Setting.Values.MyID)) > 0)
        {
            if (sendMessage)
            {
                _ = NativeMethods.PostMessage((IntPtr)h, NativeMethods.WM_SHOW_SETTINGS_FORM, IntPtr.Zero, IntPtr.Zero);
            }

            return true;
        }

        return false;
    }

#pragma warning disable SA1307 // Accessible fields should begin with upper-case letter
    internal static EventWaitHandle oneInstanceCheck;
#pragma warning restore SA1307

    internal static void AssertOneInstancePerDesktopSession()
    {
        string eventName = $"Global\\{Application.ProductName}-{FrmAbout.AssemblyVersion}-{WinAPI.GetMyDesktop()}-{Common.CurrentProcess.SessionId}";
        oneInstanceCheck = new EventWaitHandle(false, EventResetMode.ManualReset, eventName, out bool created);

        if (!created)
        {
            Logger.TelemetryLogTrace($"Second instance found: {eventName}.", SeverityLevel.Warning, true);
            Common.CurrentProcess.KillProcess(true);
        }
    }

    internal static ID IdFromName(string name)
    {
        return MachineStuff.MachinePool.ResolveID(name);
    }

    internal static string NameFromID(ID id)
    {
        foreach (MachineInf inf in MachineStuff.MachinePool.TryFindMachineByID(id))
        {
            if (!string.IsNullOrEmpty(inf.Name))
            {
                return inf.Name;
            }
        }

        return null;
    }

    internal static bool InMachineMatrix(string name)
    {
        if (MachineMatrix == null || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        foreach (string st in MachineMatrix)
        {
            if (!string.IsNullOrWhiteSpace(st) && st.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static void ClearComputerMatrix()
    {
        MachineStuff.MachineMatrix = new string[MachineStuff.MAX_MACHINE] { Common.MachineName.Trim(), string.Empty, string.Empty, string.Empty };
        MachineStuff.MachinePool.Initialize(new string[] { Common.MachineName });
        MachineStuff.UpdateMachinePoolStringSetting();
    }
}
