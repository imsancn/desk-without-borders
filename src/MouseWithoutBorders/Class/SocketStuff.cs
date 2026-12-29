// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;

// <summary>
//     Socket code.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using MouseWithoutBorders.Exceptions;

using Clipboard = MouseWithoutBorders.Core.Clipboard;
using Thread = MouseWithoutBorders.Core.Thread;

[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#SendData(System.Byte[])", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#Close()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#CreateSocket(System.Boolean)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#SendData(System.Byte[],MouseWithoutBorders.IP)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#SendData(System.Object)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#SendFile(System.Net.Sockets.Socket,System.String)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#MainTCPRoutine(System.Net.Sockets.Socket,System.String)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#TCPServerThread(System.Object)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#SendClipboardData(System.Object)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#StartNewTcpClient(MouseWithoutBorders.MachineInf)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#StartNewTcpServer(System.Net.Sockets.Socket,System.String)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#UpdateTCPClients()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#UpdateTcpSockets(System.Net.Sockets.Socket,MouseWithoutBorders.SocketStatus)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA2201:DoNotRaiseReservedExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#.ctor(System.Int32,System.Boolean)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.SocketStuff.#SendData(System.Byte[],MouseWithoutBorders.IP,System.Int32)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1001:TypesThatOwnDisposableFieldsShouldBeDisposable", Scope = "type", Target = "MouseWithoutBorders.SocketStuff", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders.Class
{
    internal enum SocketStatus : int
    {
        NA = 0,
        Resolving = 1,
        Connecting = 2,
        Handshaking = 3,
        Error = 4,
        ForceClosed = 5,
        InvalidKey = 6,
        Timeout = 7,
        SendError = 8,
        Connected = 9,
    }

    internal class TcpSk : IDisposable
    {
        private readonly Socket connectionSocket;
        private readonly ReadOnlyMemory<byte> initialPeerBytes;
        private int retired;
        private int disposed;
        private int opening;
        private volatile SocketStatus status;
        private AuthenticatedStream messageStream;

        public TcpSk(bool isClient, Socket s, SocketStatus status, string machineName, IPAddress address = null, ReadOnlyMemory<byte> initialPeerBytes = default)
        {
            IsClient = isClient;
            connectionSocket = s;
            Status = status;
            MachineName = machineName;
            Address = address;
            this.initialPeerBytes = initialPeerBytes;
            BirthTime = Common.GetTick();
        }

        public bool IsClient { get; }

        public Socket BackingSocket => connectionSocket;

        internal bool IsRetired => Volatile.Read(ref retired) != 0;

        public SocketStatus Status
        {
            get => Volatile.Read(ref retired) != 0 && status == SocketStatus.Connected ? SocketStatus.ForceClosed : status;
            set => status = value;
        }

        public string MachineName { get; set; }

        public long BirthTime { get; set; }

        public uint MachineId { get; set; }

        internal PeerSession Peer { get; set; }

        internal OutboundInputDispatcher Sender { get; set; }

        internal SocketQos Qos { get; set; }

        internal bool Available => Status == SocketStatus.Connected && !IsRetired && Sender is { IsStopped: false };

        internal ClipboardAssembler ClipboardFragments { get; } = new();

        internal MatrixAssembler Matrix { get; } = new();

        internal MessageFrameReader Frames { get; } = new();

        public IPAddress Address { get; set; }

        internal AuthenticatedStream MessageStream
        {
            get
            {
                ObjectDisposedException.ThrowIf(Volatile.Read(ref retired) != 0, this);
                return Volatile.Read(ref messageStream) ?? throw new IOException("Message connection setup has not completed.");
            }
        }

        internal void OpenMessageConnection()
        {
            if (Interlocked.CompareExchange(ref opening, 1, 0) != 0)
            {
                throw new InvalidOperationException("Each message socket can be authenticated only once.");
            }

            AuthenticatedStream candidate = null;
            try
            {
                ObjectDisposedException.ThrowIf(IsRetired, this);
                candidate = AuthenticatedStream.Open(connectionSocket, IsClient, isClipboard: false, initialPeerBytes);
                ObjectDisposedException.ThrowIf(IsRetired, this);
                Volatile.Write(ref messageStream, candidate);
                candidate = null;
                ObjectDisposedException.ThrowIf(IsRetired, this);
            }
            catch
            {
                Retire();
                candidate?.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
            {
                return;
            }

            try
            {
                if (!IsRetired)
                {
                    Qos?.Detach();
                }
            }
            finally
            {
                Retire();
                Qos?.Dispose();
            }

            // Only the owning routine releases streams, outside the global socket
            // lock. Retire has already aborted IO without waiting for initialization.
            Sender?.Stop();
            try
            {
                Receiver.Disconnected(this);
            }
            finally
            {
                ClipboardFragments.Reset();
                Interlocked.Exchange(ref messageStream, null)?.Dispose();
            }
        }

        internal void Retire()
        {
            if (Interlocked.Exchange(ref retired, 1) == 0)
            {
                Status = SocketStatus.ForceClosed;
                Sender?.Stop();

                // Abort pending IO without waiting on per-record stream locks.
                connectionSocket?.Dispose();
            }
        }
    }

    internal sealed class SocketStuff : IDisposable
    {
        private readonly int bASE_PORT;
        private CancellationTokenSource connectionLifetime = new();
        private TcpServer skClipboardServer;
        private TcpServer skMessageServer;
        internal readonly object TcpSocketsLock = new();
        private TcpSk[] routes = [];

        // Published under TcpSocketsLock, read without it. Handshaking and
        // disconnected sockets are never eligible. A new client socket must not
        // take over from a working server socket midway through a gesture.
        internal ReadOnlySpan<TcpSk> Routes => Volatile.Read(ref routes);

        internal TcpSk FindRoute(ID target)
        {
            foreach (var route in Routes)
            {
                if (route.MachineId == (uint)target && route.Available)
                {
                    return route;
                }
            }

            return null;
        }

        internal static TcpSk[] SelectRoutes(TcpSk[] previous, IEnumerable<TcpSk> candidates)
        {
            return candidates.Where(t => t.Available)
                .GroupBy(t => t.MachineId)
                .Select(group => group.FirstOrDefault(t => previous.Contains(t)) ??
                    group.FirstOrDefault(t => t.IsClient) ?? group.First())
                .ToArray();
        }

        internal void PublishRoutes()
        {
            TcpSk[] old = routes;
            TcpSk[] next = ConnectionLifetime.IsCancellationRequested ? [] : SelectRoutes(old, TcpSockets);
            foreach (TcpSk lost in old)
            {
                if (!next.Contains(lost) && !ConnectionLifetime.IsCancellationRequested)
                {
                    Common.RequestControlRecovery(this, Common.ActiveControl, lost);
                }
            }

            Volatile.Write(ref routes, next);
        }

        internal void DisconnectMachine(string name)
        {
            TcpSk[] disabled;
            lock (TcpSocketsLock)
            {
                disabled = TcpSockets.Where(t =>
                    string.Equals(t.MachineName, name, StringComparison.OrdinalIgnoreCase)).ToArray();
                foreach (var socket in disabled)
                {
                    socket.Status = SocketStatus.NA;
                    TcpSockets.Remove(socket);
                }

                PublishRoutes();
            }

            foreach (var socket in disabled)
            {
                socket.Retire();
            }
        }

        internal static bool InvalidKeyFound;
        internal static bool InvalidKeyFoundOnClientSocket;
        internal static int ServerAuthFailureCount;
        internal static bool LastClientProtocolMismatch;
        internal static string LastClientDnsErrorMachine;
        private static readonly ConcurrentDictionary<string, IPAddress> KnownPeerAddresses = new(StringComparer.OrdinalIgnoreCase);

        internal static void ResetClientDiagnostics()
        {
            InvalidKeyFound = false;
            InvalidKeyFoundOnClientSocket = false;
            LastClientProtocolMismatch = false;
            LastClientDnsErrorMachine = null;
        }

        internal static List<IPAddress> GetLocalIPv4Addresses()
        {
            var result = new List<IPAddress>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }

                    if (ni.NetworkInterfaceType is not (NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211))
                    {
                        continue;
                    }

                    foreach (var uni in ni.GetIPProperties().UnicastAddresses)
                    {
                        var addr = uni.Address;
                        if (addr.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(addr) &&
                            !addr.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                        {
                            result.Add(addr);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }

            return result;
        }

        internal static IPAddress NormalizePeerAddress(IPAddress address)
        {
            return NormalizeAddress(address);
        }

        internal static bool IsLocalAddress(IPAddress address)
        {
            var normalized = NormalizeAddress(address);
            if (normalized == null)
            {
                return false;
            }

            if (IPAddress.IsLoopback(normalized))
            {
                return true;
            }

            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    foreach (var uni in ni.GetIPProperties().UnicastAddresses)
                    {
                        var local = NormalizeAddress(uni.Address);
                        if (local != null && local.Equals(normalized))
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }

            return false;
        }

        internal static void RecordPeerAddress(string machineName, IPAddress address)
        {
            RecordKnownPeerAddress(machineName, address);
        }

        internal static bool TryGetKnownPeerAddress(string machineName, out IPAddress address)
        {
            if (!string.IsNullOrWhiteSpace(machineName) &&
                KnownPeerAddresses.TryGetValue(machineName.Trim(), out IPAddress found) &&
                found != null)
            {
                address = NormalizeAddress(found);
                return address != null;
            }

            address = null;
            return false;
        }

        private static IPAddress NormalizeAddress(IPAddress address)
        {
            if (address == null)
            {
                return null;
            }

            return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        }

        private static void RecordKnownPeerAddress(string machineName, IPAddress address)
        {
            var normalized = NormalizeAddress(address);
            if (!string.IsNullOrWhiteSpace(machineName) && normalized != null)
            {
                KnownPeerAddresses[machineName.Trim()] = normalized;
            }
        }

        internal static void UpsertName2IpMapping(string machineName, IPAddress ipAddress, bool saveImmediately = true)
        {
            var normalizedIp = NormalizeAddress(ipAddress);
            if (normalizedIp == null || string.IsNullOrWhiteSpace(machineName) || Setting.Values.Name2IpIsGpoConfigured)
            {
                return;
            }

            string trimmedName = machineName.Trim();
            string existing = Setting.Values.Name2IP ?? string.Empty;
            var lines = existing
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => !string.IsNullOrEmpty(l))
                .ToList();

            string targetEntry = $"{trimmedName} {normalizedIp}";
            bool found = false;
            bool updatedList = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var parts = lines[i].Split(BlankSeparator, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && parts[0].Equals(trimmedName, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    if (!parts[1].Equals(normalizedIp.ToString(), StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = targetEntry;
                        updatedList = true;
                    }

                    break;
                }
            }

            if (!found)
            {
                lines.Add(targetEntry);
                updatedList = true;
            }

            if (updatedList)
            {
                Setting.Values.Name2IP = string.Join(Separator[0], lines);
                Setting.Values.Changed = true;
                if (saveImmediately)
                {
                    Setting.Values.SaveSettings(synchronous: false);
                }
            }
        }

        private static bool IsUsableLanIPv4(IPAddress address)
        {
            var normalized = NormalizeAddress(address);
            return normalized != null &&
                normalized.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(normalized) &&
                !normalized.ToString().StartsWith("169.254.", StringComparison.Ordinal);
        }

        private static void PromoteDirectIpPeer(string ipEntry, string remoteMachine, IPAddress connectedIp, ID remoteId)
        {
            var normalizedIp = NormalizeAddress(connectedIp);
            if (normalizedIp == null || string.IsNullOrWhiteSpace(remoteMachine))
            {
                return;
            }

            string trimmedRemote = remoteMachine.Trim();
            string trimmedEntry = ipEntry.Trim();

            MachineStuff.MachinePool.ReplaceMachineName(trimmedEntry, trimmedRemote, remoteId);

            var currentMatrix = MachineStuff.MachineMatrix;
            if (currentMatrix != null)
            {
                var updated = (string[])currentMatrix.Clone();
                bool changed = false;
                for (int i = 0; i < updated.Length; i++)
                {
                    if (!string.IsNullOrWhiteSpace(updated[i]) &&
                        updated[i].Trim().Equals(trimmedEntry, StringComparison.OrdinalIgnoreCase))
                    {
                        updated[i] = trimmedRemote;
                        changed = true;
                    }
                }

                if (changed)
                {
                    MachineStuff.MachineMatrix = updated;
                }
            }

            UpsertName2IpMapping(trimmedRemote, normalizedIp, saveImmediately: true);

            MachineStuff.UpdateMachinePoolStringSetting();
        }

        internal const int CONNECT_TIMEOUT = 60000;

        internal CancellationToken ConnectionLifetime { get; }

        internal List<TcpSk> TcpSockets
        {
            get; private set;

            // set { tcpSockets = value; }
        }

        internal int TcpPort
        {
            get;

            // set { tcpPort = value; }
        }

        private static bool firstRun;
        private readonly long connectTimeout;
        private static int restartCount;
        private int protocolWarningShown;

        internal SocketStuff(int port, bool byUser)
        {
            ConnectionLifetime = connectionLifetime.Token;
            Logger.LogDebug("SocketStuff started.");

            bASE_PORT = port;
            Encryption.Ran = new Random();

            Logger.LogDebug("Validating session...");

            if (!WinAPI.IsCurrentSessionAllowed())
            {
                if (Common.DesMachineID != Common.MachineID)
                {
                    MachineStuff.SwitchToMultipleMode(false, true);
                }

                if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    Common.MainForm.SetTrayIconText(Loc.T("当前不是物理控制台会话。", "Not physical console session."));
                    if (byUser)
                    {
                        Common.ShowToolTip(Loc.T("当前不是物理控制台会话。", "Not a physical console session."), 5000);
                    }
                }

                Common.MMSleep(1);
                Logger.Log("Not physical console session.");

                throw new NotPhysicalConsoleException("Not physical console session.");
            }

            Logger.LogDebug("Creating socket list and mutex...");

            try
            {
                lock (TcpSocketsLock)
                {
                    TcpSockets = new List<TcpSk>();
                }

                bool dummy1 = Setting.Values.MatrixOneRow; // Reading from reg to variable
                dummy1 = Setting.Values.MatrixCircle;

                if (Setting.Values.IsMyKeyRandom)
                {
                    Setting.Values.MyKey = Encryption.MyKey;
                }

                Encryption.MagicNumber = Encryption.Get24BitHash(Encryption.MyKey);
                Package.PackageID = Setting.Values.PackageID;

                TcpPort = bASE_PORT;

                if (Common.SocketMutex == null)
                {
                    firstRun = true;
                    Common.SocketMutex = new Mutex(false, $"Global\\{Application.ProductName}-{FrmAbout.AssemblyVersion}-FF7CDABE-1015-0904-1103-24670FA5D16E");
                }

                Common.AcquireSocketMutex();
            }
            catch (AbandonedMutexException e)
            {
                Logger.TelemetryLogTrace($"{nameof(SocketStuff)}: {e.Message}", SeverityLevel.Warning);
            }

            WinAPI.GetScreenConfig();

            if (firstRun && Common.RunOnScrSaverDesktop)
            {
                firstRun = false;
            }

            // JUST_GOT_BACK_FROM_SCREEN_SAVER: For bug: monitor does not turn off after logon screen saver exits
            else if (!Common.RunOnScrSaverDesktop)
            {
                if (Setting.Values.LastX == Common.JUST_GOT_BACK_FROM_SCREEN_SAVER)
                {
                    MachineStuff.SwitchToMultipleMode(false, false);
                }
                else
                {
                    // Common.Log("Getting IP: " + Setting.Values.DesMachineID.ToString(CultureInfo.CurrentCulture));
                    Common.LastX = Setting.Values.LastX;
                    Common.LastY = Setting.Values.LastY;

                    if (Common.RunOnLogonDesktop && Setting.Values.DesMachineID == (uint)ID.ALL)
                    {
                        MachineStuff.SwitchToMultipleMode(true, false);
                    }
                    else
                    {
                        MachineStuff.SwitchToMultipleMode(false, false);
                    }
                }
            }

            connectTimeout = Common.GetTick() + (CONNECT_TIMEOUT / 2);
            Exception openSocketErr;

            /*
             * The machine might be getting a new IP address from its DHCP server
             * for ex, when a laptop with a wireless connection just wakes up, might take long time:(
             * */

            Common.GetMachineName(); // IPs might have been changed
            InitAndCleanup.UpdateMachineTimeAndID();

            Logger.LogDebug("Creating sockets...");

            openSocketErr = CreateSocket();

            int sleepSecs = 0, errCode = 0;

            if (openSocketErr != null)
            {
                if (openSocketErr is SocketException)
                {
                    errCode = (openSocketErr as SocketException).ErrorCode;

                    switch (errCode)
                    {
                        case 0: // No error.
                            break;

                        case 10048: // WSAEADDRINUSE
                            sleepSecs = 10;

                            // It is reasonable to give a try on restarting MwB processes in other sessions.
                            if (restartCount++ < 5 && WinAPI.IsMyDesktopActive() && !Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                            {
                                Logger.TelemetryLogTrace("Restarting the service dues to WSAEADDRINUSE.", SeverityLevel.Warning);
                                Program.StartService();
                                InitAndCleanup.PleaseReopenSocket = InitAndCleanup.REOPEN_WHEN_WSAECONNRESET;
                            }

                            break;

                        case 10049: // WSAEADDRNOTAVAIL
                            sleepSecs = 1;
                            break;

                        default:
                            sleepSecs = 5;
                            break;
                    }
                }
                else
                {
                    sleepSecs = 10;
                }

                if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    if (byUser)
                    {
                        Common.ShowToolTip(errCode.ToString(CultureInfo.CurrentCulture) + ": " + openSocketErr.Message, 5000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus, logText: $"{errCode}: {openSocketErr.GetType().Name}");
                    }
                }

                Common.MMSleep(sleepSecs);
                Common.ReleaseSocketMutex();
                throw new ExpectedSocketException(openSocketErr.Message);
            }
            else
            {
                restartCount = 0;

                if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    IpcHelper.EnsureIpcServer();
                }

                Common.MainForm.UpdateNotifyIcon();
            }
        }

        public void Dispose() => Close(false);

        internal void Close(bool sentWait)
        {
            // Bulk sockets aren't in TcpSockets. Stop pending setup and transfers
            // before releasing the desktop or reconnecting with different settings.
            using var lifetime = Interlocked.Exchange(ref connectionLifetime, null);
            if (lifetime == null)
            {
                return;
            }

            var session = Common.ActiveControl;
            lifetime.Cancel();
            Volatile.Write(ref routes, []);
            try
            {
                if (!Common.RunOnScrSaverDesktop)
                {
                    Setting.Values.LastX = Common.LastX;
                    Setting.Values.LastY = Common.LastY;
                    Setting.Values.PackageID = Package.PackageID;

                    // Common.Log("Saving IP: " + Setting.Values.DesMachineID.ToString(CultureInfo.CurrentCulture));
                    Setting.Values.DesMachineID = (uint)Common.DesMachineID;
                }

                // Closing may be triggered after Common.Sk was cleared. Guard
                // the posted recovery by session identity, including on wakeup.
                if (session.Destination != null && (Common.Sk == null || ReferenceEquals(Common.Sk, this)))
                {
                    Common.DoSomethingInTheInputCallbackThread(() =>
                    {
                        if (ReferenceEquals(Common.ActiveControl, session))
                        {
                            Event.ReturnToLocal();
                        }
                    }, blocking: false);
                }

                _ = Common.ExecuteAndTrace(
                    "Closing sockets",
                    () =>
                    {
                        Logger.LogDebug($"Closing socket [{skMessageServer?.Name}].");
                        skMessageServer?.Close(); // The original ones, not the socket instances produced by the accept() method.
                        skMessageServer = null;

                        Logger.LogDebug($"Closing socket [{skClipboardServer?.Name}].");
                        skClipboardServer?.Close();
                        skClipboardServer = null;
                        try
                        {
                            TcpSk[] closing;
                            lock (TcpSocketsLock)
                            {
                                closing = TcpSockets?.ToArray() ?? [];
                                TcpSockets?.Clear();
                            }

                            foreach (TcpSk socket in closing)
                            {
                                socket.Retire();
                            }

                            Logger.LogDebug("Sockets closed: " + closing.Length.ToString(CultureInfo.InvariantCulture));
                        }
                        catch (Exception e)
                        {
                            Logger.Log(e);
                        }
                    },
                    TimeSpan.FromSeconds(3),
                    true);
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
            finally
            {
                Common.ReleaseSocketMutex();
            }
        }

        private Exception CreateSocket()
        {
            try
            {
                skMessageServer = new TcpServer(TcpPort + 1, new ParameterizedThreadStart(TCPServerThread));
                skClipboardServer = new TcpServer(TcpPort, new ParameterizedThreadStart(AcceptConnectionAndSendClipboardData));
            }
            catch (SocketException e)
            {
                Logger.Log(e);
                return e;
            }
            catch (Exception e)
            {
                Logger.Log(e);
                return e;
            }

            Logger.LogDebug("==================================================");
            return null;
        }

        private static int TcpSendData(TcpSk tcp, byte[] bytes)
        {
            try
            {
                WriteMessageFrame(tcp.MessageStream, bytes);
            }
            catch (ObjectDisposedException)
            {
                tcp.Retire();
                throw new ExpectedSocketException("The connection has been retired.");
            }
            catch (IOException e)
            {
                tcp.Retire();
                string log = $"{nameof(TcpSendData)}: Exception writing to the socket: {tcp.MachineName}: {e.InnerException?.GetType()}/{e.Message}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                Logger.Log(log);

                throw e.InnerException is SocketException se ? new ExpectedSocketException(se) : new ExpectedSocketException(log);
            }

            return bytes.Length;
        }

        internal static void WriteMessageFrame(AuthenticatedStream stream, byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(stream);
            PrepareMessageFrame(bytes);
            stream.Write(bytes);
        }

        internal static void PrepareMessageFrame(Span<byte> bytes)
        {
            if (bytes.Length != Package.PACKAGE_SIZE && bytes.Length != Package.PACKAGE_SIZE_EX)
            {
                throw new InvalidDataException("A complete message frame is required.");
            }

            bytes[3] = (byte)((Encryption.MagicNumber >> 24) & 0xFF);
            bytes[2] = (byte)((Encryption.MagicNumber >> 16) & 0xFF);
            bytes[1] = 0;
            for (int i = 2; i < Package.PACKAGE_SIZE; i++)
            {
                bytes[1] = (byte)(bytes[1] + bytes[i]);
            }
        }

        internal static void ProcessReceivedDataEx(byte[] buf)
        {
            int magic;
            byte checksum = 0;

            magic = (buf[3] << 24) + (buf[2] << 16);

            if (magic != (Encryption.MagicNumber & 0xFFFF0000))
            {
                Logger.Log("Magic number invalid!");
                buf[0] = (byte)PackageType.Invalid;
            }

            for (int i = 2; i < Package.PACKAGE_SIZE; i++)
            {
                checksum = (byte)(checksum + buf[i]);
            }

            if (buf[1] != checksum)
            {
                Logger.Log("Checksum invalid!");
                buf[0] = (byte)PackageType.Invalid;
            }

            buf[3] = buf[2] = buf[1] = 0;
        }

        internal static DATA TcpReceiveData(TcpSk tcp, out int bytesReceived)
        {
            try
            {
                DATA packet = tcp.Frames.Read(tcp.MessageStream);
                bytesReceived = Package.PACKAGE_SIZE;
                return packet;
            }
            catch (EndOfStreamException)
            {
                RetireAfterEof(tcp);
                throw;
            }
            catch (ObjectDisposedException)
            {
                tcp.Retire();
                throw new ExpectedSocketException("The connection has been retired.");
            }
            catch (IOException e)
            {
                tcp.Retire();
                string log = $"{nameof(TcpReceiveData)}: Exception reading from the socket: {tcp.MachineName}: {e.InnerException?.GetType()}/{e.Message}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                Logger.Log(log);

                throw e.InnerException is SocketException se ? new ExpectedSocketException(se) : new ExpectedSocketException(log);
            }
        }

        internal static DATA ReadMessageFrame(AuthenticatedStream stream, out int bytesReceived)
        {
            ArgumentNullException.ThrowIfNull(stream);
            DATA packet = new MessageFrameReader().Read(stream);
            bytesReceived = Package.PACKAGE_SIZE;
            return packet;
        }

        [DoesNotReturn]
        private static void RetireAfterEof(TcpSk tcp)
        {
            tcp.Retire();
            if (InitAndCleanup.ReopenSocketDueToReadError)
            {
                InitAndCleanup.PleaseReopenSocket = InitAndCleanup.REOPEN_WHEN_WSAECONNRESET;
                InitAndCleanup.ReopenSocketDueToReadError = false;
            }

            throw new ExpectedSocketException("The peer closed the connection before a complete message was received.");
        }

        private static void PreProcessData(PackageType type)
        {
            switch (type)
            {
                case PackageType.Keyboard:
                    Interlocked.Increment(ref Package.PackageSent.Keyboard);
                    break;

                case PackageType.Mouse:
                    Interlocked.Increment(ref Package.PackageSent.Mouse);
                    break;

                case PackageType.Heartbeat:
                case PackageType.Heartbeat_ex:
                    Interlocked.Increment(ref Package.PackageSent.Heartbeat);
                    break;

                case PackageType.Hello:
                    Interlocked.Increment(ref Package.PackageSent.Hello);
                    break;

                case PackageType.ByeBye:
                    Interlocked.Increment(ref Package.PackageSent.ByeBye);
                    break;

                case PackageType.Matrix:
                    Interlocked.Increment(ref Package.PackageSent.Matrix);
                    break;

                default:
                    byte subtype = (byte)((uint)type & 0x000000FF);
                    switch (subtype)
                    {
                        case (byte)PackageType.ClipboardText:
                            Interlocked.Increment(ref Package.PackageSent.ClipboardText);
                            break;

                        case (byte)PackageType.ClipboardImage:
                            Interlocked.Increment(ref Package.PackageSent.ClipboardImage);
                            break;

                        default:
                            // Common.Log("Send: Other type (1-17)");
                            break;
                    }

                    break;
            }
        }

        private void SendQueued(TcpSk tcp, ReadOnlySpan<byte> frames, long queuedTicks)
        {
            ConnectionLifetime.ThrowIfCancellationRequested();
            bool diagnostics = PerformanceDiagnostics.Enabled;
            long start = Stopwatch.GetTimestamp();
            bool success = false;
            try
            {
                tcp.MessageStream.Write(frames);
                success = true;
                CountSentFrames(frames);
            }
            finally
            {
                long elapsed = Stopwatch.GetTimestamp() - start;
                if (Math.Max(queuedTicks, elapsed) >= Stopwatch.Frequency / 200)
                {
                    tcp.Peer.MarkDelay();
                }

                if (diagnostics)
                {
                    PerformanceDiagnostics.RecordTcpSend(tcp.MachineName, elapsed, queuedTicks, success,
                        (PackageType)frames[0] is PackageType.Mouse or PackageType.Keyboard);
                }
            }
        }

        internal static void CountSentFrames(ReadOnlySpan<byte> frames)
        {
            while (!frames.IsEmpty)
            {
                var type = (PackageType)frames[0];
                PreProcessData(type);
                frames = frames[(DATA.IsExtended(type) ? Package.PACKAGE_SIZE_EX : Package.PACKAGE_SIZE)..];
            }
        }

        private void SenderFailed(TcpSk tcp, Exception error)
        {
            try
            {
                tcp.Retire();
                if (ReferenceEquals(Common.Sk, this) && !ConnectionLifetime.IsCancellationRequested)
                {
                    Logger.Log($"Message writer stopped: {error.GetType().Name}: {error.Message}");
                    UpdateTcpSockets(tcp, SocketStatus.SendError);
                    UpdateTCPClients();
                }
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void TCPServerThread(object param)
        {
            // SuppressFlow fixes an issue on service mode, where the helper process can't get enough permissions to be started again.
            // More details can be found on: https://github.com/microsoft/PowerToys/pull/36892
            using var asyncFlowControl = ExecutionContext.SuppressFlow();

            try
            {
                TcpListener server = param as TcpListener;
                do
                {
                    Logger.LogDebug("TCPServerThread: Waiting for request...");
                    Socket s = server.AcceptSocket();

                    _ = Task.Run(() =>
                    {
                        try
                        {
                            AddSocket(s);
                        }
                        catch (Exception e)
                        {
                            Logger.Log(e);
                        }
                    });
                }
                while (true);
            }
            catch (InvalidOperationException e)
            {
                string log = $"TCPServerThread.AcceptSocket: The server socket could have been closed. {e.Message}";
                Logger.Log(log);
            }
            catch (SocketException e)
            {
                if (e.ErrorCode == (int)SocketError.Interrupted)
                {
                    Logger.Log("TCPServerThread.AcceptSocket: A blocking socket call was canceled.");
                }
                else
                {
                    Logger.Log(e);
                }
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        private static string GetMachineNameFromSocket(Socket socket)
        {
            string stringIP = socket.RemoteEndPoint.ToString();
            string name = null;

            try
            {
                // Remote machine has IP changed, update it.
                name = Dns.GetHostEntry((socket.RemoteEndPoint as IPEndPoint).Address).HostName;
            }
            catch (SocketException e)
            {
                Logger.Log($"{nameof(GetMachineNameFromSocket)}: {e.SocketErrorCode}");
                return stringIP;
            }

            // Remove the domain part.
            if (!string.IsNullOrEmpty(name))
            {
                int dotPos = name.IndexOf('.');

                if (dotPos > 0)
                {
                    Logger.LogDebug("Removing domain part from the full machine name: {0}.", Logger.MaskName(name));
                    name = name[..dotPos];
                }
            }

            return string.IsNullOrEmpty(name) ? stringIP : name;
        }

        internal static bool TryReadProtocolPrefix(Socket socket, byte[] prefix, int timeoutMs, CancellationToken lifetime)
        {
            if (socket == null || prefix == null || prefix.Length == 0)
            {
                return false;
            }

            using var registration = lifetime.Register(static state => ((Socket)state).Dispose(), socket);
            try
            {
                socket.ReceiveTimeout = timeoutMs;
                int totalRead = 0;
                while (totalRead < prefix.Length)
                {
                    int read = socket.Receive(prefix, totalRead, prefix.Length - totalRead, SocketFlags.None);
                    if (read <= 0)
                    {
                        socket.Dispose();
                        return false;
                    }

                    totalRead += read;
                }

                socket.ReceiveTimeout = 0;
                return !lifetime.IsCancellationRequested;
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                socket.Dispose();
                return false;
            }
        }

        private void AddSocket(Socket s)
        {
            byte[] prefix = new byte[4];
            if (!TryReadProtocolPrefix(s, prefix, 10000, ConnectionLifetime))
            {
                return;
            }

            if (prefix.AsSpan().SequenceEqual(PairingProtocol.MagicBytes))
            {
                PairingManager.HandleIncomingPairingSocket(s, ConnectionLifetime);
                return;
            }

            string machineName = Common.GetRemoteStringIP(s);
            if (string.IsNullOrWhiteSpace(machineName))
            {
                machineName = (s.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "unknown";
            }

            Logger.Log($"New connection from client: [{Logger.MaskName(machineName)}].");
            TcpSk tcp = AddTcpSocket(false, s, SocketStatus.Connecting, machineName, initialPeerBytes: prefix);
            StartNewTcpServer(tcp, machineName);
        }

        private void StartNewTcpServer(TcpSk tcp, string machineName)
        {
            void ServerThread()
            {
                // SuppressFlow fixes an issue on service mode, where the helper process can't get enough permissions to be started again.
                // More details can be found on: https://github.com/microsoft/PowerToys/pull/36892
                using var asyncFlowControl = ExecutionContext.SuppressFlow();

                try
                {
                    // Receiving packages
                    MainTCPRoutine(tcp, machineName, false);
                }
                catch (Exception e)
                {
                    Logger.Log(e);
                }
            }

            Thread t = new(ServerThread, "TCP Server Thread " + tcp.BackingSocket.LocalEndPoint.ToString() + " : " + machineName);

            // Clipboard OLE work is dispatched to the main UI thread.
            t.Start();
        }

        internal void UpdateTCPClients()
        {
            if (InvalidKeyFound)
            {
                return;
            }

            Logger.LogDebug("!!!!! UpdateTCPClients !!!!!");

            try
            {
                if (MachineStuff.MachineMatrix != null)
                {
                    Logger.LogDebug("MachineMatrix = " + string.Join(", ", MachineStuff.MachineMatrix.Select(Logger.MaskName)));

                    foreach (string st in MachineStuff.MachineMatrix)
                    {
                        string machineName = st.Trim();
                        if (!string.IsNullOrEmpty(machineName) &&
                            !machineName.Equals(Common.MachineName.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            bool found = Common.IsConnectedByAClientSocketTo(machineName) ||
                                Common.IsConnectingOrResolvingClientSocketTo(machineName);

                            if (found)
                            {
                                Logger.LogDebug(Logger.MaskName(machineName) + " is already connected! ^^^^^^^^^^^^^^^^^^^^^");
                                continue;
                            }

                            StartNewTcpClient(machineName);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        private static readonly Dictionary<string, List<IPAddress>> BadIPs = new();
        private static readonly Lock BadIPsLock = new();

        private static bool IsBadIP(string machineName, IPAddress ip)
        {
            lock (BadIPsLock)
            {
                return BadIPs.ContainsKey(machineName) && BadIPs.TryGetValue(machineName, out List<IPAddress> ips) && ips.Contains(ip);
            }
        }

        private static void AddBadIP(string machineName, IPAddress ip)
        {
            if (!IsBadIP(machineName, ip))
            {
                lock (BadIPsLock)
                {
                    List<IPAddress> ips;

                    if (BadIPs.ContainsKey(machineName))
                    {
                        _ = BadIPs.TryGetValue(machineName, out ips);
                    }
                    else
                    {
                        ips = new List<IPAddress>();
                        BadIPs.Add(machineName, ips);
                    }

                    ips.Add(ip);
                }
            }
        }

        internal static void ClearBadIPs()
        {
            lock (BadIPsLock)
            {
                if (BadIPs.Count > 0)
                {
                    BadIPs.Clear();
                }
            }
        }

        internal void StartNewTcpClient(string machineName)
        {
            void ClientThread(object obj)
            {
                // SuppressFlow fixes an issue on service mode, where the helper process can't get enough permissions to be started again.
                // More details can be found on: https://github.com/microsoft/PowerToys/pull/36892
                using var asyncFlowControl = ExecutionContext.SuppressFlow();

                IPHostEntry host = null;
                bool useName2IP = false;
                List<IPAddress> validAddresses = new();
                List<IPAddress> validatedAddresses = new();
                string validAddressesSt = string.Empty;

                // Add a dummy socket to show the status.
                Socket dummySocket = new(AddressFamily.Unspecified, SocketType.Stream, ProtocolType.Tcp);
                TcpSk dummyTcp = AddTcpSocket(true, dummySocket, SocketStatus.Resolving, machineName);

                Logger.LogDebug("Connecting to: " + Logger.MaskName(machineName));

                bool isDirectIp = IPAddress.TryParse(machineName.Trim(), out IPAddress directIp);
                if (isDirectIp)
                {
                    directIp = NormalizeAddress(directIp);
                    validAddresses.Add(directIp);
                    validAddressesSt += "[" + directIp.ToString() + "]";
                    Logger.LogDebug("Using direct IP address for " + Logger.MaskAddress(directIp));
                }

                if (!isDirectIp && HasName2IpMappingRules(Setting.Values.Name2IpPolicyList, Setting.Values.Name2IP))
                {
                    string[] name2ip = GetName2IpMappingLines(Setting.Values.Name2IpPolicyList, Setting.Values.Name2IP);
                    string[] nameNip;

                    if (name2ip != null)
                    {
                        foreach (string st in name2ip)
                        {
                            nameNip = st.Split(BlankSeparator, StringSplitOptions.RemoveEmptyEntries);

                            if (nameNip != null && nameNip.Length >= 2 && nameNip[0].Trim().Equals(machineName, StringComparison.OrdinalIgnoreCase)
                                && IPAddress.TryParse(nameNip[1].Trim(), out IPAddress ip) && !validAddressesSt.Contains("[" + ip.ToString() + "]")
                                )
                            {
                                validatedAddresses.Add(ip);
                                validAddressesSt += "[" + ip.ToString() + "]";
                            }
                        }
                    }

                    if (validatedAddresses.Count > 0)
                    {
                        useName2IP = true;

                        Logger.LogDebug("Using both user-defined Name-to-IP mappings and DNS result for " + Logger.MaskName(machineName));

                        Common.ShowToolTip(
                            Loc.F(
                                "同时使用自定义 IP 映射与 DNS 解析结果连接 {0}",
                                "Using both user-defined Name-to-IP mappings and DNS result for {0}",
                                machineName),
                            3000,
                            ToolTipIcon.Info,
                            false,
                            logText: "Using both user-defined Name-to-IP mappings and DNS result for " + Logger.MaskName(machineName));

                        if (CheckForSameSubNet(validatedAddresses, machineName))
                        {
                            foreach (IPAddress vip in validatedAddresses)
                            {
                                StartNewTcpClientThread(machineName, vip);
                            }
                        }

                        validatedAddresses.Clear();
                    }
                }

                if (!isDirectIp)
                {
                    try
                    {
                        host = Dns.GetHostEntry(machineName);
                    }
                    catch (SocketException e)
                    {
                        host = null;

                        if (KnownPeerAddresses.TryGetValue(machineName, out IPAddress cachedIp))
                        {
                            validAddresses.Add(cachedIp);
                            validAddressesSt += "[" + cachedIp.ToString() + "]";
                            Logger.Log($"DNS lookup failed for {Logger.MaskName(machineName)} ({e.SocketErrorCode}), falling back to cached address {Logger.MaskAddress(cachedIp)}.");
                        }
                        else if (!useName2IP)
                        {
                            LastClientDnsErrorMachine = machineName;
                            UpdateTcpSockets(dummyTcp, SocketStatus.Timeout);

                            Common.ShowToolTip(e.Message + ": " + machineName, 10000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus, logText: $"{e.SocketErrorCode}: {Logger.MaskName(machineName)}");

                            Logger.Log($"{nameof(StartNewTcpClient)}.{nameof(Dns.GetHostEntry)}: {e.SocketErrorCode}");
                        }
                    }
                }

                UpdateTcpSockets(dummyTcp, SocketStatus.NA);

                if (!MachineStuff.InMachineMatrix(machineName))
                {
                    // While Resolving from name to IP, user may have changed the machine name and clicked on Apply.
                    return;
                }

                if (host != null)
                {
                    string ipLog = string.Empty;

                    foreach (IPAddress ip in host.AddressList)
                    {
                        ipLog += "<" + Logger.MaskAddress(ip) + ">";

                        if ((ip.AddressFamily == AddressFamily.InterNetwork || ip.AddressFamily == AddressFamily.InterNetworkV6) && !validAddressesSt.Contains("[" + ip.ToString() + "]"))
                        {
                            validAddresses.Add(ip);
                            validAddressesSt += "[" + ip.ToString() + "]";
                        }
                    }

                    Logger.LogDebug(Logger.MaskName(machineName) + ipLog);
                }

                if (validAddresses.Count > 0)
                {
                    if (!Setting.Values.ReverseLookup)
                    {
                        validatedAddresses = validAddresses;
                        ClearBadIPs();
                    }
                    else
                    {
                        foreach (IPAddress ip in validAddresses)
                        {
                            if (IsBadIP(machineName, ip))
                            {
                                Logger.Log($"Skip bad IP address: {Logger.MaskAddress(ip)}");
                                continue;
                            }

                            try
                            {
                                // Reverse lookup to validate the IP Address.
                                string hn = Dns.GetHostEntry(ip).HostName;

                                if (hn.StartsWith(machineName, StringComparison.CurrentCultureIgnoreCase) || hn.Equals(ip.ToString(), StringComparison.OrdinalIgnoreCase))
                                {
                                    validatedAddresses.Add(ip);
                                }
                                else
                                {
                                    Logger.Log($"DNS information of machine not matched: {Logger.MaskName(machineName)} => {Logger.MaskAddress(ip)} => {Logger.MaskName(hn)}.");
                                    AddBadIP(machineName, ip);
                                }
                            }
                            catch (SocketException se)
                            {
                                Logger.Log($"{nameof(StartNewTcpClient)}: DNS information of machine not matched: {Logger.MaskName(machineName)} => {Logger.MaskAddress(ip)} => {se.SocketErrorCode}.");
                                AddBadIP(machineName, ip);
                            }
                            catch (ArgumentException ae)
                            {
                                Logger.Log($"{nameof(StartNewTcpClient)}: DNS information of machine not matched: {Logger.MaskName(machineName)} => {Logger.MaskAddress(ip)} => {ae.GetType().Name} ({ae.HResult}).");
                                AddBadIP(machineName, ip);
                            }
                        }
                    }
                }

                if (validatedAddresses.Count > 0)
                {
                    if (!CheckForSameSubNet(validatedAddresses, machineName))
                    {
                        return;
                    }

                    foreach (IPAddress ip in validatedAddresses)
                    {
                        StartNewTcpClientThread(machineName, ip);
                    }
                }
                else if (!useName2IP)
                {
                    Logger.Log("Cannot resolve IPv4 Addresses of machine: " + Logger.MaskName(machineName));

                    Common.ShowToolTip(
                        Loc.F(
                            "无法解析远程电脑 IP 地址：{0}。\r\n请检查 DNS 设置或在设置窗口的“IP 映射”中手动添加。",
                            "Unable to resolve IP address for remote PC: {0}.\r\nCheck DNS settings or add it manually under IP Mappings in Settings.",
                            machineName),
                        10000,
                        ToolTipIcon.Warning,
                        Setting.Values.ShowClipNetStatus,
                        logText: $"Cannot resolve IP Address of the remote machine: {Logger.MaskName(machineName)}.");
                }
            }

            Thread t = new(
                ClientThread, "StartNewTcpClient." + machineName);

            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        private bool CheckForSameSubNet(List<IPAddress> validatedAddresses, string machineName)
        {
            if (!Setting.Values.SameSubNetOnly)
            {
                return true;
            }

            // Only support if IPv4 addresses found in both.
            IEnumerable<IPAddress> remoteIPv4Addresses = validatedAddresses.Where(addr => addr?.AddressFamily == AddressFamily.InterNetwork);

            if (!remoteIPv4Addresses.Any())
            {
                Logger.Log($"No IPv4 resolved from the remote machine: {Logger.MaskName(machineName)}.");
                return true;
            }

            List<IPAddress> localIPv4Addresses = GetMyIPv4Addresses().ToList();

            if (localIPv4Addresses.Count == 0)
            {
                Logger.Log($"No IPv4 resolved from the local machine: {Logger.MaskName(Common.MachineName)}");
                return true;
            }

            foreach (IPAddress remote in remoteIPv4Addresses)
            {
                foreach (IPAddress local in localIPv4Addresses)
                {
                    byte[] myIPAddressBytes = local.GetAddressBytes();
                    byte[] yourIPAddressBytes = remote.GetAddressBytes();

                    // Same WAN?
                    if (myIPAddressBytes[0] == yourIPAddressBytes[0] && myIPAddressBytes[1] == yourIPAddressBytes[1])
                    {
                        return true;
                    }
                }
            }

            Logger.Log($"Skip machine not in the same network: {Logger.MaskName(machineName)}.");

            return false;
        }

        private IEnumerable<IPAddress> GetMyIPv4Addresses()
        {
            try
            {
                IEnumerable<IPAddress> ip4addresses = NetworkInterface.GetAllNetworkInterfaces()?
                    .Where(networkInterface =>
                        (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Ethernet || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                        && networkInterface.OperationalStatus == OperationalStatus.Up)
                        .SelectMany(ni => ni?.GetIPProperties()?.UnicastAddresses.Select(uni => uni?.Address))
                        .Where(addr => addr?.AddressFamily == AddressFamily.InterNetwork);

                return ip4addresses;
            }
            catch (Exception e)
            {
                Logger.Log(e);
                return Enumerable.Empty<IPAddress>();
            }
        }

        private void StartNewTcpClientThread(string machineName, IPAddress ip)
        {
            void NewTcpClient()
            {
                // SuppressFlow fixes an issue on service mode, where the helper process can't get enough permissions to be started again.
                // More details can be found on: https://github.com/microsoft/PowerToys/pull/36892
                using var asyncFlowControl = ExecutionContext.SuppressFlow();

                TcpClient tcpClient = null;

                try
                {
                    tcpClient = new TcpClient(AddressFamily.InterNetworkV6);
                    tcpClient.Client.DualMode = true;

                    TcpSk tcp = TryAddClientSocket(tcpClient.Client, machineName, ip);
                    if (tcp == null)
                    {
                        tcpClient.Dispose();
                        return;
                    }

                    // Update the other server socket's machine name based on this corresponding client socket.
                    UpdateTcpSockets(tcp, SocketStatus.Connecting);

                    Logger.LogDebug(string.Format(CultureInfo.CurrentCulture, "=====> Connecting to: {0}:{1}", Logger.MaskName(machineName), Logger.MaskAddress(ip)));

                    long attemptTimeout = Common.GetTick() + (CONNECT_TIMEOUT / 3);
                    long timeoutLeft;

                    do
                    {
                        if (ConnectionLifetime.IsCancellationRequested)
                        {
                            return;
                        }

                        try
                        {
                            tcpClient.Connect(ip, TcpPort + 1);
                        }
                        catch (ObjectDisposedException)
                        {
                            // When user reconnects.
                            Logger.LogDebug($"tcpClient.Connect: The socket has already been disposed: {Logger.MaskName(machineName)}:{Logger.MaskAddress(ip)}");
                            return;
                        }
                        catch (SocketException e)
                        {
                            if (ConnectionLifetime.IsCancellationRequested)
                            {
                                return;
                            }

                            timeoutLeft = attemptTimeout - Common.GetTick();

                            if (timeoutLeft > 0)
                            {
                                Logger.LogDebug($"tcpClient.Connect: {timeoutLeft}: {e.SocketErrorCode}");
                                Thread.Sleep(1000);
                                continue;
                            }
                            else
                            {
                                Logger.Log($"tcpClient.Connect: Unable to connect after a timeout: {Logger.MaskName(machineName)}:{Logger.MaskAddress(ip)} : {e.SocketErrorCode}");

                                string message = Loc.F("连接超时：{0}:{1}", "Connection timed out: {0}:{1}", machineName, ip);

                                Common.ShowToolTip(message, 5000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus, logText: $"Connection timed out: {Logger.MaskName(machineName)}:{Logger.MaskAddress(ip)}");

                                UpdateTcpSockets(tcp, SocketStatus.Timeout);
                                return;
                            }
                        }

                        break;
                    }
                    while (true);

                    Logger.LogDebug($"=====> Connected: {Logger.MaskEndpoint((IPEndPoint)tcpClient.Client.LocalEndPoint)} => {Logger.MaskName(machineName)}: {Logger.MaskAddress(ip)}");

                    // Sending/Receiving packages
                    MainTCPRoutine(tcp, machineName, true);
                }
                catch (ObjectDisposedException e)
                {
                    Logger.Log($"{nameof(StartNewTcpClientThread)}: The socket could have been closed/disposed due to machine switch: {e.Message}");
                }
                catch (SocketException e)
                {
                    // DHCP error, etc.
                    var localEndpoint = (IPEndPoint)tcpClient?.Client?.LocalEndPoint;
                    string localIP = localEndpoint?.ToString();

                    if (localIP != null && (localIP.StartsWith("169.254", StringComparison.InvariantCulture) || localIP.ToString().StartsWith("0.0", StringComparison.InvariantCulture)))
                    {
                        Common.ShowToolTip(
                            Loc.F("错误：本机在 [{0}] 上的网络连接受限。", "Error: Limited connectivity on [{0}].", localIP),
                            5000,
                            ToolTipIcon.Warning,
                            Setting.Values.ShowClipNetStatus,
                            logText: $"Error: The machine has limited connectivity on [{Logger.MaskEndpoint(localEndpoint)}].");
                    }
                    else
                    {
                        Logger.TelemetryLogTrace($"{nameof(StartNewTcpClientThread)}: Error: {e.SocketErrorCode} on the IP Address: {Logger.MaskEndpoint(localEndpoint)}", SeverityLevel.Error);
                    }
                }
                catch (Exception e)
                {
                    Logger.Log(e);
                }
            }

            Thread t = new(NewTcpClient, "TCP Client Thread " + machineName + " " + ip.ToString());

            t.Start();
        }

        private void FlagReopenSocketIfNeeded(Exception e)
        {
            /* SCENARIO: MachineA has MM blocked by firewall but MachineA can connect to MachineB so the tool would work normally (MM is not blocked by firewall in MachineB).
            * 1. a connection from A to B is working. Mouse/Keyboard is connected to A.
            * 2. User moves Mouse to B and lock B by Ctrl+Alt+L.
            * 3. B closes all sockets before switches to logon desktop. The client socket in A gets reset by B (the only connection between A and B).
            * 4. B is now on the logon desktop and tries to connect to A, connection fails since it is block by firewall in A.
            * 5. When the client socket gets reset in A, it should retry to connect to B => this is the fix implemented by few lines of code below.
            * */

            // WSAECONNRESET
            if (e is ExpectedSocketException se && se.ShouldReconnect)
            {
                InitAndCleanup.PleaseReopenSocket = InitAndCleanup.REOPEN_WHEN_WSAECONNRESET;
                Logger.Log($"MainTCPRoutine: {nameof(FlagReopenSocketIfNeeded)}");
            }
        }

        internal static readonly string[] Separator = new string[] { "\r\n" };
        internal static readonly char[] BlankSeparator = new char[] { ' ' };

        internal static string[] GetName2IpMappingLines(string policyMappings, string userMappings)
        {
            string combinedMappings = policyMappings + Separator[0] + userMappings;
            return combinedMappings.Split(Separator, StringSplitOptions.RemoveEmptyEntries);
        }

        // Policy-defined rules apply on their own: Name2IP is empty when the user has no rules or a policy disables them.
        internal static bool HasName2IpMappingRules(string policyMappings, string userMappings)
        {
            return !string.IsNullOrEmpty(policyMappings) || !string.IsNullOrEmpty(userMappings);
        }

        internal static DATA OpenMessageConnection(TcpSk tcp, string localName, ID localId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(localName);
            if (localId is ID.NONE or ID.ALL)
            {
                throw new InvalidDataException("A local machine identity is required.");
            }

            try
            {
                tcp.OpenMessageConnection();
                int previousTimeout = tcp.BackingSocket.ReceiveTimeout;
                try
                {
                    tcp.BackingSocket.ReceiveTimeout = CONNECT_TIMEOUT;
                    var hello = new DATA { Type = PackageType.Handshake, Src = localId, MachineName = localName };
                    _ = TcpSendData(tcp, hello.Bytes);
                    DATA peer = TcpReceiveData(tcp, out int count);
                    if (count != Package.PACKAGE_SIZE || peer.Type != PackageType.Handshake ||
                        peer.Src is ID.NONE or ID.ALL || string.IsNullOrWhiteSpace(peer.MachineName))
                    {
                        throw new InvalidDataException("The authenticated peer did not provide a valid machine identification.");
                    }

                    return peer;
                }
                finally
                {
                    if (!tcp.IsRetired)
                    {
                        tcp.BackingSocket.ReceiveTimeout = previousTimeout;
                    }
                }
            }
            catch
            {
                tcp.Retire();
                throw;
            }
        }

        internal static void ConfigureMessageSocket(Socket socket)
        {
            socket.SendBufferSize = LatencyOptions.TuneSendBuffer ? 16 * 1024 : Package.PACKAGE_SIZE * 10000;
            socket.ReceiveBufferSize = LatencyOptions.TuneBuffers ? 64 * 1024 : Package.PACKAGE_SIZE * 10000;
            socket.NoDelay = true;
            socket.SendTimeout = OutboundInputDispatcher.MaxQueueAgeMs;
            try
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 5);
                socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 1);
                socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, 3);
            }
            catch (Exception e) when (e is SocketException or PlatformNotSupportedException)
            {
                Logger.LogDebug("TCP keepalive tuning unavailable: " + e.Message);
            }
        }

        private void MainTCPRoutine(TcpSk tcp, string machineName, bool isClient)
        {
            try
            {
                RunTcpConnection(tcp, machineName, isClient);
            }
            finally
            {
                tcp.Dispose();
            }
        }

        internal void ReportProtocolMismatch(bool isClient)
        {
            if (isClient && !ConnectionLifetime.IsCancellationRequested && Interlocked.Exchange(ref protocolWarningShown, 1) == 0)
            {
                string notice = Loc.T(
                    "请将两台电脑的桌无界更新到相同版本（可保留现有配对密钥）。",
                    "Please update Desk without Borders to the same version on both computers (existing pairing key can be kept).");
                Logger.Log(notice);
                Common.ShowToolTip(notice, 10000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus);
            }
        }

        private void RunTcpConnection(TcpSk tcp, string machineName, bool isClient)
        {
            string remoteMachine = string.Empty;
            string strIP = string.Empty;
            ID remoteID = ID.NONE;

            TcpSk currentTcp = tcp;
            Socket currentSocket = currentTcp.BackingSocket;

            if (currentSocket == null)
            {
                Logger.LogDebug($"{nameof(MainTCPRoutine)}: The socket could have been closed/disposed by other threads.");
                return;
            }

            string endpoints = string.Empty;
            long started = Stopwatch.GetTimestamp();
            try
            {
                using var setup = ConnectionLifetime.Register(static state => ((TcpSk)state).Retire(), currentTcp);
                if (currentTcp.IsRetired)
                {
                    return;
                }

                currentTcp.Status = SocketStatus.Handshaking;
                string local = Logger.MaskEndpoint(currentSocket.LocalEndPoint as IPEndPoint);
                string remote = Logger.MaskEndpoint(currentSocket.RemoteEndPoint as IPEndPoint);
                endpoints = $"{local} -> {remote}";
                Logger.Log($"Message handshake started: {endpoints}, client={isClient}");
                ConfigureMessageSocket(currentSocket);
                DATA peer = OpenMessageConnection(currentTcp, Common.MachineName, Common.MachineID);
                if (ConnectionLifetime.IsCancellationRequested || currentTcp.IsRetired)
                {
                    return;
                }

                strIP = Common.GetRemoteStringIP(currentSocket, true);
                remoteMachine = peer.MachineName;
                if (!string.Equals(machineName, remoteMachine, StringComparison.Ordinal))
                {
                    Logger.LogDebug($"Expected name {Logger.MaskName(machineName)}, authenticated peer identified as {Logger.MaskName(remoteMachine)}.");
                }

                remoteID = peer.Src;
                currentTcp.MachineName = remoteMachine;
                var remoteEndpointIp = NormalizeAddress((currentSocket.RemoteEndPoint as IPEndPoint)?.Address);
                currentTcp.Address ??= remoteEndpointIp;
                RecordKnownPeerAddress(remoteMachine, currentTcp.Address ?? remoteEndpointIp);

                Logger.LogDebug($"MainTCPRoutine: Remote machineName/IP = {Logger.MaskName(remoteMachine)}/{Logger.MaskAddress(strIP)}");

                if (remoteMachine.Equals(Common.MachineName, StringComparison.OrdinalIgnoreCase))
                {
                    UpdateTcpSockets(currentTcp, SocketStatus.NA);
                    return;
                }

                if (IsUsableLanIPv4(remoteEndpointIp) && MachineStuff.InMachineMatrix(remoteMachine))
                {
                    UpsertName2IpMapping(remoteMachine, remoteEndpointIp, saveImmediately: true);
                }

                if (isClient && IPAddress.TryParse(machineName.Trim(), out IPAddress directIpUsed))
                {
                    PromoteDirectIpPeer(machineName, remoteMachine, currentTcp.Address ?? directIpUsed, remoteID);
                }

                ResetClientDiagnostics();
                currentTcp.MachineId = (uint)remoteID;
                currentTcp.Qos = SocketQos.TryAttach(currentSocket);
                currentTcp.Sender = new OutboundInputDispatcher(
                    (frames, queuedTicks) => SendQueued(currentTcp, frames, queuedTicks),
                    error => SenderFailed(currentTcp, error),
                    LatencyOptions.MergeMoves);
                UpdateTcpSockets(currentTcp, SocketStatus.Connected);
                if (!currentTcp.Available || currentTcp.Peer == null || ConnectionLifetime.IsCancellationRequested)
                {
                    return;
                }
                Logger.Log($"Authenticated peer identified: {Logger.MaskName(remoteMachine)}, {endpoints}, client={isClient}, elapsed={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}ms");

                if (Math.Abs(Common.GetTick() - Common.LastReconnectByHotKeyTime) < 5000)
                {
                    Common.ShowToolTip(
                        Loc.F("已连接到 {0}", "Connected to {0}", remoteMachine),
                        1000,
                        ToolTipIcon.Info,
                        Setting.Values.ShowClipNetStatus,
                        logText: "Connected to " + Logger.MaskName(remoteMachine));
                }

                Common.SendHeartBeat(initial: true);
                if (MachineStuff.MachinePool.TryFindMachineByName(remoteMachine, out MachineInf machineInfo))
                {
                    _ = MachineStuff.MachinePool.TryUpdateMachineID(remoteMachine, remoteID, true);
                    MachineStuff.RefreshDestination(machineInfo.Name, remoteID);
                    MachineStuff.UpdateMachinePoolStringSetting();
                }
                else if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    Common.ShowToolTip(
                        Loc.F("已连接到新电脑 {0}", "Connected to new PC {0}", remoteMachine),
                        1000,
                        ToolTipIcon.Info,
                        Setting.Values.ShowClipNetStatus,
                        logText: "Connected to new machine " + Logger.MaskName(remoteMachine));
                }

                if (!isClient)
                {
                    MachineStuff.UpdateClientSockets("MainTCPRoutine");
                }
            }
            catch (UnsupportedProtocolVersionException e)
            {
                if (isClient)
                {
                    LastClientProtocolMismatch = true;
                }

                UpdateTcpSockets(currentTcp, SocketStatus.Error);
                ReportProtocolMismatch(isClient);
                Logger.Log(e);
                return;
            }
            catch (IOException e) when (e.InnerException is AuthenticationTagMismatchException)
            {
                if (!isClient)
                {
                    _ = Interlocked.Increment(ref ServerAuthFailureCount);
                }

                UpdateTcpSockets(currentTcp, isClient ? SocketStatus.InvalidKey : SocketStatus.Error);
                Logger.Log("Peer authentication failed. Check that the existing security keys match.");
                Logger.Log(e);
                return;
            }
            catch (Exception e) when (e is CryptographicException or InvalidDataException)
            {
                UpdateTcpSockets(currentTcp, SocketStatus.Error);
                Logger.Log(e);
                return;
            }
            catch (Exception e) when (ConnectionLifetime.IsCancellationRequested && e is IOException or ObjectDisposedException or SocketException)
            {
                UpdateTcpSockets(currentTcp, SocketStatus.ForceClosed);
                Logger.Log($"Message setup canceled: {endpoints}");
                return;
            }
            catch (SocketException e)
            {
                UpdateTcpSockets(currentTcp, SocketStatus.Error);
                FlagReopenSocketIfNeeded(new ExpectedSocketException(e));
                Logger.Log($"Message setup failed: {endpoints}, elapsed={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}ms, {e.SocketErrorCode}");
                Logger.Log(e);
                return;
            }
            catch (ObjectDisposedException e)
            {
                UpdateTcpSockets(currentTcp, SocketStatus.ForceClosed);
                currentSocket.Close();
                Logger.Log($"Message setup socket disposed: {endpoints}, elapsed={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}ms, {e.Message}");
                return;
            }
            catch (Exception e)
            {
                UpdateTcpSockets(currentTcp, SocketStatus.ForceClosed);
                FlagReopenSocketIfNeeded(e);
                currentSocket.Close();
                Logger.Log($"Message setup failed: {endpoints}, elapsed={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}ms, {e.Message}");
                Logger.Log(e);
                return;
            }

            if (LatencyOptions.PrioritizeInput)
            {
                Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;
            }

            var moves = LatencyOptions.BatchReceivedMoves
                ? new ReceivedMouseMoves(batch => Receiver.ProcessMoves(batch, currentTcp, this))
                : null;
            while (currentTcp.Available && !ConnectionLifetime.IsCancellationRequested)
            {
                try
                {
                    DATA package = TcpReceiveData(currentTcp, out _);
                    AuthenticatedStream stream = currentTcp.MessageStream;
                    if (PerformanceDiagnostics.Enabled)
                    {
                        try
                        {
                            PerformanceDiagnostics.RecordRxSample(remoteMachine,
                                currentSocket.Available + stream.BufferedBytes + currentTcp.Frames.BufferedBytes);
                        }
                        catch (Exception error) when (error is SocketException or ObjectDisposedException)
                        {
                            // Socket may be closing concurrently.
                        }
                    }

                    int count = 0;
                    long start = Stopwatch.GetTimestamp();
                    do
                    {
                        if (!currentTcp.Available || ConnectionLifetime.IsCancellationRequested)
                        {
                            break;
                        }

                        if (package.Type is PackageType.Error or PackageType.Invalid or PackageType.Handshake or PackageType.HandshakeAck)
                        {
                            throw new InvalidDataException("Unexpected data on an identified authenticated connection.");
                        }

                        if (moves == null || !moves.TryQueue(package, (ID)currentTcp.MachineId, Common.MachineID, stream.BufferedBytes))
                        {
                            // A preceding move batch can take time to inject.
                            // Do not deliver a following click after retirement.
                            if (!currentTcp.Available || ConnectionLifetime.IsCancellationRequested)
                            {
                                break;
                            }

                            Receiver.ProcessPackage(package, currentTcp, this);
                        }
                    }
                    while (++count < MessageFrameReader.BatchLimit &&
                        Stopwatch.GetElapsedTime(start).TotalMilliseconds < 2 &&
                        currentTcp.Frames.TryReadBufferedMessage(stream, out package));

                    // Never wait for the next network read to finish a move.
                    moves?.Flush();
                }
                catch (Exception e)
                {
                    UpdateTcpSockets(currentTcp, SocketStatus.Error);
                    FlagReopenSocketIfNeeded(e);
                    currentSocket.Close();
                    Logger.Log(e);
                    break;
                }
            }

            if (remoteID != ID.NONE && ReferenceEquals(Common.Sk, this))
            {
                lock (TcpSocketsLock)
                {
                    if (!TcpSockets.Any(item => !ReferenceEquals(item, currentTcp) && !item.IsRetired &&
                        item.Status == SocketStatus.Connected && item.MachineId == (uint)remoteID))
                    {
                        _ = MachineStuff.RemoveDeadMachines(remoteID);
                    }
                }
            }
        }

        private void AcceptConnectionAndSendClipboardData(object param)
        {
            // SuppressFlow fixes an issue on service mode, where the helper process can't get enough permissions to be started again.
            // More details can be found on: https://github.com/microsoft/PowerToys/pull/36892
            using var asyncFlowControl = ExecutionContext.SuppressFlow();

            TcpListener server = param as TcpListener;

            do
            {
                Logger.LogDebug("SendClipboardData: Waiting for request...");
                Socket s = null;

                try
                {
                    s = server.AcceptSocket();
                }
                catch (InvalidOperationException e)
                {
                    Logger.Log($"The clipboard socket could have been closed. {e.Message}");
                    break;
                }
                catch (SocketException e)
                {
                    if (e.ErrorCode == (int)SocketError.Interrupted)
                    {
                        Logger.Log("server.AcceptSocket: A blocking socket call was canceled.");
                        continue;
                    }
                    else
                    {
                        Logger.Log(e);
                        break;
                    }
                }
                catch (Exception e)
                {
                    Logger.Log(e);
                    break;
                }

                if (s != null)
                {
                    try
                    {
                        if (!BulkTransfer.TryStart(nameof(SendOrReceiveClipboardData), ConnectionLifetime, () =>
                        {
                            using Socket accepted = s;
                            SendOrReceiveClipboardData(accepted);
                        }))
                        {
                            s.Dispose();
                        }
                    }
                    catch (Exception e)
                    {
                        s.Dispose();
                        Logger.Log(e);
                    }
                }
            }
            while (true);
        }

        private void SendOrReceiveClipboardData(Socket s)
        {
            var lifetime = ConnectionLifetime;
            long version = Clipboard.Revision;
            using var registration = lifetime.Register(static state => ((Socket)state).Dispose(), s);
            try
            {
                var remoteSocketEndpoint = (IPEndPoint)s.RemoteEndPoint;
                string remoteEndPoint = remoteSocketEndpoint.ToString();
                Logger.LogDebug("SendClipboardData: Request accepted: " + Logger.MaskEndpoint((IPEndPoint)s.LocalEndPoint) + "/" + Logger.MaskEndpoint(remoteSocketEndpoint));

                bool clientPushData = false;
                ClipboardPostAction postAction = ClipboardPostAction.Other;
                using AuthenticatedStream stream = Clipboard.ShakeHand(ref remoteEndPoint, s, isClient: false, ref clientPushData, ref postAction, this);

                if (stream == null)
                {
                    return;
                }
                else
                {
                    Logger.LogDebug($"{nameof(SendOrReceiveClipboardData)}: Clipboard connection accepted: " + Logger.MaskName(remoteEndPoint));
                    Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_SMALL_CLIPBOARD, -1, -1, -1 });
                }

                lifetime.ThrowIfCancellationRequested();
                DragDrop.IsDropping = false;
                DragDrop.IsDragging = false;
                DragDrop.DragMachine = (ID)1;

                if (clientPushData)
                {
                    using CancellationTokenSource transferCts = postAction == ClipboardPostAction.Desktop
                        ? CancellationTokenSource.CreateLinkedTokenSource(lifetime)
                        : null;
                    CancellationToken effectiveLifetime = transferCts?.Token ?? lifetime;
                    using IDisposable transferRegistration = transferCts != null
                        ? transferCts.Token.Register(static state => ((Socket)state).Dispose(), s)
                        : null;
                    Action cancelAction = transferCts != null
                        ? () =>
                        {
                            try
                            {
                                transferCts.Cancel();
                            }
                            catch (ObjectDisposedException)
                            {
                            }
                        }
                        : null;
                    Clipboard.ReceiveAndProcessClipboardData(
                        remoteEndPoint,
                        stream,
                        $"{postAction}",
                        effectiveLifetime,
                        version,
                        ownerLifetime: lifetime,
                        cancelTransfer: cancelAction);
                }
                else
                {
                    using CancellationTokenSource transferCts = postAction == ClipboardPostAction.Desktop
                        ? CancellationTokenSource.CreateLinkedTokenSource(lifetime)
                        : null;
                    CancellationToken effectiveLifetime = transferCts?.Token ?? lifetime;
                    using IDisposable transferRegistration = transferCts != null
                        ? transferCts.Token.Register(static state => ((Socket)state).Dispose(), s)
                        : null;
                    Action cancelAction = transferCts != null
                        ? () =>
                        {
                            try
                            {
                                transferCts.Cancel();
                            }
                            catch (ObjectDisposedException)
                            {
                            }
                        }
                        : null;
                    SendClipboardData(stream, remoteEndPoint, postAction, effectiveLifetime, cancelAction);
                }
            }
            catch (Exception e) when (Clipboard.IsConnectionCancellation(e, lifetime))
            {
                Logger.LogDebug("Clipboard connection canceled.");
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        internal void SendClipboardData(
            AuthenticatedStream ecStream,
            string remoteMachine,
            ClipboardPostAction postAction = ClipboardPostAction.Other,
            CancellationToken? transferLifetime = null,
            Action cancelTransfer = null)
        {
            CancellationToken effectiveLifetime = transferLifetime ?? ConnectionLifetime;
            var peer = FindRoute(MachineStuff.IdFromName(remoteMachine))?.Peer;
            var pacer = new TransferPacer(peer, effectiveLifetime);
            if (Common.RunWithNoAdminRight && Setting.Values.OneWayClipboardMode)
            {
                return;
            }

            byte[] header = new byte[1024];
            string headerString = string.Empty;
            if (Clipboard.TryAcquireLastDragDropFile(
                out string lastDragDropFile,
                out LocalPathLease pathLease,
                out bool isDirectory,
                out bool requiresLease))
            {
                string leaseValidationHeader = null;
                if (requiresLease)
                {
                    if (!LocalPathLease.TryCreate(lastDragDropFile, out pathLease))
                    {
                        leaseValidationHeader = $"{0}*{lastDragDropFile} not found or unavailable!";
                    }
                    else if (pathLease.IsDirectory)
                    {
                        pathLease.Dispose();
                        pathLease = null;
                        leaseValidationHeader = $"{0}*{lastDragDropFile} - Folder is not supported, zip it first!";
                    }
                    else if (!Clipboard.IsClipboardFileSizeSupported(pathLease.Length))
                    {
                        pathLease.Dispose();
                        pathLease = null;
                        leaseValidationHeader = $"{0}*{lastDragDropFile} - File too big (greater than 100MB), please drag and drop the file instead!";
                    }
                }

                using (pathLease)
                {
                    string fileName = null;
                    FileStream leasedFileStream = null;
                    long fileLength = -1;
                    TransferProgressSession progressSession = null;

                    try
                    {
                        if (leaseValidationHeader != null)
                        {
                            headerString = leaseValidationHeader;
                        }
                        else if (isDirectory)
                        {
                            headerString = $"{0}*{lastDragDropFile} - Folder is not supported, zip it first!";
                        }
                        else if (pathLease != null)
                        {
                            if (pathLease.IsDirectory)
                            {
                                headerString = $"{0}*{lastDragDropFile} - Folder is not supported, zip it first!";
                            }
                            else if (!Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                            {
                                try
                                {
                                    leasedFileStream = pathLease.OpenReadStream(Common.NETWORK_STREAM_BUF_SIZE);
                                }
                                catch (Exception e)
                                {
                                    Logger.Log(e);
                                }
                            })
                                || leasedFileStream == null)
                            {
                                return;
                            }
                            else
                            {
                                fileLength = leasedFileStream.Length;
                                headerString = $"{fileLength}*{lastDragDropFile}";
                            }
                        }
                        else
                        {
                            if (!Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                            {
                                if (lastDragDropFile.Contains("- File too big"))
                                {
                                    headerString = $"{0}*{lastDragDropFile}";
                                }
                                else if (!File.Exists(lastDragDropFile))
                                {
                                    headerString = Directory.Exists(lastDragDropFile)
                                        ? $"{0}*{lastDragDropFile} - Folder is not supported, zip it first!"
                                        : $"{0}*{lastDragDropFile} not found!";
                                }
                                else
                                {
                                    fileName = lastDragDropFile;
                                    fileLength = new FileInfo(fileName).Length;
                                    headerString = $"{fileLength}*{fileName}";
                                }
                            }))
                            {
                                return;
                            }
                        }

                        Common.GetBytesU(headerString).CopyTo(header, 0);

                        if (postAction == ClipboardPostAction.Desktop && fileLength >= 0 && (leasedFileStream != null || !string.IsNullOrEmpty(fileName)))
                        {
                            progressSession = TransferProgressTracker.BeginSession(
                                TransferDirection.Sending,
                                remoteMachine,
                                Path.GetFileName(lastDragDropFile),
                                fileLength,
                                null,
                                cancelTransfer);
                        }

                        ecStream.Write(header, 0, header.Length);

                        bool sent = SendClipboardFilePayloadCore(
                            ecStream,
                            leasedFileStream,
                            fileName,
                            effectiveLifetime,
                            pacer,
                            progressSession != null ? bytes => progressSession.ReportBytes(bytes) : null);
                        if (progressSession != null)
                        {
                            if (sent)
                            {
                                progressSession.Complete();
                            }
                            else if (effectiveLifetime.IsCancellationRequested && !ConnectionLifetime.IsCancellationRequested)
                            {
                                progressSession.Cancel();
                            }
                            else
                            {
                                progressSession.Fail(Localization.Loc.T("发送文件失败。", "Failed to send file."));
                            }
                        }
                    }
                    catch (Exception e) when (Clipboard.IsConnectionCancellation(e, effectiveLifetime))
                    {
                        if (effectiveLifetime.IsCancellationRequested && !ConnectionLifetime.IsCancellationRequested)
                        {
                            progressSession?.Cancel();
                        }
                        else
                        {
                            progressSession?.Fail(Localization.Loc.T("连接已断开。", "Connection closed."));
                        }

                        Logger.LogDebug("Clipboard file send canceled.");
                    }
                    catch (IOException e)
                    {
                        progressSession?.Fail(e.Message);
                        string log = $"{nameof(SendClipboardData)}: Exception accessing the socket: {e.InnerException?.GetType()}/{e.Message}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                        Logger.Log(log);
                    }
                    catch (SocketException e)
                    {
                        progressSession?.Fail(e.Message);
                        string log = $"{nameof(SendClipboardData)}: {e.GetType()}/{e.Message}. This is expected when the connection is closed by the remote host.";
                        Logger.Log(log);
                    }
                    catch (ObjectDisposedException e)
                    {
                        if (effectiveLifetime.IsCancellationRequested && !ConnectionLifetime.IsCancellationRequested)
                        {
                            progressSession?.Cancel();
                        }
                        else
                        {
                            progressSession?.Fail(Localization.Loc.T("连接已断开。", "Connection closed."));
                        }

                        string log = $"{nameof(SendClipboardData)}: {e.GetType()}/{e.Message}. This is expected when the socket is disposed by a machine switch for ex..";
                        Logger.Log(log);
                    }
                    finally
                    {
                        progressSession?.Dispose();
                        leasedFileStream?.Dispose();
                        Clipboard.CompleteLastDragDropFileSend(pathLease);
                    }
                }
            }
            else if (Clipboard.LastContent is { Bytes.Length: > 0 } content)
            {
                byte[] data = content.Bytes;
                headerString = $"{data.Length}*{(content.IsImage ? "image" : "text")}";
                Common.GetBytesU(headerString).CopyTo(header, 0);
                try
                {
                    ecStream.Write(header, 0, header.Length);
                    SendClipboardMemoryPayload(ecStream, data, ConnectionLifetime, pacer);
                }
                catch (IOException e)
                {
                    string log = $"{nameof(SendClipboardData)}: Exception accessing the socket: {e.InnerException?.GetType()}/{e.Message}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                    Logger.Log(log);
                }
                catch (SocketException e)
                {
                    string log = $"{nameof(SendClipboardData)}: {e.GetType()}/{e.Message}. This is expected when the connection is closed by the remote host.";
                    Logger.Log(log);
                }
                catch (ObjectDisposedException e)
                {
                    string log = $"{nameof(SendClipboardData)}: {e.GetType()}/{e.Message}. This is expected when the socket is disposed by a machine switch for ex..";
                    Logger.Log(log);
                }
            }
            else
            {
                Logger.Log("No data available in clipboard or LastDragDropFile!");
            }
        }

        internal static void SendClipboardFilePayload(AuthenticatedStream ecStream, Stream leasedFileStream, string fileName, CancellationToken lifetime = default, TransferPacer pacer = null, Action<long> reportBytes = null)
        {
            _ = SendClipboardFilePayloadCore(ecStream, leasedFileStream, fileName, lifetime, pacer, reportBytes);
        }

        private static bool SendClipboardFilePayloadCore(AuthenticatedStream ecStream, Stream leasedFileStream, string fileName, CancellationToken lifetime, TransferPacer pacer, Action<long> reportBytes)
        {
            // A diagnostic-only header must not authenticate as a successful empty file.
            bool sent = leasedFileStream != null
                ? SendFileEx(ecStream, leasedFileStream, lifetime, pacer, reportBytes)
                : !string.IsNullOrEmpty(fileName) && SendFile(ecStream, fileName, lifetime, pacer, reportBytes);
            if (sent)
            {
                lifetime.ThrowIfCancellationRequested();
                ecStream.CompleteWriting();
                Logger.LogDebug("Clipboard file write completed.");
            }

            return sent;
        }

        private static bool SendFileEx(AuthenticatedStream ecStream, string fileName, CancellationToken lifetime, TransferPacer pacer, Action<long> reportBytes)
        {
            try
            {
                using FileStream fileStream = new(fileName, FileMode.Open, FileAccess.Read,
                    FileShare.Read, Common.NETWORK_STREAM_BUF_SIZE, FileOptions.SequentialScan);
                return SendFileEx(ecStream, fileStream, lifetime, pacer, reportBytes);
            }
            catch (Exception e)
            {
                return HandleSendFileException(e);
            }
        }

        private static bool SendFileEx(AuthenticatedStream ecStream, Stream fileStream, CancellationToken lifetime, TransferPacer pacer, Action<long> reportBytes)
        {
            try
            {
                WriteClipboardPayload(ecStream, fileStream, lifetime, pacer, reportBytes);
                return true;
            }
            catch (Exception e) when (Clipboard.IsConnectionCancellation(e, lifetime))
            {
                Logger.LogDebug("Clipboard file write canceled.");
                return false;
            }
            catch (Exception e)
            {
                return HandleSendFileException(e);
            }
        }

        private static bool HandleSendFileException(Exception e)
        {
            if (e is IOException)
            {
                string log = $"{nameof(SendFileEx)}: Exception accessing the socket: {e.InnerException?.GetType()}/{e.Message}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                Logger.Log(log);
            }
            else
            {
                Logger.Log(e);
            }

            Common.ShowToolTip(e.Message, 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus, logText: Logger.FormatException(e));
            return false;
        }

        private static bool SendFile(AuthenticatedStream ecStream, string fileName, CancellationToken lifetime, TransferPacer pacer, Action<long> reportBytes)
        {
            bool r = false;

            if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
            {
                if (fileName.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\" + Common.BinaryName + @"\ScreenCaptures\", StringComparison.CurrentCultureIgnoreCase))
                {
                    r = SendFileEx(ecStream, fileName, lifetime, pacer, reportBytes);
                }
            }
            else
            {
                _ = Launch.ImpersonateLoggedOnUserAndDoSomething(() => { r = SendFileEx(ecStream, fileName, lifetime, pacer, reportBytes); });
            }

            return r;
        }

        internal static void WriteClipboardPayload(AuthenticatedStream destination, Stream source, CancellationToken lifetime, TransferPacer pacer, Action<long> reportBytes = null)
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(Common.NETWORK_STREAM_BUF_SIZE);
            try
            {
                long sentCount = 0;
                long lastByteReport = Environment.TickCount64;
                while (true)
                {
                    lifetime.ThrowIfCancellationRequested();
                    int read = source.Read(buffer, 0, Common.NETWORK_STREAM_BUF_SIZE);
                    if (read == 0)
                    {
                        reportBytes?.Invoke(sentCount);
                        return;
                    }

                    pacer?.BeforeWrite(read);
                    lifetime.ThrowIfCancellationRequested();
                    destination.Write(buffer.AsSpan(0, read));
                    sentCount += read;
                    if (reportBytes != null)
                    {
                        long now = Environment.TickCount64;
                        if (now - lastByteReport >= 80)
                        {
                            reportBytes(sentCount);
                            lastByteReport = now;
                        }
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
            }
        }

        internal static void SendClipboardMemoryPayload(AuthenticatedStream ecStream, byte[] data, CancellationToken lifetime = default, TransferPacer pacer = null)
        {
            try
            {
                ReadOnlySpan<byte> remaining = data;
                while (!remaining.IsEmpty)
                {
                    int count = Math.Min(Common.NETWORK_STREAM_BUF_SIZE, remaining.Length);
                    pacer?.BeforeWrite(count);
                    lifetime.ThrowIfCancellationRequested();
                    ecStream.Write(remaining[..count]);
                    remaining = remaining[count..];
                }

                lifetime.ThrowIfCancellationRequested();
            }
            catch (Exception e) when (Clipboard.IsConnectionCancellation(e, lifetime))
            {
                Logger.LogDebug("Clipboard data write canceled.");
                return;
            }
            catch (Exception e)
            {
                if (e is IOException)
                {
                    string log = $"{nameof(SendClipboardMemoryPayload)}: Exception accessing the socket: {e.InnerException?.GetType()}/{e.Message}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                    Logger.Log(log);
                }
                else
                {
                    Logger.Log(e);
                }

                Common.ShowToolTip(e.Message, 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus, logText: Logger.FormatException(e));
                return;
            }

            ecStream.CompleteWriting();
            Logger.LogDebug("Clipboard data write completed: " + data.Length.ToString(CultureInfo.InvariantCulture));
        }

        private TcpSk AddTcpSocket(bool isClient, Socket s, SocketStatus status, string machineName, ReadOnlyMemory<byte> initialPeerBytes = default)
        {
            Common.CloseAnUnusedSocket();
            TcpSk tcp = new(isClient, s, status, machineName, address: null, initialPeerBytes: initialPeerBytes);

            lock (TcpSocketsLock)
            {
#if ENABLE_LEGACY_DOS_PROTECTION
                PreventDoS(TcpSockets);
#endif
                TcpSockets.Add(tcp);
            }

            return tcp;
        }

        private TcpSk TryAddClientSocket(Socket s, string machineName, IPAddress ip)
        {
            Common.CloseAnUnusedSocket();
            lock (TcpSocketsLock)
            {
                if (ConnectionLifetime.IsCancellationRequested || TcpSockets.Any(t =>
                    t.IsClient && !t.IsRetired && t.MachineName.Equals(machineName, StringComparison.OrdinalIgnoreCase) &&
                    (t.Status == SocketStatus.Connected ||
                     (t.Status is SocketStatus.Connecting or SocketStatus.Handshaking && ip.Equals(t.Address)))))
                {
                    return null;
                }

                TcpSk tcp = new(true, s, SocketStatus.Connecting, machineName, ip);
#if ENABLE_LEGACY_DOS_PROTECTION
                PreventDoS(TcpSockets);
#endif
                TcpSockets.Add(tcp);
                return tcp;
            }
        }

        private void UpdateTcpSockets(TcpSk tcp, SocketStatus status)
        {
            if (status == SocketStatus.InvalidKey)
            {
                InvalidKeyFound = true;
                if (tcp.IsClient)
                {
                    // Retire closes the failed socket first. Keep its outgoing
                    // bad-key result visible instead of sweeping it as ForceClosed.
                    tcp.Status = SocketStatus.InvalidKey;
                    InvalidKeyFoundOnClientSocket = true;
                }
            }
            else if (status == SocketStatus.Connected)
            {
                InvalidKeyFound = false;
                InvalidKeyFoundOnClientSocket = false;
            }

            List<TcpSk> toBeRemoved = new();
            try
            {
                lock (TcpSocketsLock)
                {
                    if (TcpSockets != null)
                    {
                        if (status == SocketStatus.Connected && tcp.IsClient)
                        {
                            if (tcp.MachineId == Setting.Values.MachineId)
                            {
                                foreach (TcpSk item in TcpSockets)
                                {
                                    item.Status = SocketStatus.ForceClosed;
                                }

                                tcp = null;
                                Setting.Values.MachineId = Encryption.Ran.Next();
                                InitAndCleanup.UpdateMachineTimeAndID();
                                InitAndCleanup.PleaseReopenSocket = InitAndCleanup.REOPEN_WHEN_HOTKEY;

                                Logger.TelemetryLogTrace("MachineID conflict.", SeverityLevel.Information);
                            }
                            else if (Common.IsConnectedByAClientSocketTo(tcp.MachineName, this))
                            {
                                // Let other addresses finish their handshake. Only the first
                                // authenticated client may publish a route for this machine.
                                Logger.Log($"Closing duplicated socket {Logger.MaskName(tcp.MachineName)}: {Logger.MaskAddress(tcp.Address)}");
                                status = SocketStatus.ForceClosed;
                                tcp.Status = status;
                            }
                        }

                        foreach (TcpSk t in TcpSockets)
                        {
                            if (t.Status is SocketStatus.Error or SocketStatus.ForceClosed or SocketStatus.NA or
                                SocketStatus.Timeout or SocketStatus.SendError)
                            {
                                toBeRemoved.Add(t);
                            }
                        }

                        if (tcp != null)
                        {
                            tcp.Status = status;

                            if (status == SocketStatus.Connected)
                            {
                                tcp.Peer = TcpSockets.FirstOrDefault(t => !ReferenceEquals(t, tcp) &&
                                    t.Status == SocketStatus.Connected && t.MachineId == tcp.MachineId &&
                                    string.Equals(t.MachineName, tcp.MachineName, StringComparison.OrdinalIgnoreCase))?.Peer ?? new PeerSession();

                                // Update the socket's machine name based on its corresponding client/server socket.
                                foreach (TcpSk t in TcpSockets)
                                {
                                    if (t.MachineId == tcp.MachineId && t.IsClient != tcp.IsClient)
                                    {
                                        if ((string.IsNullOrEmpty(tcp.MachineName) || tcp.MachineName.Contains('.') || tcp.MachineName.Contains(':'))
                                            && !(string.IsNullOrEmpty(t.MachineName) || t.MachineName.Contains('.') || t.MachineName.Contains(':')))
                                        {
                                            tcp.MachineName = t.MachineName;
                                        }
                                        else if ((string.IsNullOrEmpty(t.MachineName) || t.MachineName.Contains('.') || t.MachineName.Contains(':'))
                                            && !(string.IsNullOrEmpty(tcp.MachineName) || tcp.MachineName.Contains('.') || tcp.MachineName.Contains(':')))
                                        {
                                            t.MachineName = tcp.MachineName;
                                        }
                                    }
                                }

                                if (string.IsNullOrEmpty(tcp.MachineName) || tcp.MachineName.Contains('.') || tcp.MachineName.Contains(':'))
                                {
                                    tcp.MachineName = MachineStuff.NameFromID((ID)tcp.MachineId);
                                }

                                if (string.IsNullOrEmpty(tcp.MachineName) || tcp.MachineName.Contains('.') || tcp.MachineName.Contains(':'))
                                {
                                    tcp.MachineName = Common.GetRemoteStringIP(tcp.BackingSocket);
                                }
                            }
                        }
                        else
                        {
                            Logger.Log("UpdateTcpSockets.Exception: Socket not found!");
                        }

                        foreach (TcpSk t in toBeRemoved)
                        {
                            _ = TcpSockets.Remove(t);
                        }

                        PublishRoutes();
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
            finally
            {
                foreach (TcpSk removed in toBeRemoved)
                {
                    removed.Retire();
                }
            }
        }

        private void PreventDoS(List<TcpSk> sockets)
        {
            if (sockets.Count > 100)
            {
                TcpSk tcp;

                try
                {
                    string msg = Application.ProductName + " has been terminated, too many connections.";

                    for (int i = 0; i < 10; i++)
                    {
                        tcp = sockets[i * 10];

                        if (tcp != null)
                        {
                            msg += $"\r\n{Common.MachineName}{(tcp.IsClient ? "=>" : "<=")}{tcp.MachineName}:{tcp.Status}";
                        }
                    }

                    _ = Launch.CreateLowIntegrityProcess(
                        "\"" + Path.GetDirectoryName(Application.ExecutablePath) + "\\" + Helper.HelperProcessName + ".exe\"",
                        "InternalError" + " \"" + msg + "\"",
                        0,
                        false,
                        0,
                        (short)ProcessWindowStyle.Hidden);
                }
                finally
                {
                    Common.MainForm.Quit(true, false);
                }
            }
        }
    }
}
