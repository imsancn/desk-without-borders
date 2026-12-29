// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Microsoft.PowerToys.Settings.UI.Library;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Exceptions;

using Clipboard = MouseWithoutBorders.Core.Clipboard;
using Thread = MouseWithoutBorders.Core.Thread;

// Log is enough
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#CheckClipboard()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#CheckForDesktopSwitchEvent(System.Boolean)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#SetAsStartupItem(System.Boolean)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#HelperThread()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#GetMyStorageDir()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#MouseEvent(MouseWithoutBorders.MOUSEDATA)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#KeybdEvent(MouseWithoutBorders.KEYBDDATA)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#ImpersonateLoggedOnUserAndDoSomething(System.Threading.ThreadStart)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#StartMouseWithoutBordersService()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#HookClipboard()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#ReceiveClipboardData(MouseWithoutBorders.DATA,System.Boolean)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#ReceiverCallback(System.Object)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#ConnectAndGetData(System.Object)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#CheckNewVersion()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#StartServiceAndSendLogoffSignal()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#GetScreenConfig()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#CaptureScreen()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#InitEncryption()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#ToggleIcon()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#GetNameAndIPAddresses()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#Cleanup()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Maintainability", "CA1506:AvoidExcessiveClassCoupling", Scope = "type", Target = "MouseWithoutBorders.Common", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Maintainability", "CA1502:AvoidExcessiveComplexity", Scope = "member", Target = "MouseWithoutBorders.Common.#ConnectAndGetData(System.Object)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Maintainability", "CA1502:AvoidExcessiveComplexity", Scope = "member", Target = "MouseWithoutBorders.Common.#ProcessPackage(MouseWithoutBorders.DATA)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#SetOEMBackground(System.Boolean)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#get_Machine_Pool()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#SetOEMBackground(System.Boolean,System.String)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#GetNewImageAndSaveTo(System.String,System.String)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#CreateLowIntegrityProcess(System.String,System.String,System.Int32)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.Common.#LogAll()", MessageId = "System.String.Format(System.IFormatProvider,System.String,System.Object[])", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.Common.#CheckForDesktopSwitchEvent(System.Boolean)", MessageId = "MouseWithoutBorders.NativeMethods.SendMessage(System.IntPtr,System.Int32,System.IntPtr,System.IntPtr)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.Common.#DragDropStep04()", MessageId = "MouseWithoutBorders.NativeMethods.SendMessage(System.IntPtr,System.Int32,System.IntPtr,System.IntPtr)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.Common.#CreateLowIntegrityProcess(System.String,System.String,System.Int32)", MessageId = "MouseWithoutBorders.NativeMethods.WaitForSingleObject(System.IntPtr,System.Int32)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.Common.#GetText(System.IntPtr)", MessageId = "MouseWithoutBorders.NativeMethods.GetWindowText(System.IntPtr,System.Text.StringBuilder,System.Int32)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.Common.#ImpersonateLoggedOnUserAndDoSomething(System.Threading.ThreadStart)", MessageId = "MouseWithoutBorders.NativeMethods.WTSQueryUserToken(System.UInt32,System.IntPtr@)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#CreateLowIntegrityProcess(System.String,System.String,System.Int32,System.Boolean,System.Int64)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#CreateProcessInInputDesktopSession(System.String,System.String,System.String,System.Boolean,System.Int16)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#ReceiveClipboardDataUsingTCP(MouseWithoutBorders.DATA,System.Boolean,System.Net.Sockets.Socket)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#UpdateMachineMatrix(MouseWithoutBorders.DATA)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.Common.#ReopenSockets(System.Boolean)", Justification = "Dotnet port with style preservation")]

// <summary>
//     Most of the helper methods.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
namespace MouseWithoutBorders.Core;

internal static class Common
{
    private static InputHook hook;
    private static FrmMatrix matrixForm;
    private static FrmInputCallback inputCallbackForm;
    private static FrmAbout aboutForm;
#pragma warning disable SA1307 // Accessible fields should begin with upper-case letter
    internal static Thread helper;
    internal static int screenWidth;
    internal static int screenHeight;
#pragma warning restore SA1307
    private static int lastX;
    private static int lastY;

    private static volatile bool mainFormVisible = true;
    private static bool runOnLogonDesktop;
    private static bool runOnScrSaverDesktop;

#pragma warning disable SA1307 // Accessible fields should begin with upper-case letter
    internal static int[] toggleIcons;
    internal static int toggleIconsIndex;
#pragma warning restore SA1307
    internal const int TOGGLE_ICONS_SIZE = 4;
    internal const int ICON_ONE = 0;
    internal const int ICON_ALL = 1;
    internal const int ICON_SMALL_CLIPBOARD = 2;
    internal const int ICON_BIG_CLIPBOARD = 3;
    internal const int ICON_ERROR = 4;
    internal const int JUST_GOT_BACK_FROM_SCREEN_SAVER = 9999;

    internal const int NETWORK_STREAM_BUF_SIZE = 64 * 1024;
    internal static readonly EventWaitHandle EvSwitch = new(false, EventResetMode.AutoReset);
    private static Point lastPos;
#pragma warning disable SA1307 // Accessible fields should begin with upper-case names
    internal static int switchCount;
#pragma warning restore SA1307
    private static long lastReconnectByHotKeyTime;
#pragma warning disable SA1307 // Accessible fields should begin with upper-case names
    internal static int tcpPort;
#pragma warning restore SA1307
    private static bool secondOpenSocketTry;
    private static string binaryName;

    internal static Process CurrentProcess { get; set; }

    internal static string BinaryName
    {
        get => Common.binaryName;
        set => Common.binaryName = value;
    }

    internal static bool SecondOpenSocketTry
    {
        get => Common.secondOpenSocketTry;
        set => Common.secondOpenSocketTry = value;
    }

    internal static long LastReconnectByHotKeyTime
    {
        get => Common.lastReconnectByHotKeyTime;
        set => Common.lastReconnectByHotKeyTime = value;
    }

    internal static int SwitchCount
    {
        get => Common.switchCount;
        set => Common.switchCount = value;
    }

    internal static Point LastPos
    {
        get => Common.lastPos;
        set => Common.lastPos = value;
    }

    internal static FrmAbout AboutForm
    {
        get => Common.aboutForm;
        set => Common.aboutForm = value;
    }

    internal static FrmInputCallback InputCallbackForm
    {
        get => Common.inputCallbackForm;
        set => Common.inputCallbackForm = value;
    }

    internal static int PaintCount { get; set; }

    internal static bool RunOnScrSaverDesktop
    {
        get => Common.runOnScrSaverDesktop;
        set => Common.runOnScrSaverDesktop = value;
    }

    internal static bool RunOnLogonDesktop
    {
        get => Common.runOnLogonDesktop;
        set => Common.runOnLogonDesktop = value;
    }

    internal static bool RunWithNoAdminRight { get; set; }

    internal static int LastX
    {
        get => Common.lastX;
        set => Common.lastX = value;
    }

    internal static int LastY
    {
        get => Common.lastY;
        set => Common.lastY = value;
    }

    internal static int[] ToggleIcons => Common.toggleIcons;

    internal static int ScreenHeight => Common.screenHeight;

    internal static int ScreenWidth => Common.screenWidth;

    internal static int ToggleIconsIndex
    {
        // get { return Common.toggleIconsIndex; }
        set => Common.toggleIconsIndex = value;
    }

    internal static InputHook Hook
    {
        get => Common.hook;
        set => Common.hook = value;
    }

    internal static volatile SocketStuff Sk;

    private static long controlGeneration;

    private static ControlSession control = new(ID.NONE, 0, null);

    internal static ControlSession ActiveControl => Volatile.Read(ref control);

    internal static long ControlGeneration => ActiveControl.Generation;

    internal static FrmScreen MainForm { get; set; }

    internal static volatile FrmMouseCursor MouseCursorForm;

    internal static FrmMatrix MatrixForm
    {
        get => Common.matrixForm;
        set => Common.matrixForm = value;
    }

    internal static ID DesMachineID
    {
        get => ActiveControl.Target;
        set => SelectControl(value, null);
    }

    internal static ControlSession SelectControl(ID target, TcpSk destination)
    {
        var next = new ControlSession(target, Interlocked.Increment(ref controlGeneration), destination);
        MachineStuff.DesMachineName = destination?.MachineName ?? (target == ID.ALL ? null : MachineName);
        Volatile.Write(ref control, next);
        return next;
    }

    internal static ID MachineID => (ID)Setting.Values.MachineId;

    internal static string MachineName { get; set; }

    internal static bool MainFormVisible
    {
        get => Common.mainFormVisible;
        set => Common.mainFormVisible = value;
    }

    internal static Mutex SocketMutex { get; set; } // Synchronization between MouseWithoutBorders running in different desktops

    // TODO: For telemetry only, to be removed.
    private static int socketMutexBalance;

    internal static void ReleaseSocketMutex()
    {
        if (SocketMutex != null)
        {
            Logger.LogDebug("SOCKET MUTEX BEGIN RELEASE.");

            try
            {
                _ = Interlocked.Decrement(ref socketMutexBalance);
                SocketMutex.ReleaseMutex();
            }
            catch (ApplicationException e)
            {
                // The current thread does not own the mutex, the thread acquired it will own it.
                Logger.TelemetryLogTrace($"{nameof(ReleaseSocketMutex)}: {e.Message}. {Thread.CurrentThread.ManagedThreadId}/{UIThreadID}.", SeverityLevel.Warning);
            }

            Logger.LogDebug("SOCKET MUTEX RELEASED.");
        }
        else
        {
            Logger.LogDebug("SOCKET MUTEX NULL.");
        }
    }

    internal static void AcquireSocketMutex()
    {
        if (SocketMutex != null)
        {
            Logger.LogDebug("SOCKET MUTEX BEGIN WAIT.");
            int waitTimeout = 60000; // TcpListener.Stop may take very long to complete for some reason.

            int socketMutexBalance = int.MinValue;

            bool acquireMutex = ExecuteAndTrace(
                "Waiting for sockets to close",
                () =>
                {
                    socketMutexBalance = Interlocked.Increment(ref Common.socketMutexBalance);
                    _ = SocketMutex.WaitOne(waitTimeout); // The app now requires .Net 4.0. Note: .Net20RTM does not have the one-parameter version of the API.
                },
                TimeSpan.FromSeconds(5));

            // Took longer than expected.
            if (!acquireMutex)
            {
                Process[] ps = Process.GetProcessesByName(Common.BinaryName);
                Logger.TelemetryLogTrace($"Balance: {socketMutexBalance}, Active: {WinAPI.IsMyDesktopActive()}, Sid/Console: {Process.GetCurrentProcess().SessionId}/{NativeMethods.WTSGetActiveConsoleSessionId()}, Desktop/Input: {WinAPI.GetMyDesktop()}/{WinAPI.GetInputDesktop()}, count: {ps?.Length}.", SeverityLevel.Warning);
            }

            Logger.LogDebug("SOCKET MUTEX ENDED.");
        }
        else
        {
            Logger.LogDebug("SOCKET MUTEX NULL.");
        }
    }

    internal static bool BlockingUI { get; private set; }

    internal static bool ExecuteAndTrace(string actionName, Action action, TimeSpan timeout, bool restart = false)
    {
        bool rv = true;
        Logger.LogDebug(actionName);
        bool done = false;

        BlockingUI = true;

        if (restart)
        {
            Common.MainForm.Text = Setting.Values.MyIdEx;

            /* closesocket() rarely gets stuck for some reason inside ntdll!ZwClose ...=>... afd!AfdCleanupCore.
             * There is no good workaround for it so far, still working with [Winsock 2.0 Discussions] to address the issue.
             * */
            new Thread(
                () =>
            {
                for (int i = 0; i < timeout.TotalSeconds; i++)
                {
                    Thread.Sleep(1000);

                    if (done)
                    {
                        return;
                    }
                }

                Logger.TelemetryLogTrace($"[{actionName}] took more than {(long)timeout.TotalSeconds}, restarting the process.", SeverityLevel.Warning, true);

                string desktop = WinAPI.GetMyDesktop();
                MachineStuff.oneInstanceCheck?.Close();
                _ = Process.Start(Application.ExecutablePath, desktop);
                Logger.LogDebug($"Started on desktop {desktop}");

                Process.GetCurrentProcess().KillProcess(true);
            },
                $"{actionName} watchdog").Start();
        }

        Stopwatch timer = Stopwatch.StartNew();

        try
        {
            action();
        }
        finally
        {
            done = true;
            BlockingUI = false;

            if (restart)
            {
                Common.MainForm.Text = Setting.Values.MyID;
            }

            timer.Stop();

            if (timer.Elapsed > timeout)
            {
                rv = false;

                if (!restart)
                {
                    Logger.TelemetryLogTrace($"[{actionName}] took more than {(long)timeout.TotalSeconds}: {(long)timer.Elapsed.TotalSeconds}.", SeverityLevel.Warning);
                }
            }
        }

        return rv;
    }

    internal static byte[] GetBytes(string st)
    {
        return ASCIIEncoding.ASCII.GetBytes(st);
    }

    internal static string GetString(byte[] bytes)
    {
        return ASCIIEncoding.ASCII.GetString(bytes);
    }

    internal static byte[] GetBytesU(string st)
    {
        return ASCIIEncoding.Unicode.GetBytes(st);
    }

    internal static string GetStringU(byte[] bytes)
    {
        return ASCIIEncoding.Unicode.GetString(bytes);
    }

    internal static int UIThreadID { get; set; }

    internal static void DoSomethingInUIThread(Action action, bool blocking = false)
    {
        InvokeInFormThread(MainForm, UIThreadID, action, blocking);
    }

    internal static int InputCallbackThreadID { get; set; }

    internal static void DoSomethingInTheInputCallbackThread(Action action, bool blocking = true)
    {
        InvokeInFormThread(InputCallbackForm, InputCallbackThreadID, action, blocking);
    }

    private static void InvokeInFormThread(System.Windows.Forms.Form form, int threadId, Action action, bool blocking)
    {
        if (form != null)
        {
            int currentThreadId = Thread.CurrentThread.ManagedThreadId;

            if (currentThreadId == threadId)
            {
                action();
            }
            else
            {
                bool done = false;

                try
                {
                    Action callback = () =>
                    {
                        try
                        {
                            action();
                        }
                        catch (Exception e)
                        {
                            Logger.Log(e);
                        }
                        finally
                        {
                            done = true;
                        }
                    };
                    _ = form.BeginInvoke(callback);
                }
                catch (Exception e)
                {
                    done = true;
                    Logger.Log(e);
                }

                while (blocking && !done)
                {
                    Thread.Sleep(16);

                    if (currentThreadId == UIThreadID || currentThreadId == InputCallbackThreadID)
                    {
                        Application.DoEvents();
                    }
                }
            }
        }
    }

    internal static void SendPackage(ID des, PackageType packageType)
    {
        if (!DATA.IsExtended(packageType))
        {
            SendMessage(new MessagePacket { Type = packageType, Des = des });
            return;
        }

        DATA package = new();
        package.Type = packageType;
        package.Des = des;
        package.MachineName = MachineName;

        SkSend(package, null);
    }

    internal static void SendHeartBeat(bool initial = false)
    {
        SendPackage(ID.ALL, initial && Encryption.GeneratedKey ? PackageType.Heartbeat_ex : PackageType.Heartbeat);
    }

    internal static void SendNextMachine(SocketStuff owner, TcpSk source, ID nextMachine, Point requestedXY)
    {
        ID controller = (ID)source.MachineId;
        if (!ReferenceEquals(owner, Sk) || owner.ConnectionLifetime.IsCancellationRequested || !source.Available ||
            owner.FindRoute(controller) is not { } route || !ReferenceEquals(route.Peer, source.Peer) ||
            !source.Peer.TryRequestSwitch(Environment.TickCount64))
        {
            return;
        }

        // A delayed request must never be redirected to a new connection group.
        route.Sender.Enqueue(new MessagePacket
        {
            Type = PackageType.NextMachine,
            Src = MachineID,
            Des = controller,
            Id = Interlocked.Increment(ref Package.PackageID),
            Md = new() { X = requestedXY.X, Y = requestedXY.Y, WheelDelta = (int)nextMachine },
        }, ControlGeneration);
    }

    private static ulong lastInputEventCount;
    private static ulong lastRealInputEventCount;

    internal static void SendAwakeBeat()
    {
        if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && WinAPI.IsMyDesktopActive() &&
            Setting.Values.BlockScreenSaver && lastRealInputEventCount != Event.RealInputEventCount)
        {
            SendPackage(ID.ALL, PackageType.Awake);
        }
        else
        {
            SendHeartBeat();
        }

        lastInputEventCount = Event.InputEventCount;
        lastRealInputEventCount = Event.RealInputEventCount;
    }

    internal static void HumanBeingDetected()
    {
        if (lastInputEventCount == Event.InputEventCount)
        {
            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && WinAPI.IsMyDesktopActive())
            {
                PokeMyself();
            }
        }

        lastInputEventCount = Event.InputEventCount;
    }

    private static void PokeMyself()
    {
        int x, y = 0;

        for (int i = 0; i < 10; i++)
        {
            x = Encryption.Ran.Next(-9, 10);
            InputSimulation.MoveMouseRelative(x, y);
            Thread.Sleep(50);
            InputSimulation.MoveMouseRelative(-x, -y);
            Thread.Sleep(50);

            if (lastInputEventCount != Event.InputEventCount)
            {
                break;
            }
        }
    }

    internal static void InitLastInputEventCount()
    {
        lastInputEventCount = Event.InputEventCount;
        lastRealInputEventCount = Event.RealInputEventCount;
    }

    internal static void SendHello()
    {
        SendPackage(ID.ALL, PackageType.Hello);
    }

    /*
    internal static void SendHi()
    {
        SendPackage(IP.ALL, PackageType.hi);
    }
     * */

    internal static void SendByeBye()
    {
        Logger.LogDebug($"{nameof(SendByeBye)}");
        SendPackage(ID.ALL, PackageType.ByeBye);
    }

    internal static void SendClipboardBeat()
    {
        SendPackage(ID.ALL, PackageType.Clipboard);
    }

    internal static void ProcessByeByeMessage(DATA package, SocketStuff owner, TcpSk source)
    {
        if (!ReferenceEquals(Sk, owner) || owner.ConnectionLifetime.IsCancellationRequested || package.Src != (ID)source.MachineId)
        {
            return;
        }

        ControlSession session = ActiveControl;
        if (session.IsCurrentPeer(source))
        {
            RequestControlRecovery(owner, session, session.Destination);
        }

        _ = MachineStuff.RemoveDeadMachines(package.Src);
    }

    internal static long GetTick() // ms
    {
        return DateTime.Now.Ticks / 10000;
    }

    internal static void SetToggleIcon(int[] toggleIcons)
    {
        Logger.LogDebug($"{nameof(SetToggleIcon)}: {toggleIcons?.FirstOrDefault()}");
        Common.toggleIcons = toggleIcons;
        toggleIconsIndex = 0;
    }

    internal static string CaptureScreen()
    {
        try
        {
            string fileName = GetMyStorageDir() + @"ScreenCaptureByDWB.png";
            int w = MachineStuff.desktopBounds.Right - MachineStuff.desktopBounds.Left;
            int h = MachineStuff.desktopBounds.Bottom - MachineStuff.desktopBounds.Top;
            Bitmap bm = new(w, h);
            Graphics g = Graphics.FromImage(bm);
            Size s = new(w, h);
            g.CopyFromScreen(MachineStuff.desktopBounds.Left, MachineStuff.desktopBounds.Top, 0, 0, s);
            bm.Save(fileName, ImageFormat.Png);
            bm.Dispose();
            return fileName;
        }
        catch (Exception e)
        {
            Logger.Log(e);
            return null;
        }
    }

    private static void PrepareScreenCapture()
    {
        Common.DoSomethingInUIThread(() =>
        {
            if (!DragDrop.MouseDown && Helper.SendMessageToHelper(0x401, IntPtr.Zero, IntPtr.Zero) > 0)
            {
                Common.MMSleep(0.2);
                InputSimulation.SendKey(new KEYBDDATA() { wVk = (int)VK.SNAPSHOT });
                InputSimulation.SendKey(new KEYBDDATA() { dwFlags = (int)WM.LLKHF.UP, wVk = (int)VK.SNAPSHOT });

                Logger.LogDebug("PrepareScreenCapture: SNAPSHOT simulated.");

                _ = NativeMethods.MoveWindow(
                    (IntPtr)NativeMethods.FindWindow(null, Helper.HELPER_FORM_TEXT),
                    MachineStuff.DesktopBounds.Left,
                    MachineStuff.DesktopBounds.Top,
                    MachineStuff.DesktopBounds.Right - MachineStuff.DesktopBounds.Left,
                    MachineStuff.DesktopBounds.Bottom - MachineStuff.DesktopBounds.Top,
                    false);

                _ = Helper.SendMessageToHelper(0x406, IntPtr.Zero, IntPtr.Zero, false);
            }
            else
            {
                Logger.Log("PrepareScreenCapture: Validation failed.");
            }
        });
    }

    internal static void OpenImage(string file)
    {
        string paint = Path.Combine(Environment.SystemDirectory, "mspaint.exe");
        string argument = $"\"{Path.GetFullPath(file)}\"";
        string desktop = WinAPI.GetInputDesktop();
        if (File.Exists(paint))
        {
            try
            {
                if (Launch.CreateProcessInInputDesktopSession($"\"{paint}\"", argument, desktop, 1) != 0)
                {
                    return;
                }
            }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode is 2 or 3)
            {
                // Paint may have been removed between the file check and launch.
            }
        }

        // Explorer resolves the image association in the interactive user's session.
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        if (Launch.CreateProcessInInputDesktopSession($"\"{explorer}\"", argument, desktop, 1) == 0)
        {
            throw new IOException("Could not open the screenshot in the interactive session.");
        }
    }

    internal static void SendImage(string machine, string file)
    {
        Clipboard.LastDragDropFile = file;

        // Send ClipboardCapture
        if (machine.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            SendPackage(ID.ALL, PackageType.ClipboardCapture);
        }
        else
        {
            ID id = MachineStuff.MachinePool.ResolveID(machine);
            if (id != ID.NONE)
            {
                SendPackage(id, PackageType.ClipboardCapture);
            }
        }
    }

    internal static void SendImage(ID src, string file)
    {
        Clipboard.LastDragDropFile = file;

        // Send ClipboardCapture
        SendPackage(src, PackageType.ClipboardCapture);
    }

    internal static void ShowToolTip(string tip, int timeOutInMilliseconds = 5000, ToolTipIcon icon = ToolTipIcon.Info, bool showBalloonTip = true, bool forceEvenIfHidingOldUI = false, string logText = null)
    {
        if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
        {
            DoSomethingInUIThread(() =>
            {
                bool shownInActiveWindow = false;
                if (Setting.Values.FirstRun && MachineStuff.Settings != null && !MachineStuff.Settings.IsDisposed)
                {
                    MachineStuff.Settings.ShowTip(icon, tip, timeOutInMilliseconds);
                    if (System.Windows.Forms.Form.ActiveForm == MachineStuff.Settings)
                    {
                        shownInActiveWindow = true;
                    }
                }

                if (Common.MatrixForm != null && !Common.MatrixForm.IsDisposed)
                {
                    Common.MatrixForm.ShowTip(icon, tip, timeOutInMilliseconds);
                    if (System.Windows.Forms.Form.ActiveForm == Common.MatrixForm)
                    {
                        shownInActiveWindow = true;
                    }
                }

                if (showBalloonTip && !shownInActiveWindow)
                {
                    if (MainForm != null)
                    {
                        MainForm.ShowToolTip(tip, timeOutInMilliseconds, icon, forceEvenIfHidingOldUI: forceEvenIfHidingOldUI);
                    }
                    else
                    {
                        Logger.Log(logText ?? tip);
                    }
                }
            });
        }
    }

    private static FrmMessage topMostMessageForm;

    internal static void ToggleShowTopMostMessage(string text, string bigText, int timeOut)
    {
        DoSomethingInUIThread(() =>
        {
            if (topMostMessageForm == null)
            {
                topMostMessageForm = new FrmMessage(text, bigText, timeOut);
                topMostMessageForm.Show();
            }
            else
            {
                FrmMessage currentMessageForm = topMostMessageForm;
                topMostMessageForm = null;
                currentMessageForm.Close();
            }
        });
    }

    internal static void HideTopMostMessage()
    {
        DoSomethingInUIThread(() =>
        {
            topMostMessageForm?.Close();
        });
    }

    internal static void NullTopMostMessage()
    {
        DoSomethingInUIThread(() =>
        {
            if (topMostMessageForm != null)
            {
                topMostMessageForm = null;
            }
        });
    }

    internal static bool IsTopMostMessageNotNull()
    {
        return topMostMessageForm != null;
    }

    internal static bool HasConnectedSocketTo(ID remoteMachineID) =>
        remoteMachineID == MachineID || Sk?.FindRoute(remoteMachineID) != null;

    // This positive write check is used by the bulk clipboard handshake, never
    // by edge detection or the machine pool. A probe also obeys clipboard order.
    internal static bool IsConnectedTo(ID remoteMachineID, SocketStuff owner = null)
    {
        if (remoteMachineID == MachineID)
        {
            return true;
        }

        SocketStuff sk = owner ?? Sk;
        TcpSk route = sk?.FindRoute(remoteMachineID);
        if (route == null)
        {
            return false;
        }

        var probe = new MessagePacket { Type = PackageType.Hi, Src = MachineID, Des = remoteMachineID };
        Task<bool> sent = route.Sender.FenceAsync(probe);
        return sent.Wait(SocketStuff.CONNECT_TIMEOUT) && sent.Result &&
            !sk.ConnectionLifetime.IsCancellationRequested && ReferenceEquals(route, sk.FindRoute(remoteMachineID));
    }

    internal static void SkSend(DATA data, uint? exceptDes, SocketStuff owner = null)
    {
        SendMessage(data.Packet, MoveKind.Absolute, exceptDes, owner);
    }

    internal static bool SendMessage(MessagePacket packet, MoveKind mode = MoveKind.Absolute, uint? exceptDes = null, SocketStuff owner = null)
    {
        SocketStuff sk = owner ?? Sk;
        if (sk == null || sk.ConnectionLifetime.IsCancellationRequested)
        {
            Interlocked.Increment(ref Package.PackageSent.Nil);
            return false;
        }

        ControlSession session = ActiveControl;
        long generation = session.Generation;
        bool input = packet.Type is PackageType.Mouse or PackageType.Keyboard;
        bool broadcast = packet.Des == ID.ALL;
        if (input && packet.Des != session.Target)
        {
            return false;
        }

        var settings = broadcast ? Setting.Values.Input : null;
        ReadOnlySpan<TcpSk> routes = sk.Routes;
        var gesture = broadcast && input ? session.BroadcastGesture(packet, routes, settings) : null;
        if (gesture != null)
        {
            routes = gesture;
        }

        packet.Id = Interlocked.Increment(ref Package.PackageID);
        if (packet.Src == ID.NONE)
        {
            packet.Src = MachineID;
        }

        bool sent = false;
        foreach (TcpSk route in routes)
        {
            if (!route.Available || (broadcast
                ? route.MachineId == exceptDes || (gesture == null && !settings.Machines.Contains(route.MachineName.Trim()))
                : route.MachineId != (uint)packet.Des))
            {
                continue;
            }

            if (!broadcast && (input || (packet.Des == session.Target &&
                packet.Type is PackageType.HideMouse or PackageType.ExplorerDragDrop)) && !session.Allows(route))
            {
                continue;
            }

            if (route.Sender.Enqueue(packet, generation, mode))
            {
                if (input)
                {
                    route.Peer.MarkInput();
                }

                sent = true;
            }
        }

        if (!sent && !broadcast && input)
        {
            RequestControlRecovery(sk, session, session.Destination);
        }

        return sent;
    }

    internal static void RequestControlRecovery(SocketStuff owner, ControlSession session, TcpSk failed)
    {
        if (!ReferenceEquals(Sk, owner) || !ReferenceEquals(ActiveControl, session) || !session.TryRecover(failed))
        {
            return;
        }

        // Called during route publication as well as from the input callback.
        // Never run a recovery inline under the table lock.
        ThreadPool.UnsafeQueueUserWorkItem(static state =>
            DoSomethingInTheInputCallbackThread(() =>
            {
                if (ReferenceEquals(Sk, state.owner) && !state.owner.ConnectionLifetime.IsCancellationRequested &&
                    ReferenceEquals(ActiveControl, state.session))
                {
                    Event.ReturnToLocal();
                }
            }, blocking: false), (owner, session), preferLocal: false);
    }

    internal static Task FlushMessageWritersAsync()
    {
        var pending = new List<Task<bool>>();
        if (Sk is { } sk)
        {
            foreach (TcpSk route in sk.Routes)
            {
                if (route.Available)
                {
                    pending.Add(route.Sender.FenceAsync());
                }
            }
        }

        return Task.WhenAll(pending);
    }

    internal static void CloseAnUnusedSocket()
    {
        SocketStuff sk = Sk;
        if (sk == null)
        {
            return;
        }

        TcpSk unused;
        lock (sk.TcpSocketsLock)
        {
            unused = sk.TcpSockets?.FirstOrDefault(t =>
                (t.Status != SocketStatus.Connected && t.BirthTime < GetTick() - SocketStuff.CONNECT_TIMEOUT) ||
                (t.IsRetired && t.Status != SocketStatus.InvalidKey) || t.BackingSocket == null);
            if (unused != null)
            {
                sk.TcpSockets.Remove(unused);
                sk.PublishRoutes();
            }
        }

        unused?.Retire();
    }

    internal static bool AtLeastOneSocketConnected()
    {
        if (Sk is { } sk)
        {
            foreach (TcpSk route in sk.Routes)
            {
                if (route.Available)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Socket AtLeastOneServerSocketConnected()
    {
        SocketStuff sk = Common.Sk;

        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                if (sk.TcpSockets != null)
                {
                    foreach (TcpSk t in sk.TcpSockets)
                    {
                        if (!t.IsClient && t.Status == SocketStatus.Connected)
                        {
                            Logger.LogDebug("AtLeastOneServerSocketConnected returning true: " + Logger.MaskName(t.MachineName));
                            return t.BackingSocket;
                        }
                    }
                }
            }
        }

        Logger.LogDebug("AtLeastOneServerSocketConnected returning false.");
        return null;
    }

    internal static TcpSk GetConnectedClientSocket()
    {
        SocketStuff sk = Common.Sk;

        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                return sk.TcpSockets?.FirstOrDefault(item => item.IsClient && item.Status == SocketStatus.Connected);
            }
        }
        else
        {
            return null;
        }
    }

    internal static TcpSk GetAnyConnectedSocket()
    {
        SocketStuff sk = Common.Sk;

        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                return sk.TcpSockets?.FirstOrDefault(item => item.Status == SocketStatus.Connected);
            }
        }

        return null;
    }

    internal static TcpSk GetConnectedSocketByName(string machineName)
    {
        if (string.IsNullOrWhiteSpace(machineName))
        {
            return null;
        }

        string target = machineName.Trim();
        SocketStuff sk = Common.Sk;

        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                return sk.TcpSockets?.FirstOrDefault(item =>
                    item.Status == SocketStatus.Connected &&
                    !string.IsNullOrWhiteSpace(item.MachineName) &&
                    item.MachineName.Trim().Equals(target, StringComparison.OrdinalIgnoreCase));
            }
        }

        return null;
    }

    internal static HashSet<string> GetConnectedPeerNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        SocketStuff sk = Common.Sk;

        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                if (sk.TcpSockets != null)
                {
                    foreach (var item in sk.TcpSockets)
                    {
                        if (item.Status == SocketStatus.Connected && !string.IsNullOrWhiteSpace(item.MachineName))
                        {
                            _ = names.Add(item.MachineName.Trim());
                        }
                    }
                }
            }
        }

        return names;
    }

    internal static bool AtLeastOneSocketEstablished()
    {
        if (Sk is { } sk)
        {
            foreach (TcpSk route in sk.Routes)
            {
                if (IsConnectedTo((ID)route.MachineId, sk))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool IsConnectedByAClientSocketTo(string machineName, SocketStuff owner = null)
    {
        SocketStuff sk = owner ?? Sk;

        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                foreach (TcpSk t in sk.TcpSockets)
                {
                    if (t != null && t.IsClient && t.Status == SocketStatus.Connected
                        && t.BackingSocket != null && t.MachineName.Equals(machineName, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    internal static IPAddress GetConnectedClientSocketIPAddressFor(string machineName, SocketStuff sk)
    {
        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                return sk.TcpSockets.FirstOrDefault(t => t != null && t.IsClient && t.Status == SocketStatus.Connected
                        && t.Address != null && t.MachineName.Equals(machineName, StringComparison.OrdinalIgnoreCase))
                        ?.Address;
            }
        }

        return null;
    }

    internal static bool IsConnectingOrResolvingClientSocketTo(string machineName)
    {
        if (string.IsNullOrWhiteSpace(machineName))
        {
            return false;
        }

        SocketStuff sk = Common.Sk;
        if (sk != null)
        {
            lock (sk.TcpSocketsLock)
            {
                if (sk.TcpSockets != null)
                {
                    foreach (TcpSk t in sk.TcpSockets)
                    {
                        if (t != null && t.IsClient && !t.IsRetired &&
                            t.Status is SocketStatus.Resolving or SocketStatus.Connecting or SocketStatus.Handshaking &&
                            !string.IsNullOrWhiteSpace(t.MachineName) &&
                            t.MachineName.Trim().Equals(machineName.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    internal static bool HasDisconnectedConfiguredPeers()
    {
        var matrix = MachineStuff.MachineMatrix;
        if (matrix == null)
        {
            return false;
        }

        string localName = (Common.MachineName ?? Environment.MachineName).Trim();
        foreach (string entry in matrix)
        {
            string peer = (entry ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(peer) &&
                !peer.Equals(localName, StringComparison.OrdinalIgnoreCase) &&
                !IsConnectedByAClientSocketTo(peer))
            {
                return true;
            }
        }

        return false;
    }

    internal static void UpdateSetupMachineMatrix(string desMachine)
    {
        if (string.IsNullOrWhiteSpace(desMachine))
        {
            return;
        }

        string trimmedLocal = Common.MachineName.Trim();
        string trimmedPeer = desMachine.Trim();

        var existing = MachineStuff.MachineMatrix?
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim())
            .ToList() ?? new System.Collections.Generic.List<string>();

        bool changed = false;
        if (!existing.Any(m => m.Equals(trimmedLocal, StringComparison.OrdinalIgnoreCase)))
        {
            existing.Insert(0, trimmedLocal);
            changed = true;
        }

        if (!existing.Any(m => m.Equals(trimmedPeer, StringComparison.OrdinalIgnoreCase)))
        {
            existing.Add(trimmedPeer);
            changed = true;
        }

        if (changed)
        {
            string[] matrix = new string[MachineStuff.MAX_MACHINE];
            Array.Fill(matrix, string.Empty);
            for (int i = 0; i < existing.Count && i < MachineStuff.MAX_MACHINE; i++)
            {
                matrix[i] = existing[i];
            }

            MachineStuff.MachineMatrix = matrix;
            Logger.LogDebug("UpdateSetupMachineMatrix: " + string.Join(",", MachineStuff.MachineMatrix.Select(Logger.MaskName)));
        }

        if (MachineStuff.Settings != null && !MachineStuff.Settings.IsDisposed)
        {
            Common.DoSomethingInUIThread(
                () =>
                {
                    if (MachineStuff.Settings == null || MachineStuff.Settings.IsDisposed)
                    {
                        return;
                    }

                    var currentPage = MachineStuff.Settings.GetCurrentPage();
                    if (currentPage is SetupPage2b page2b)
                    {
                        page2b.NotifyPeerConnected(trimmedPeer);
                    }
                    else if (currentPage is SetupPage1)
                    {
                        Setting.Values.FirstRun = false;
                        MachineStuff.Settings.SetControlPage(new SetupPage4(isServer: true, peerName: trimmedPeer));
                    }
                },
                false);
        }
    }

    internal static void ReopenSockets(bool byUser)
    {
        DoSomethingInUIThread(
            () =>
        {
            try
            {
                SocketStuff tmpSk = Sk;

                if (tmpSk != null)
                {
                    Sk = null; // TODO: This looks redundant.
                    tmpSk.Close(byUser);
                }

                // Wait quietly for pairing setup instead of logging each automatic reopen.
                Sk = !string.IsNullOrWhiteSpace(Encryption.MyKey)
                    ? new SocketStuff(tcpPort, byUser)
                    : null;
            }
            catch (Exception e)
            {
                Sk = null;
                Logger.Log(e);
            }

            if (Sk != null)
            {
                if (byUser)
                {
                    SocketStuff.ClearBadIPs();
                }

                MachineStuff.UpdateClientSockets("ReopenSockets");
            }
        },
            true);

        if (Sk == null)
        {
            return;
        }

        Common.DoSomethingInTheInputCallbackThread(() =>
        {
            if (Common.Hook != null)
            {
                Common.Hook.Stop();
                Common.Hook = null;
            }

            if (byUser)
            {
                Common.InputCallbackForm.Close();
                Common.InputCallbackForm = null;
                Program.StartInputCallbackThread();
            }
            else
            {
                Common.InputCallbackForm.InstallKeyboardAndMouseHook();
            }
        });
    }

    internal static string GetMyStorageDir()
    {
        string st = string.Empty;

        try
        {
            if (RunOnLogonDesktop || RunOnScrSaverDesktop)
            {
                st = FileTransferPathHelper.ResolveClipboardCacheDirectory(
                    string.Empty,
                    isSystemDesktop: true,
                    Common.BinaryName);
                _ = Directory.CreateDirectory(st);

                // Delete old files.
                foreach (FileInfo fi in new DirectoryInfo(st).GetFiles())
                {
                    if (fi.CreationTime.AddDays(1) < DateTime.Now)
                    {
                        try
                        {
                            fi.Delete();
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            Logger.LogDebug($"Skipping cleanup for locked cache file: {fi.Name} ({ex.Message})");
                        }
                    }
                }
            }
            else
            {
                string customPath = Setting.Values.FileTransferCachePath;
                _ = Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                {
                    string target = FileTransferPathHelper.ResolveClipboardCacheDirectory(
                        customPath,
                        isSystemDesktop: false,
                        Common.BinaryName);
                    try
                    {
                        _ = Directory.CreateDirectory(target);
                        st = target;
                    }
                    catch (Exception ex) when (!string.IsNullOrEmpty(customPath))
                    {
                        Logger.Log($"Failed to use custom clipboard cache path '{target}', falling back to default: {ex.Message}");
                        st = FileTransferPathHelper.ResolveClipboardCacheDirectory(
                            string.Empty,
                            isSystemDesktop: false,
                            Common.BinaryName);
                        _ = Directory.CreateDirectory(st);
                    }

                    // Delete old files inside the same impersonated context.
                    foreach (FileInfo fi in new DirectoryInfo(st).GetFiles())
                    {
                        if (fi.CreationTime.AddDays(1) < DateTime.Now)
                        {
                            try
                            {
                                fi.Delete();
                            }
                            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                            {
                                Logger.LogDebug($"Skipping cleanup for locked cache file: {fi.Name} ({ex.Message})");
                            }
                        }
                    }
                });
            }

            if (string.IsNullOrWhiteSpace(st))
            {
                st = Path.GetTempPath();
            }

            Logger.LogDebug("GetMyStorageDir: " + st);
            return st;
        }
        catch (Exception e)
        {
            Logger.Log(e);

            if (string.IsNullOrWhiteSpace(st))
            {
                st = Path.GetTempPath();
            }

            return st;
        }
    }

    internal static void GetMachineName()
    {
        string machine_Name = string.Empty;

        try
        {
            machine_Name = Dns.GetHostName();
            Logger.LogDebug("GetHostName = " + Logger.MaskName(machine_Name));
        }
        catch (Exception e)
        {
            Logger.Log(e);

            if (string.IsNullOrEmpty(machine_Name))
            {
                machine_Name = "RANDOM" + Encryption.Ran.Next().ToString(CultureInfo.CurrentCulture);
            }
        }

        if (machine_Name.Length > 32)
        {
            machine_Name = machine_Name[..32];
        }

        Common.MachineName = machine_Name.Trim();

        Logger.LogDebug($"========== {nameof(GetMachineName)} ended!");
    }

    private static string GetNetworkName(NetworkInterface networkInterface)
    {
        return $"{networkInterface.Name} | {networkInterface.Description.Replace(":", "-")}";
    }

    internal static string GetRemoteStringIP(Socket s, bool throwException = false)
    {
        if (s == null)
        {
            return string.Empty;
        }

        string ip;

        try
        {
            ip = (s?.RemoteEndPoint as IPEndPoint)?.Address?.ToString();

            if (string.IsNullOrEmpty(ip))
            {
                return string.Empty;
            }
        }
        catch (ObjectDisposedException e)
        {
            Logger.Log($"{nameof(GetRemoteStringIP)}: The socket could have been disposed by other threads, error: {e.Message}");

            if (throwException)
            {
                throw;
            }

            return string.Empty;
        }
        catch (SocketException e)
        {
            Logger.Log($"{nameof(GetRemoteStringIP)}: {e.SocketErrorCode}");

            if (throwException)
            {
                throw;
            }

            return string.Empty;
        }

        return ip;
    }

    internal static void CloseAllFormsAndHooks()
    {
        if (Hook != null)
        {
            Hook.Stop();
            Hook = null;
            if (InputCallbackForm != null)
            {
                DoSomethingInTheInputCallbackThread(() =>
                {
                    InputCallbackForm.Close();
                    InputCallbackForm = null;
                });
            }
        }

        if (MainForm != null)
        {
            MainForm.Destroy();
            MainForm = null;
        }

        if (MatrixForm != null)
        {
            MatrixForm.Close();
            MatrixForm = null;
        }

        if (AboutForm != null)
        {
            AboutForm.Close();
            AboutForm = null;
        }
    }

    internal static void MoveMouseToCenter()
    {
        Logger.LogDebug("+++++ MoveMouseToCenter");
        InputSimulation.MoveMouse(
            MachineStuff.PrimaryScreenBounds.Left + ((MachineStuff.PrimaryScreenBounds.Right - MachineStuff.PrimaryScreenBounds.Left) / 2),
            MachineStuff.PrimaryScreenBounds.Top + ((MachineStuff.PrimaryScreenBounds.Bottom - MachineStuff.PrimaryScreenBounds.Top) / 2));
    }

    internal static Point GetHiddenCursorPosition()
    {
        MyRectangle bounds = MachineStuff.PrimaryScreenBounds;
        int width = bounds.Right - bounds.Left;
        int height = bounds.Bottom - bounds.Top;

        if (width <= 0 || height <= 0)
        {
            Rectangle primary = Screen.PrimaryScreen.Bounds;
            return new Point(primary.Left + (primary.Width / 2), primary.Top + (primary.Height / 2));
        }

        return new Point(bounds.Left + (width / 2), bounds.Top + (height / 2));
    }

    internal static void HideMouseCursor(bool byHideMouseMessage)
    {
        Point currentPos = default;
        if (!NativeMethods.GetCursorPos(ref currentPos))
        {
            currentPos = GetHiddenCursorPosition();
        }

        Common.LastPos = currentPos;

        if (((MachineStuff.desMachineID != MachineID && MachineStuff.desMachineID != ID.ALL) || byHideMouseMessage) && Setting.Values.HideMouse)
        {
            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && Helper.LastDotPosition != Common.LastPos)
            {
                Helper.LastDotPosition = Common.LastPos;
                _ = Helper.SendMessageToHelper(0x407, new IntPtr(Common.LastPos.X), new IntPtr(Common.LastPos.Y), false);
            }

            _ = NativeMethods.SetCursorPos(Common.LastPos.X, Common.LastPos.Y);
            _ = NativeMethods.GetCursorPos(ref Common.lastPos);
            Logger.LogDebug($"+++++ HideMouseCursor, byHideMouseMessage = {byHideMouseMessage}, pos = {Common.LastPos}");
        }

        CustomCursor.ShowFakeMouseCursor(int.MinValue, int.MinValue);
    }

    internal static void ParkMouseCursorForHookFallback()
    {
        Point parkPos = GetHiddenCursorPosition();
        Common.LastPos = parkPos;

        if (MachineStuff.desMachineID != MachineID && MachineStuff.desMachineID != ID.ALL)
        {
            if (Setting.Values.HideMouse && !Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
            {
                Helper.LastDotPosition = parkPos;
                _ = Helper.SendMessageToHelper(0x407, new IntPtr(parkPos.X), new IntPtr(parkPos.Y), false);
            }

            _ = NativeMethods.SetCursorPos(parkPos.X, parkPos.Y);
            _ = NativeMethods.GetCursorPos(ref Common.lastPos);
            Logger.LogDebug($"+++++ ParkMouseCursorForHookFallback, pos = {Common.LastPos}");
        }
    }

    internal static string GetText(IntPtr hWnd)
    {
        int length = NativeMethods.GetWindowTextLength(hWnd);
        StringBuilder sb = new(length + 1);
        int rv = NativeMethods.GetWindowText(hWnd, sb, sb.Capacity);
        Logger.LogDebug("GetWindowText returned " + rv.ToString(CultureInfo.CurrentCulture));
        return sb.ToString();
    }

    private static string GetWindowClassName(IntPtr hWnd)
    {
        StringBuilder buffer = new(128);
        _ = NativeMethods.GetClassName(hWnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    internal static void MMSleep(double secs)
    {
        for (int i = 0; i < secs * 10; i++)
        {
            Application.DoEvents();
            Thread.Sleep(100);
        }
    }

    internal static void UpdateMultipleModeIconAndMenu()
    {
        MainForm?.UpdateMultipleModeIconAndMenu();
    }

    private static bool IsAppIgnoredByEasyMouseFullscreenCheck(IntPtr foregroundWindowHandle, InputSettings input)
    {
        if (NativeMethods.GetWindowThreadProcessId(foregroundWindowHandle, out var processId) == 0)
        {
            Logger.LogDebug($"GetWindowThreadProcessId failed with error : {Marshal.GetLastWin32Error()}");
            return false;
        }

        var processHandle = NativeMethods.OpenProcess(0x1000, false, processId);
        if (processHandle == IntPtr.Zero)
        {
            return false;
        }

        uint maxPath = 260;
        var nameBuffer = new char[maxPath];
        if (!NativeMethods.QueryFullProcessImageName(
                processHandle, NativeMethods.QUERY_FULL_PROCESS_NAME_FLAGS.DEFAULT, nameBuffer, ref maxPath))
        {
            Logger.LogDebug($"QueryFullProcessImageName failed with error : {Marshal.GetLastWin32Error()}");
            NativeMethods.CloseHandle(processHandle);
            return false;
        }

        NativeMethods.CloseHandle(processHandle);

        var name = new string(nameBuffer, 0, (int)maxPath);

        var excludedApps = input.ExcludedApps;
        return excludedApps.Contains(Path.GetFileNameWithoutExtension(name)) || excludedApps.Contains(Path.GetFileName(name));
    }

    private static bool IsEasyMouseBlockedByFullscreenWindow(InputSettings input)
    {
        var shellHandle = NativeMethods.GetShellWindow();
        var desktopHandle = NativeMethods.GetDesktopWindow();
        var foregroundHandle = NativeMethods.GetForegroundWindow();

        // If the foreground window is either the desktop or the Windows shell, we are not in fullscreen mode.
        if (foregroundHandle.Equals(shellHandle) || foregroundHandle.Equals(desktopHandle))
        {
            return false;
        }

        if (NativeMethods.SHQueryUserNotificationState(out var userNotificationState) != 0)
        {
            Logger.LogDebug($"SHQueryUserNotificationState failed with error : {Marshal.GetLastWin32Error()}");
            return false;
        }

        switch (userNotificationState)
        {
            // An application running in full screen mode, check if the foreground window is
            // listed as ignored in the settings.
            case NativeMethods.USER_NOTIFICATION_STATE.BUSY:
            case NativeMethods.USER_NOTIFICATION_STATE.RUNNING_D3D_FULL_SCREEN:
            case NativeMethods.USER_NOTIFICATION_STATE.PRESENTATION_MODE:
                return !IsAppIgnoredByEasyMouseFullscreenCheck(foregroundHandle, input);

            // No full screen app running.
            case NativeMethods.USER_NOTIFICATION_STATE.NOT_PRESENT:
            case NativeMethods.USER_NOTIFICATION_STATE.ACCEPTS_NOTIFICATIONS:
            case NativeMethods.USER_NOTIFICATION_STATE.QUIET_TIME:
            // Cannot determine
            case NativeMethods.USER_NOTIFICATION_STATE.APP:
            default:
                return false;
        }
    }

    /// <summary>
    /// Check if a machine switch triggered by EasyMouse would be allowed to proceed due to other settings.
    /// </summary>
    /// <returns>A boolean that tells us if the switch isn't blocked by any other settings</returns>
    internal static bool IsEasyMouseSwitchAllowed(InputSettings input)
    {
        // Never prevent a switch if we are not moving out of the host machine.
        if (!input.DisableEasyMouseWhenForegroundWindowIsFullscreen || DesMachineID != MachineID)
        {
            return true;
        }

        // Check if the switch is blocked by a full-screen window running in the foreground
        return !IsEasyMouseBlockedByFullscreenWindow(input);
    }
}
