// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Microsoft.PowerToys.Telemetry;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Localization;

using SystemClipboard = System.Windows.Forms.Clipboard;

// <summary>
//     Clipboard related routines.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
namespace MouseWithoutBorders.Core;

internal static class Clipboard
{
    private static readonly char[] Comma = new char[] { ',' };
    private static readonly char[] Star = new char[] { '*' };
    private static readonly char[] NullSeparator = new char[] { '\0' };

    private const uint MAX_CLIPBOARD_FILE_SIZE_CAN_BE_SENT = 100 * 1024 * 1024; // 100MB
    private const int TEXT_HEADER_SIZE = 12;
    private const string TEXT_TYPE_SEP = "{4CFF57F7-BEDD-43d5-AE8F-27A61E886F2F}";
    private static readonly object LastDragDropFileLock = new();
    private static long lastClipboardEventTime;
    private static readonly ClipboardTimeline Timeline = new();
    internal static long Revision => Timeline.Revision;
    private static string lastMachineWithClipboardData;
    private static string lastDragDropFile;
    private static LocalPathLease lastDragDropFileLease;
    private static bool lastDragDropFileIsDirectory;
    private static bool lastDragDropFileRequiresLease;
    private static bool lastDragDropFileIsTransient;
    private static bool lastDragDropFileReleaseRequested;
    private static bool lastDragDropFileTransferCompleted;
    private static int lastDragDropFileActiveTransfers;
    private static long lastDragDropFileGeneration;
    private static ITimer lastDragDropFileReleaseTimer;
    private static long nextTransientDragValidationGeneration;
    private static long pendingTransientDragValidationGeneration;
    private static bool pendingTransientDragReleaseRequested;

    internal static TimeSpan TransientLeaseReleaseTimeout { get; set; } = TimeSpan.FromSeconds(30);

    internal static ID LastIDWithClipboardData { get; set; }

    internal static string LastDragDropFile
    {
        get
        {
            lock (LastDragDropFileLock)
            {
                return Clipboard.lastDragDropFile;
            }
        }

        set => SetLastDragDropFile(value, null);
    }

    internal static bool IsClipboardFileSizeSupported(long length)
    {
        return length <= MAX_CLIPBOARD_FILE_SIZE_CAN_BE_SENT;
    }

    internal static void SetLastDragDropFile(
        string path,
        LocalPathLease lease,
        bool isDirectory = false,
        bool requiresLease = false,
        bool isTransient = false)
    {
        LocalPathLease previousLease;
        ITimer previousTimer;

        lock (LastDragDropFileLock)
        {
            previousLease = lastDragDropFileLease;
            previousTimer = lastDragDropFileReleaseTimer;
            lastDragDropFileGeneration++;
            lastDragDropFile = path;
            lastDragDropFileLease = lease;
            lastDragDropFileIsDirectory = isDirectory;
            lastDragDropFileRequiresLease = requiresLease;
            lastDragDropFileIsTransient = isTransient;
            lastDragDropFileReleaseRequested = false;
            lastDragDropFileTransferCompleted = false;
            lastDragDropFileActiveTransfers = 0;
            lastDragDropFileReleaseTimer = null;
            pendingTransientDragValidationGeneration = 0;
            pendingTransientDragReleaseRequested = false;
        }

        previousTimer?.Dispose();
        previousLease?.Dispose();
    }

    internal static long BeginTransientDragFileValidation()
    {
        lock (LastDragDropFileLock)
        {
            pendingTransientDragValidationGeneration = ++nextTransientDragValidationGeneration;
            pendingTransientDragReleaseRequested = false;
            return pendingTransientDragValidationGeneration;
        }
    }

    internal static bool TrySetValidatedTransientDragFile(
        long validationGeneration,
        string path,
        LocalPathLease lease)
    {
        LocalPathLease previousLease = null;
        ITimer previousTimer = null;

        lock (LastDragDropFileLock)
        {
            if (pendingTransientDragValidationGeneration != validationGeneration
                || pendingTransientDragReleaseRequested)
            {
                if (pendingTransientDragValidationGeneration == validationGeneration)
                {
                    pendingTransientDragValidationGeneration = 0;
                    pendingTransientDragReleaseRequested = false;
                }

                return false;
            }

            previousLease = lastDragDropFileLease;
            previousTimer = lastDragDropFileReleaseTimer;
            pendingTransientDragValidationGeneration = 0;
            pendingTransientDragReleaseRequested = false;
            lastDragDropFileGeneration++;
            lastDragDropFile = path;
            lastDragDropFileLease = lease;
            lastDragDropFileIsDirectory = false;
            lastDragDropFileRequiresLease = false;
            lastDragDropFileIsTransient = true;
            lastDragDropFileReleaseRequested = false;
            lastDragDropFileTransferCompleted = false;
            lastDragDropFileActiveTransfers = 0;
            lastDragDropFileReleaseTimer = null;
        }

        previousTimer?.Dispose();
        previousLease?.Dispose();
        return true;
    }

    internal static void CancelTransientDragFileValidation(long validationGeneration)
    {
        lock (LastDragDropFileLock)
        {
            if (pendingTransientDragValidationGeneration == validationGeneration)
            {
                pendingTransientDragValidationGeneration = 0;
                pendingTransientDragReleaseRequested = false;
            }
        }
    }

    internal static bool TryAcquireLastDragDropFile(
        out string path,
        out LocalPathLease lease,
        out bool isDirectory,
        out bool requiresLease)
    {
        lock (LastDragDropFileLock)
        {
            path = lastDragDropFile;
            lease = lastDragDropFileLease?.Acquire();
            isDirectory = lastDragDropFileIsDirectory;
            requiresLease = lastDragDropFileRequiresLease;

            if (lease != null && lastDragDropFileIsTransient)
            {
                lastDragDropFileActiveTransfers++;
            }
        }

        return path != null;
    }

    internal static void RequestLastDragDropFileReleaseAfterSend() =>
        RequestLastDragDropFileReleaseAfterSend(TimeProvider.System);

    internal static void RequestLastDragDropFileReleaseAfterSend(TimeProvider timeProvider)
    {
        LocalPathLease ownerLeaseToRelease = null;
        ITimer timerToDispose = null;

        lock (LastDragDropFileLock)
        {
            if (pendingTransientDragValidationGeneration != 0)
            {
                pendingTransientDragReleaseRequested = true;
            }

            if (!lastDragDropFileIsTransient)
            {
                return;
            }

            lastDragDropFileReleaseRequested = true;
            if (lastDragDropFileTransferCompleted && lastDragDropFileActiveTransfers == 0)
            {
                ownerLeaseToRelease = ClearLastDragDropFileLocked(out timerToDispose);
            }
            else if (lastDragDropFileReleaseTimer == null)
            {
                long generation = lastDragDropFileGeneration;
                lastDragDropFileReleaseTimer = timeProvider.CreateTimer(
                    ReleaseExpiredTransientDragFile,
                    generation,
                    TransientLeaseReleaseTimeout,
                    Timeout.InfiniteTimeSpan);
            }
        }

        timerToDispose?.Dispose();
        ownerLeaseToRelease?.Dispose();
    }

    internal static void CompleteLastDragDropFileSend(LocalPathLease lease)
    {
        if (lease == null)
        {
            return;
        }

        LocalPathLease ownerLeaseToRelease = null;
        ITimer timerToDispose = null;

        lock (LastDragDropFileLock)
        {
            if (!lastDragDropFileIsTransient
                || !ReferenceEquals(lastDragDropFileLease, lease)
                || lastDragDropFileActiveTransfers == 0)
            {
                return;
            }

            lastDragDropFileActiveTransfers--;
            lastDragDropFileTransferCompleted = true;
            if (lastDragDropFileReleaseRequested && lastDragDropFileActiveTransfers == 0)
            {
                ownerLeaseToRelease = ClearLastDragDropFileLocked(out timerToDispose);
            }
        }

        timerToDispose?.Dispose();
        ownerLeaseToRelease?.Dispose();
    }

    private static void ReleaseExpiredTransientDragFile(object state)
    {
        long generation = (long)state;
        LocalPathLease ownerLeaseToRelease = null;
        ITimer timerToDispose = null;

        lock (LastDragDropFileLock)
        {
            if (generation == lastDragDropFileGeneration
                && lastDragDropFileIsTransient
                && lastDragDropFileReleaseRequested
                && lastDragDropFileActiveTransfers == 0)
            {
                ownerLeaseToRelease = ClearLastDragDropFileLocked(out timerToDispose);
            }
        }

        timerToDispose?.Dispose();
        ownerLeaseToRelease?.Dispose();
    }

    private static LocalPathLease ClearLastDragDropFileLocked(out ITimer timer)
    {
        LocalPathLease ownerLease = lastDragDropFileLease;
        timer = lastDragDropFileReleaseTimer;
        lastDragDropFile = null;
        lastDragDropFileLease = null;
        lastDragDropFileIsDirectory = false;
        lastDragDropFileRequiresLease = false;
        lastDragDropFileIsTransient = false;
        lastDragDropFileReleaseRequested = false;
        lastDragDropFileTransferCompleted = false;
        lastDragDropFileActiveTransfers = 0;
        lastDragDropFileReleaseTimer = null;
        return ownerLease;
    }

    internal static string LastMachineWithClipboardData
    {
        get => Clipboard.lastMachineWithClipboardData;
        set => Clipboard.lastMachineWithClipboardData = value;
    }

    private static long LastClipboardEventTime
    {
        get => Clipboard.lastClipboardEventTime;
        set => Clipboard.lastClipboardEventTime = value;
    }

    private static IntPtr NextClipboardViewer { get; set; }

    internal sealed record MemoryContent(byte[] Bytes, bool IsImage);
    private static MemoryContent lastContent;
    internal static MemoryContent LastContent => Volatile.Read(ref lastContent);

    private static object lastClipboardObject = string.Empty;

    internal static bool HasSwitchedMachineSinceLastCopy { get; set; }

    internal static bool CheckClipboardEx(ByteArrayOrString data, bool isFilePath)
    {
        Logger.LogDebug($"{nameof(CheckClipboardEx)}: ShareClipboard = {Setting.Values.ShareClipboard}, TransferFile = {Setting.Values.TransferFile}, data = {data}.");
        Logger.LogDebug($"{nameof(CheckClipboardEx)}: {nameof(Setting.Values.OneWayClipboardMode)} = {Setting.Values.OneWayClipboardMode}.");

        if (!Setting.Values.ShareClipboard)
        {
            return false;
        }

        if (Common.RunWithNoAdminRight && Setting.Values.OneWayClipboardMode)
        {
            return false;
        }

        if (Common.GetTick() - LastClipboardEventTime < 1000)
        {
            Logger.LogDebug("GetTick() - lastClipboardEventTime < 1000");
            LastClipboardEventTime = Common.GetTick();
            return false;
        }

        LastClipboardEventTime = Common.GetTick();

        try
        {
            Timeline.Publish();
            Volatile.Write(ref lastContent, null);
            LastDragDropFile = null;
            MemoryContent content = null;

            string stringData = null;
            byte[] byteData = null;

            if (data.IsByteArray)
            {
                byteData = data.GetByteArray();
            }
            else
            {
                stringData = data.GetString();
            }

            if (stringData != null)
            {
                if (!HasSwitchedMachineSinceLastCopy)
                {
                    if (lastClipboardObject is string lastStringData && lastStringData.Equals(stringData, StringComparison.OrdinalIgnoreCase))
                    {
                        Logger.LogDebug("CheckClipboardEx: Same string data.");
                        return false;
                    }
                }

                HasSwitchedMachineSinceLastCopy = false;

                if (isFilePath)
                {
                    Logger.LogDebug("Clipboard contains FileDropList");

                    if (!Setting.Values.TransferFile)
                    {
                        Logger.LogDebug("TransferFile option is unchecked.");
                        return false;
                    }

                    string filePath = stringData;
                    if (!LocalPathLease.TryCreate(filePath, out LocalPathLease lease))
                    {
                        Logger.Log("CheckClipboardEx: Rejected non-local or unstable path: " + filePath);
                    }
                    else if (!lease.IsDirectory && lease.Length <= MAX_CLIPBOARD_FILE_SIZE_CAN_BE_SENT)
                    {
                        Logger.LogDebug("Clipboard contains: " + filePath);
                        lease.Dispose();
                        SetLastDragDropFile(filePath, null, requiresLease: true);
                        Common.SendClipboardBeat();
                        Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_BIG_CLIPBOARD, -1, Common.ICON_BIG_CLIPBOARD, -1 });
                    }
                    else
                    {
                        if (lease.IsDirectory)
                        {
                            Logger.LogDebug("Clipboard contains a directory: " + filePath);
                            lease.Dispose();
                            SetLastDragDropFile(filePath, null, isDirectory: true);
                            Common.SendClipboardBeat();
                        }
                        else
                        {
                            lease.Dispose();
                            LastDragDropFile = filePath + " - File too big (greater than 100MB), please drag and drop the file instead!";
                            Common.SendClipboardBeat();
                            Logger.Log("Clipboard: File too big: " + filePath);
                        }

                        Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_ERROR, -1, Common.ICON_ERROR, -1 });
                    }
                }
                else
                {
                    byte[] texts = Common.GetBytesU(stringData);

                    using MemoryStream ms = new();
                    using (DeflateStream s = new(ms, CompressionMode.Compress, true))
                    {
                        s.Write(texts, 0, texts.Length);
                    }

                    Logger.LogDebug("Plain/Zip = " + texts.Length.ToString(CultureInfo.CurrentCulture) + "/" +
                        ms.Length.ToString(CultureInfo.CurrentCulture));

                    content = new MemoryContent(ms.ToArray(), false);
                }
            }
            else if (byteData != null)
            {
                if (!HasSwitchedMachineSinceLastCopy)
                {
                    if (lastClipboardObject is byte[] lastByteData && Enumerable.SequenceEqual(lastByteData, byteData))
                    {
                        Logger.LogDebug("CheckClipboardEx: Same byte[] data.");
                        return false;
                    }
                }

                HasSwitchedMachineSinceLastCopy = false;

                Logger.LogDebug("Clipboard contains image");
                content = new MemoryContent(byteData.AsSpan().ToArray(), true);
            }
            else
            {
                Logger.LogDebug("*** Clipboard contains something else!");
                return false;
            }

            lastClipboardObject = data;

            if (content is { Bytes.Length: > 0 })
            {
                Volatile.Write(ref lastContent, content);
                if (content.Bytes.Length > ClipboardAssembler.MaxBytes)
                {
                    Common.SendClipboardBeat();
                    Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_BIG_CLIPBOARD, -1, Common.ICON_BIG_CLIPBOARD, -1 });
                }
                else
                {
                    Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_SMALL_CLIPBOARD, -1, -1, -1 });
                    SendClipboardDataUsingTCP(content.Bytes, content.IsImage);
                }

                return true;
            }
        }
        catch (Exception e)
        {
            Logger.Log(e);
        }

        return false;
    }

    private static void SendClipboardDataUsingTCP(byte[] bytes, bool image)
    {
        SocketStuff sk = Common.Sk;
        if (sk == null || sk.ConnectionLifetime.IsCancellationRequested)
        {
            return;
        }

        // All routes share the frozen bytes of this one copy.
        var machines = Setting.Values.Input.Machines;
        ID source = Common.MachineID;
        foreach (TcpSk route in sk.Routes)
        {
            if (route.Available && route.MachineId != (uint)source && machines.Contains(route.MachineName.Trim()) &&
                !route.Sender.EnqueueClipboard(bytes, image, source))
            {
                Logger.Log("Instant clipboard queue full or closed.");
            }
        }
    }

    internal static Task ReceiveInstantClipboard(MemoryStream content, bool image, long expectedRevision)
    {
        if (!Timeline.TryCommit(expectedRevision))
        {
            return Task.CompletedTask;
        }

        try
        {
            Task applied;
            if (image)
            {
                Interlocked.Increment(ref Package.PackageReceived.ClipboardImage);
                applied = SetImage(content, expectedRevision + 1);
            }
            else
            {
                Interlocked.Increment(ref Package.PackageReceived.ClipboardText);
                applied = SetClipboardData(content, expectedRevision + 1);
            }

            Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_SMALL_CLIPBOARD, -1, Common.ICON_SMALL_CLIPBOARD, -1 });
            return applied;
        }
        catch (Exception e)
        {
            Logger.Log("ReceiveInstantClipboard: " + Logger.FormatException(e));
            return Task.CompletedTask;
        }
    }

    private static readonly SemaphoreSlim ClipboardReceiveGate = new(initialCount: 1, maxCount: 1);

    internal static void Announce(string source, CancellationToken lifetime) =>
        Timeline.Publish(source, Environment.TickCount64, lifetime);

    internal static void PullPending(string postAction)
    {
        if (Timeline.TakePending(Environment.TickCount64) is { } notice &&
            Common.Sk is { } owner && owner.ConnectionLifetime == notice.Lifetime)
        {
            StartPull(owner, notice.Source, postAction, notice.Revision);
        }
    }

    internal static void GetRemoteClipboard(string postAction) =>
        StartPull(Common.Sk, LastMachineWithClipboardData, postAction, Revision);

    private static void StartPull(SocketStuff owner, string source, string postAction, long version)
    {
        if (owner == null || string.IsNullOrWhiteSpace(source) || Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
        {
            return;
        }

        if (!BulkTransfer.TryStart(nameof(ConnectAndGetData), owner.ConnectionLifetime,
            () => ConnectAndGetData(owner, source, postAction, version)))
        {
            Logger.LogDebug("Clipboard pull skipped: busy or shutting down.");
        }
    }

    private static void ConnectAndGetData(SocketStuff owner, string source, string postAction, long version)
    {
        string remoteMachine;
        TcpClient clipboardTcpClient = null;
        string postAct = postAction;

        Logger.LogDebug("ConnectAndGetData.postAction: " + postAct);

        ClipboardPostAction clipboardPostAct = postAct.Contains("mspaint,", StringComparison.OrdinalIgnoreCase) ? ClipboardPostAction.Mspaint
            : postAct.Equals("desktop", StringComparison.OrdinalIgnoreCase) ? ClipboardPostAction.Desktop
            : ClipboardPostAction.Other;

        CancellationTokenSource transferCts = null;
        TransferProgressSession progressSession = null;
        bool handedOffToReceive = false;
        try
        {
            remoteMachine = clipboardPostAct == ClipboardPostAction.Mspaint ? postAct.Split(Comma)[1] : source;

            remoteMachine = remoteMachine.Trim();

            owner.ConnectionLifetime.ThrowIfCancellationRequested();
            if (!Common.IsConnectedByAClientSocketTo(remoteMachine, owner))
            {
                owner.ConnectionLifetime.ThrowIfCancellationRequested();
                Logger.Log($"No potential inbound connection from {Logger.MaskName(Common.MachineName)} to {Logger.MaskName(remoteMachine)}, ask for a push back instead.");
                ID machineId = MachineStuff.MachinePool.ResolveID(remoteMachine);

                if (machineId != ID.NONE)
                {
                    Common.SkSend(
                        new DATA()
                        {
                            Type = PackageType.ClipboardAsk,
                            Des = machineId,
                            MachineName = Common.MachineName,
                            PostAction = clipboardPostAct,
                        },
                        null,
                        owner);
                }
                else
                {
                    Logger.Log($"Unable to resolve {Logger.MaskName(remoteMachine)} to its long IP.");
                }

                return;
            }

            if (clipboardPostAct == ClipboardPostAction.Desktop)
            {
                transferCts = CancellationTokenSource.CreateLinkedTokenSource(owner.ConnectionLifetime);
                CancellationTokenSource cts = transferCts;
                progressSession = TransferProgressTracker.BeginSession(
                    TransferDirection.Receiving,
                    remoteMachine,
                    string.Empty,
                    0,
                    null,
                    () =>
                    {
                        try
                        {
                            cts.Cancel();
                        }
                        catch (ObjectDisposedException)
                        {
                        }
                    });
            }

            Common.ShowToolTip(
                Loc.F("正在连接到 {0}", "Connecting to {0}", remoteMachine),
                2000,
                ToolTipIcon.Info,
                Setting.Values.ShowClipNetStatus,
                logText: "Connecting to " + Logger.MaskName(remoteMachine));

            CancellationToken connectLifetime = transferCts?.Token ?? owner.ConnectionLifetime;
            clipboardTcpClient = ConnectToRemoteClipboardSocket(remoteMachine, owner, connectLifetime);
        }
        catch (Exception e) when (IsConnectionCancellation(e, transferCts?.Token ?? owner.ConnectionLifetime))
        {
            if (transferCts != null && transferCts.IsCancellationRequested && !owner.ConnectionLifetime.IsCancellationRequested)
            {
                progressSession?.Cancel();
            }
            else
            {
                progressSession?.Fail(Loc.T("连接已断开。", "Connection closed."));
            }

            progressSession?.Dispose();
            transferCts?.Dispose();
            Logger.LogDebug("Clipboard connection canceled.");
            return;
        }
        catch (ThreadAbortException)
        {
            progressSession?.Fail(Loc.T("传输已中止。", "Transfer aborted."));
            progressSession?.Dispose();
            transferCts?.Dispose();
            Logger.Log("The current thread is being aborted (1).");
            if (clipboardTcpClient != null && clipboardTcpClient.Connected)
            {
                clipboardTcpClient.Client.Close();
            }

            return;
        }
        catch (Exception e)
        {
            progressSession?.Fail(e.Message);
            progressSession?.Dispose();
            transferCts?.Dispose();
            Logger.Log(e);
            Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE]
            {
                Common.ICON_BIG_CLIPBOARD,
                -1, Common.ICON_BIG_CLIPBOARD, -1,
            });
            Common.ShowToolTip(e.Message, 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus, logText: Logger.FormatException(e));
            return;
        }

        bool clientPushData = false;
        CancellationToken effectiveLifetime = transferCts?.Token ?? owner.ConnectionLifetime;

        Socket socket = clipboardTcpClient.Client;
        using (transferCts)
        using (progressSession)
        using (clipboardTcpClient)
        using (effectiveLifetime.Register(static state => ((Socket)state).Dispose(), socket))
        using (AuthenticatedStream stream = ShakeHand(ref remoteMachine, socket, isClient: true, ref clientPushData, ref clipboardPostAct, owner))
        {
            if (stream != null && !effectiveLifetime.IsCancellationRequested)
            {
                handedOffToReceive = true;
                ReceiveAndProcessClipboardData(
                    remoteMachine,
                    stream,
                    postAct,
                    effectiveLifetime,
                    version,
                    progressSession,
                    owner.ConnectionLifetime);
            }
            else if (!handedOffToReceive && progressSession != null)
            {
                if (transferCts != null && transferCts.IsCancellationRequested && !owner.ConnectionLifetime.IsCancellationRequested)
                {
                    progressSession.Cancel();
                }
                else
                {
                    progressSession.Fail(Loc.T("未能建立传输连接。", "Unable to establish transfer connection."));
                }
            }
        }
    }

    internal static void ReceiveAndProcessClipboardData(
        string remoteMachine,
        AuthenticatedStream stream,
        string postAct,
        CancellationToken lifetime,
        long version,
        TransferProgressSession progressSession = null,
        CancellationToken? ownerLifetime = null,
        Action cancelTransfer = null)
    {
        if (!ExecuteClipboardReceive(
                () => ReceiveAndProcessClipboardDataCore(remoteMachine, stream, postAct, lifetime, version, progressSession, ownerLifetime, cancelTransfer),
                waitMilliseconds: 3000, lifetime))
        {
            if (lifetime.IsCancellationRequested && ownerLifetime is { IsCancellationRequested: false })
            {
                progressSession?.Cancel();
            }
            else
            {
                progressSession?.Fail(Loc.T("上一个传输仍在进行中，请稍后再试。", "Previous transfer is still active."));
            }

            Logger.Log("Rejecting clipboard transfer because the previous transfer is still active.");
        }
    }

    private static void ReceiveAndProcessClipboardDataCore(
        string remoteMachine,
        AuthenticatedStream stream,
        string postAct,
        CancellationToken lifetime,
        long version,
        TransferProgressSession progressSession,
        CancellationToken? ownerLifetime,
        Action cancelTransfer)
    {
        ReceivedDestinationFile destinationFile = null;
        Stream m = null;
        bool isDesktopDrop = postAct.Equals("desktop", StringComparison.OrdinalIgnoreCase);
        bool ownsProgressSession = false;
        TransferProgressSession activeProgress = progressSession;

        if (isDesktopDrop && activeProgress == null)
        {
            activeProgress = TransferProgressTracker.BeginSession(
                TransferDirection.Receiving,
                remoteMachine,
                string.Empty,
                0,
                null,
                cancelTransfer);
            ownsProgressSession = true;
        }

        void FailOrCancelProgress(string message)
        {
            if (activeProgress == null)
            {
                return;
            }

            if (lifetime.IsCancellationRequested && ownerLifetime is { IsCancellationRequested: false })
            {
                activeProgress.Cancel();
            }
            else
            {
                activeProgress.Fail(message);
            }
        }

        void CloseDestinationFile()
        {
            destinationFile?.Dispose();
            destinationFile = null;
            m?.Close();
            m = null;
        }

        void DeleteDestinationFile(string path)
        {
            try
            {
                bool success;
                if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
                {
                    File.Delete(path);
                    success = true;
                }
                else
                {
                    success = Launch.ImpersonateLoggedOnUserAndDoSomething(() => File.Delete(path));
                }

                if (!success)
                {
                    Logger.Log($"Could not delete incomplete destination file: {path}");
                }
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        void CommitDestinationFile(string sourcePath, string destinationPath)
        {
            bool success;
            if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
            {
                File.Move(sourcePath, destinationPath, overwrite: true);
                success = true;
            }
            else
            {
                success = Launch.ImpersonateLoggedOnUserAndDoSomething(() => File.Move(sourcePath, destinationPath, overwrite: true));
            }

            if (!success)
            {
                throw new IOException($"Could not replace destination file: {destinationPath}");
            }
        }

        void CreateDestinationFile(string path)
        {
            destinationFile = new ReceivedDestinationFile(path, DeleteDestinationFile, CommitDestinationFile);
            m = destinationFile.Stream;
        }

        try
        {
            byte[] header = new byte[1024];
            string fileName = null;
            string tempFile = "data", savingFolder = string.Empty;
            Common.ToggleIconsIndex = 0;
            int rv;

            if ((rv = stream.ReadEx(header, 0, header.Length)) < header.Length)
            {
                FailOrCancelProgress(Loc.T("读取文件头失败。", "Failed to read file header."));
                Logger.Log("Reading header failed: " + rv.ToString(CultureInfo.CurrentCulture));
                Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE]
                {
                    Common.ICON_BIG_CLIPBOARD,
                    -1, -1, -1,
                });
                return;
            }

            fileName = Common.GetStringU(header).Replace("\0", string.Empty);
            Logger.LogDebug("Header: " + fileName);
            string[] headers = fileName.Split(Star);

            if (headers.Length < 2 || !long.TryParse(headers[0], out long dataSize) || dataSize < 0)
            {
                FailOrCancelProgress(Loc.T("文件头格式无效。", "Invalid file header."));
                Logger.Log(string.Format(
                    CultureInfo.CurrentCulture,
                    "Reading header failed: {0}:{1}",
                    headers.Length,
                    fileName));
                Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE]
                {
                    Common.ICON_BIG_CLIPBOARD,
                    -1, -1, -1,
                });
                return;
            }

            fileName = headers[1];

            string diagnosticFailure = null;
            if (isDesktopDrop && dataSize == 0)
            {
                if (fileName.Contains("Folder is not supported", StringComparison.OrdinalIgnoreCase))
                {
                    diagnosticFailure = Loc.T("暂不支持直接传输文件夹，请先压缩为 ZIP。", "Folders are not supported directly. Please zip it first.");
                }
                else if (fileName.Contains("not found", StringComparison.OrdinalIgnoreCase))
                {
                    diagnosticFailure = Loc.T("发送端未找到目标文件或文件不可用。", "Source file was not found or is unavailable.");
                }
                else if (fileName.Contains("File too big", StringComparison.OrdinalIgnoreCase))
                {
                    diagnosticFailure = Loc.T("文件超过 100 MB 限制。", "File exceeds the 100 MB limit.");
                }
            }

            if (diagnosticFailure != null)
            {
                FailOrCancelProgress(diagnosticFailure);
                Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_ERROR, -1, Common.ICON_ERROR, -1 });
                Common.ShowToolTip(diagnosticFailure, 3000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus);
                return;
            }

            Logger.LogDebug(string.Format(
                CultureInfo.CurrentCulture,
                "Receiving {0}:{1} from {2}...",
                Path.GetFileName(fileName),
                dataSize,
                remoteMachine));
            Common.ShowToolTip(
                Loc.F(
                    "正在从 {1} 接收 {0}...",
                    "Receiving {0} from {1}...",
                    Path.GetFileName(fileName),
                    remoteMachine),
                5000,
                ToolTipIcon.Info,
                Setting.Values.ShowClipNetStatus);
            if (fileName.StartsWith("image", StringComparison.CurrentCultureIgnoreCase) ||
                fileName.StartsWith("text", StringComparison.CurrentCultureIgnoreCase))
            {
                m = new MemoryStream();
            }
            else
            {
                // Create received files in the same context that the destination folder is created
                // in. For per-user storage (the user's Desktop) that means as the logged-on user, so
                // the file ends up owned by that user and inherits the folder's permissions. On the
                // logon/screen-saver desktop the storage lives under Program Files where there is no
                // interactive user to impersonate, so create the file directly.
                bool TryCreateDestinationFile(string path)
                {
                    CloseDestinationFile();

                    bool success = false;
                    try
                    {
                        if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
                        {
                            CreateDestinationFile(path);
                            success = true;
                        }
                        else
                        {
                            success = Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                            {
                                CreateDestinationFile(path);
                            });
                        }

                        if (!success || m == null)
                        {
                            CloseDestinationFile();
                            Logger.Log(string.Format(
                                CultureInfo.CurrentCulture,
                                "Could not create destination file: {0}",
                                path));
                        }
                    }
                    catch (Exception e)
                    {
                        Logger.Log(e);
                        CloseDestinationFile();
                    }

                    return success && m != null;
                }

                if (postAct.Equals("desktop", StringComparison.OrdinalIgnoreCase))
                {
                    // Create the folder and open the file in a single impersonated scope so both
                    // are owned by the logged-on user. Falls back to Desktop\DWB\ if a custom path fails.
                    CloseDestinationFile();
                    string customPath = Setting.Values.FileTransferCachePath;
                    string safeFileName = Path.GetFileName(fileName);
                    bool success = false;
                    try
                    {
                        success = Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                        {
                            savingFolder = FileTransferPathHelper.ResolveDragDropDirectory(customPath);
                            tempFile = Path.Combine(savingFolder, safeFileName);

                            try
                            {
                                _ = Directory.CreateDirectory(savingFolder);
                                CreateDestinationFile(tempFile);
                            }
                            catch (Exception ex) when (!string.IsNullOrEmpty(customPath))
                            {
                                Logger.Log($"Failed to create destination file under custom path '{savingFolder}', falling back to default: {ex.Message}");
                                CloseDestinationFile();
                                savingFolder = FileTransferPathHelper.GetDefaultDragDropDirectory();
                                tempFile = Path.Combine(savingFolder, safeFileName);
                                _ = Directory.CreateDirectory(savingFolder);
                                CreateDestinationFile(tempFile);
                            }
                        });
                    }
                    catch (Exception e)
                    {
                        Logger.Log(e);
                        CloseDestinationFile();
                    }

                    if (!success || m == null)
                    {
                        CloseDestinationFile();
                        FailOrCancelProgress(Loc.T("无法创建目标文件。", "Unable to create target file."));
                        string destinationPath = tempFile.Equals("data", StringComparison.Ordinal)
                            ? Path.GetFileName(fileName)
                            : tempFile;
                        Logger.Log(string.Format(
                            CultureInfo.CurrentCulture,
                            "Could not create desktop destination file while impersonating the logged-on user: {0}",
                            destinationPath));
                        Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_ERROR, -1, Common.ICON_ERROR, -1 });
                        Common.ShowToolTip(Loc.T("无法创建目标文件。", "Unable to create target file."), 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus);
                        return;
                    }

                    activeProgress?.UpdateMetadata(Path.GetFileName(fileName), dataSize, savingFolder);
                }
                else if (postAct.Contains("mspaint", StringComparison.OrdinalIgnoreCase))
                {
                    tempFile = Path.Combine(Common.GetMyStorageDir(), $"ScreenCapture-{remoteMachine}.png");
                    if (!TryCreateDestinationFile(tempFile))
                    {
                        Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_ERROR, -1, Common.ICON_ERROR, -1 });
                        Common.ShowToolTip(Loc.T("无法创建目标文件。", "Unable to create target file."), 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus);
                        return;
                    }
                }
                else
                {
                    tempFile = Path.Combine(Common.GetMyStorageDir(), Path.GetFileName(fileName));
                    if (!TryCreateDestinationFile(tempFile))
                    {
                        Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_ERROR, -1, Common.ICON_ERROR, -1 });
                        Common.ShowToolTip(Loc.T("无法创建目标文件。", "Unable to create target file."), 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus);
                        return;
                    }
                }

                Logger.Log("==> " + tempFile);
            }

            Common.ShowToolTip(
                Loc.F(
                    "正在从 {1} 接收 {0}...",
                    "Receiving {0} from {1}...",
                    Path.GetFileName(fileName),
                    remoteMachine),
                5000,
                ToolTipIcon.Info,
                Setting.Values.ShowClipNetStatus);

            void ReportProgress()
            {
                if (Common.ToggleIcons == null)
                {
                    Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE]
                    {
                                Common.ICON_SMALL_CLIPBOARD,
                                -1, Common.ICON_SMALL_CLIPBOARD, -1,
                    });
                }

                string text = Loc.F(
                    "已接收 {0}KB：{1}",
                    "{0}KB received: {1}",
                    m.Length / 1024,
                    Path.GetFileName(fileName));

                Common.DoSomethingInUIThread(() =>
                {
                    Common.MainForm.SetTrayIconText(text);
                });
            }

            if (!ReceivePayload(
                    stream,
                    m,
                    dataSize,
                    ReportProgress,
                    destinationFile,
                    lifetime,
                    activeProgress != null ? bytes => activeProgress.ReportBytes(bytes) : null))
            {
                Logger.Log($"Received incomplete file: expected {dataSize} bytes, wrote {m.Length} bytes.");
                CloseDestinationFile();
                FailOrCancelProgress(Loc.T("未能完整接收目标文件。", "Failed to receive the complete target file."));
                Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_ERROR, -1, Common.ICON_ERROR, -1 });
                Common.ShowToolTip(Loc.T("未能完整接收目标文件。", "Failed to receive the complete target file."), 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus);
                return;
            }

            if (m != null && fileName != null)
            {
                long receivedLength = dataSize;
                Logger.LogDebug(receivedLength.ToString(CultureInfo.CurrentCulture) + " bytes received.");
                // A newer copy may already own the clipboard. Desktop drops
                // and screen captures do not replace it.
                if (!postAct.Equals("desktop", StringComparison.OrdinalIgnoreCase) &&
                    !postAct.Contains("mspaint", StringComparison.OrdinalIgnoreCase))
                {
                    if (!Timeline.TryCommit(version))
                    {
                        return;
                    }

                    version++;
                }

                string toolTipText = null;
                string sizeText = receivedLength >= 1024
                    ? (receivedLength / 1024).ToString(CultureInfo.CurrentCulture) + "KB"
                    : receivedLength.ToString(CultureInfo.CurrentCulture) + "Bytes";

                PowerToysTelemetry.Log.WriteEvent(new MouseWithoutBorders.Telemetry.MouseWithoutBordersClipboardFileTransferEvent());

                if (fileName.StartsWith("image", StringComparison.CurrentCultureIgnoreCase))
                {
                    if (Revision != version)
                    {
                        return;
                    }

                    _ = SetImage(m, version);
                    toolTipText = Loc.F(
                        "已从 {1} 接收图片（{0}）并写入剪贴板。",
                        "{0} image from {1} is in Clipboard.",
                        sizeText,
                        remoteMachine);
                }
                else if (fileName.StartsWith("text", StringComparison.CurrentCultureIgnoreCase))
                {
                    toolTipText = Loc.F(
                        "已从 {1} 接收文本（{0}）并写入剪贴板。",
                        "{0} text from {1} is in Clipboard.",
                        sizeText,
                        remoteMachine);
                    if (Revision != version)
                    {
                        return;
                    }

                    _ = SetClipboardData(m, version);
                }
                else if (tempFile != null)
                {
                    if (postAct.Equals("desktop", StringComparison.OrdinalIgnoreCase))
                    {
                        activeProgress?.Complete(savingFolder);
                        toolTipText = Loc.F(
                            "已从 {2} 接收文件 {1}（{0}）！",
                            "{0} {1} received from {2}!",
                            sizeText,
                            Path.GetFileName(fileName),
                            remoteMachine);

                        _ = Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                        {
                            ProcessStartInfo startInfo = new();
                            startInfo.UseShellExecute = true;
                            startInfo.WorkingDirectory = savingFolder;
                            startInfo.FileName = savingFolder;
                            startInfo.Verb = "open";
                            _ = Process.Start(startInfo);
                        });
                    }
                    else if (postAct.Contains("mspaint", StringComparison.OrdinalIgnoreCase))
                    {
                        m.Close();
                        m = null;
                        Common.OpenImage(tempFile);
                        toolTipText = Loc.F(
                            "已从 {2} 接收并打开截图 {1}（{0}）。",
                            "Opened screenshot {1} ({0}) from {2}.",
                            sizeText,
                            Path.GetFileName(tempFile),
                            remoteMachine);
                    }
                    else
                    {
                        StringCollection filePaths = new()
                        {
                            tempFile,
                        };
                        Clipboard.SetFileDropList(filePaths, version);
                        toolTipText = Loc.F(
                            "已从 {2} 接收文件 {1}（{0}）并写入剪贴板。",
                            "{0} {1} from {2} is in Clipboard.",
                            sizeText,
                            Path.GetFileName(fileName),
                            remoteMachine);
                    }
                }

                if (!string.IsNullOrWhiteSpace(toolTipText))
                {
                    Common.ShowToolTip(toolTipText, 5000, ToolTipIcon.Info, Setting.Values.ShowClipNetStatus);
                }

                Common.DoSomethingInUIThread(() =>
                {
                    Common.MainForm.UpdateNotifyIcon();
                });
            }
        }
        catch (Exception e) when (IsConnectionCancellation(e, lifetime))
        {
            FailOrCancelProgress(Loc.T("连接已断开。", "Connection closed."));
            Logger.LogDebug("Clipboard transfer ended with its connection.");
        }
        catch (ThreadAbortException)
        {
            FailOrCancelProgress(Loc.T("传输已中止。", "Transfer aborted."));
            Logger.Log("The current thread is being aborted (3).");
        }
        catch (EndOfStreamException e)
        {
            FailOrCancelProgress(Loc.T("未能完整接收目标文件。", "Failed to receive the complete target file."));
            Logger.Log($"{nameof(ReceiveAndProcessClipboardData)}: {Logger.FormatException(e)}");
            Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_ERROR, -1, Common.ICON_ERROR, -1 });
            Common.ShowToolTip(Loc.T("未能完整接收目标文件。", "Failed to receive the complete target file."), 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus);
        }
        catch (Exception e)
        {
            FailOrCancelProgress(e.Message);
            if (e is IOException)
            {
                string log = $"{nameof(ReceiveAndProcessClipboardData)}: Exception accessing the socket: {e.InnerException?.GetType()}/{e.Message}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                Logger.Log(log);
            }
            else
            {
                Logger.Log(e);
            }

            Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE]
            {
                Common.ICON_BIG_CLIPBOARD,
                -1, Common.ICON_BIG_CLIPBOARD, -1,
            });
            Common.ShowToolTip(e.Message, 1000, ToolTipIcon.Info, Setting.Values.ShowClipNetStatus, logText: Logger.FormatException(e));
        }
        finally
        {
            CloseDestinationFile();
            if (ownsProgressSession)
            {
                activeProgress?.Dispose();
            }
        }
    }

    internal static bool ReceivePayload(
        AuthenticatedStream stream,
        Stream memoryDestination,
        long expectedLength,
        Action reportProgress,
        ReceivedDestinationFile destinationFile = null,
        CancellationToken lifetime = default,
        Action<long> reportBytes = null)
    {
        Stream destination = destinationFile?.Stream ?? memoryDestination;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(Common.NETWORK_STREAM_BUF_SIZE);
        try
        {
            long receivedCount = 0;
            long lastReport = Environment.TickCount64;
            long lastByteReport = lastReport;
            while (receivedCount < expectedLength)
            {
                lifetime.ThrowIfCancellationRequested();
                int count = (int)Math.Min(Common.NETWORK_STREAM_BUF_SIZE, expectedLength - receivedCount);
                int read = stream.ReadEx(buffer, 0, count);
                if (read != count)
                {
                    return false;
                }

                destination.Write(buffer, 0, read);
                receivedCount += read;
                long now = Environment.TickCount64;
                if (receivedCount < expectedLength)
                {
                    if (reportBytes != null && now - lastByteReport >= 80)
                    {
                        reportBytes(receivedCount);
                        lastByteReport = now;
                    }

                    if (now - lastReport >= 250)
                    {
                        reportProgress();
                        lastReport = now;
                    }
                }
            }

            // Even an empty file needs an authenticated end marker. The final
            // progress callback accesses the stream before Complete closes it.
            lifetime.ThrowIfCancellationRequested();
            if (stream.Read(buffer, 0, 1) != 0 || destination.Length != expectedLength)
            {
                return false;
            }

            lifetime.ThrowIfCancellationRequested();
            reportBytes?.Invoke(receivedCount);
            reportProgress();
            lifetime.ThrowIfCancellationRequested();
            if (destinationFile != null)
            {
                destinationFile.Complete();
            }
            else
            {
                destination.Flush();
            }

            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    internal static bool ExecuteClipboardReceive(Action receiveAction, int waitMilliseconds, CancellationToken lifetime = default)
    {
        if (!ClipboardReceiveGate.Wait(waitMilliseconds, lifetime))
        {
            return false;
        }

        try
        {
            receiveAction();
            return true;
        }
        finally
        {
            ClipboardReceiveGate.Release();
        }
    }

    internal static void FinishClipboardRequest(AuthenticatedStream stream, bool isClient, bool clientPushData)
    {
        // Only the payload sender has any further writes after identification.
        bool sendsPayload = isClient ? clientPushData : !clientPushData;
        if (!sendsPayload)
        {
            stream.CompleteWriting();
        }
        else if (stream.ReadByte() != -1)
        {
            throw new IOException("Unexpected data after clipboard request.");
        }
    }

    internal static bool IsConnectionCancellation(Exception error, CancellationToken lifetime)
    {
        if (!lifetime.IsCancellationRequested)
        {
            return false;
        }

        // NetworkStream can wrap the socket error raised by local disposal.
        if (error is IOException { InnerException: not null })
        {
            error = error.InnerException;
        }

        return error is OperationCanceledException or ObjectDisposedException or EndOfStreamException ||
            error is SocketException { SocketErrorCode: SocketError.OperationAborted or SocketError.Interrupted or SocketError.ConnectionAborted or SocketError.NotSocket };
    }

    internal static AuthenticatedStream ShakeHand(ref string remoteName, Socket s, bool isClient, ref bool clientPushData, ref ClipboardPostAction postAction, SocketStuff owner)
    {
        const int CLIPBOARD_HANDSHAKE_TIMEOUT = 30;
        bool handShaken = false;
        AuthenticatedStream stream = null;

        try
        {
            owner.ConnectionLifetime.ThrowIfCancellationRequested();
            s.SendTimeout = s.ReceiveTimeout = CLIPBOARD_HANDSHAKE_TIMEOUT * 1000;
            s.NoDelay = true;
            s.SendBufferSize = s.ReceiveBufferSize = LatencyOptions.BulkBufferBytes;

            string remoteLogName = Logger.MaskEndpoint((System.Net.IPEndPoint)s.RemoteEndPoint);
            stream = AuthenticatedStream.Open(s, isClient, isClipboard: true);
            DATA package = new()
            {
                Type = clientPushData ? PackageType.ClipboardPush : PackageType.Clipboard,
                PostAction = postAction,
                Src = Common.MachineID,
                MachineName = Common.MachineName,
            };

            byte[] buf = new byte[Package.PACKAGE_SIZE_EX];

            Logger.LogDebug($"{nameof(ShakeHand)}: Writing header package.");
            stream.Write(package.Bytes, 0, Package.PACKAGE_SIZE_EX);

            Logger.LogDebug($"{nameof(ShakeHand)}: Sent: clientPush={clientPushData}, postAction={postAction}.");

            Logger.LogDebug($"{nameof(ShakeHand)}: Reading header package.");

            int bytesReceived = stream.ReadEx(buf, 0, Package.PACKAGE_SIZE_EX);
            package.Bytes = buf;

            string name = "Unknown";

            if (bytesReceived == Package.PACKAGE_SIZE_EX)
            {
                if (package.Type == PackageType.Clipboard || (!isClient && package.Type == PackageType.ClipboardPush))
                {
                    name = package.MachineName;
                    remoteLogName = Logger.MaskName(name);

                    Logger.LogDebug($"{nameof(ShakeHand)}: Connection from {Logger.MaskName(name)}:{package.Src}");

                    if ((!isClient || string.Equals(remoteName, name, StringComparison.OrdinalIgnoreCase))
                        && package.Src is not ID.NONE and not ID.ALL
                        && package.Src != Common.MachineID
                        && MachineStuff.MachinePool.ResolveID(name) == package.Src
                        && Common.IsConnectedTo(package.Src, owner))
                    {
                        remoteName = name;
                        if (!isClient)
                        {
                            clientPushData = package.Type == PackageType.ClipboardPush;
                            postAction = package.PostAction;
                        }

                        FinishClipboardRequest(stream, isClient, clientPushData);
                        Logger.LogDebug($"{nameof(ShakeHand)}: Received: clientPush={clientPushData}, postAction={postAction}.");
                        handShaken = true;
                    }
                    else
                    {
                        Logger.LogDebug($"{nameof(ShakeHand)}: No active connection to the machine: {Logger.MaskName(name)}.");
                    }
                }
                else
                {
                    Logger.LogDebug($"{nameof(ShakeHand)}: Unexpected package type: {package.Type}.");
                }
            }
            else
            {
                Logger.LogDebug($"{nameof(ShakeHand)}: BytesTransferred != PACKAGE_SIZE_EX: {bytesReceived}");
            }

            if (!handShaken && !owner.ConnectionLifetime.IsCancellationRequested)
            {
                string msg = Loc.F(
                    "剪贴板连接被拒绝：{0}:{1}/{2}",
                    "Clipboard connection rejected: {0}:{1}/{2}",
                    name,
                    remoteName,
                    package.Src);
                string log = $"Clipboard connection rejected: {Logger.MaskName(name)}:{remoteLogName}/{package.Src}";
                Logger.Log(log);
                Common.ShowToolTip(msg, 3000, ToolTipIcon.Warning, logText: log);
                Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_BIG_CLIPBOARD, -1, -1, -1 });
            }
        }
        catch (Exception e) when (IsConnectionCancellation(e, owner.ConnectionLifetime))
        {
            Logger.LogDebug("Clipboard handshake canceled.");
        }
        catch (UnsupportedProtocolVersionException e)
        {
            Logger.Log(e);
            owner.ReportProtocolMismatch(isClient);
        }
        catch (ThreadAbortException)
        {
            Logger.Log($"{nameof(ShakeHand)}: The current thread is being aborted.");
        }
        catch (Exception e)
        {
            if (e is IOException)
            {
                string log = $"{nameof(ShakeHand)}: Exception accessing the socket: {Logger.FormatException(e)}. (This is expected when the remote machine closes the connection during desktop switch or reconnection.)";
                Logger.Log(log);
            }
            else
            {
                Logger.Log(e);
            }

            Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE]
            {
                Common.ICON_BIG_CLIPBOARD,
                -1, Common.ICON_BIG_CLIPBOARD, -1,
            });
            Common.MainForm.UpdateNotifyIcon();
            Common.ShowToolTip(e.Message, 1000, ToolTipIcon.Warning, Setting.Values.ShowClipNetStatus, logText: Logger.FormatException(e));
        }
        finally
        {
            if (!handShaken)
            {
                stream?.Dispose();
            }
        }

        return handShaken ? stream : null;
    }

    internal static TcpClient ConnectToRemoteClipboardSocket(string remoteMachine, SocketStuff owner, CancellationToken? overrideLifetime = null)
    {
        CancellationToken lifetime = overrideLifetime ?? owner.ConnectionLifetime;
        lifetime.ThrowIfCancellationRequested();
        TcpClient clipboardTcpClient = new(AddressFamily.InterNetworkV6);
        try
        {
            clipboardTcpClient.Client.DualMode = true;
            Common.DoSomethingInUIThread(() => Common.MainForm.ChangeIcon(Common.ICON_SMALL_CLIPBOARD));

            System.Net.IPAddress ip = Common.GetConnectedClientSocketIPAddressFor(remoteMachine, owner);
            Logger.LogDebug($"{nameof(ConnectToRemoteClipboardSocket)}Connecting to {Logger.MaskName(remoteMachine)}:{Logger.MaskAddress(ip)}:{owner.TcpPort}...");

            ValueTask connect = ip != null
                ? clipboardTcpClient.ConnectAsync(ip, owner.TcpPort, lifetime)
                : clipboardTcpClient.ConnectAsync(remoteMachine, owner.TcpPort, lifetime);
            connect.AsTask().GetAwaiter().GetResult();
            lifetime.ThrowIfCancellationRequested();

            Logger.LogDebug($"Connected from {Logger.MaskEndpoint((System.Net.IPEndPoint)clipboardTcpClient.Client.LocalEndPoint)}. Getting data...");
            return clipboardTcpClient;
        }
        catch
        {
            clipboardTcpClient.Dispose();
            throw;
        }
    }

    internal static string DecodeText(Stream data)
    {
        data.Position = 0;
        using DeflateStream deflate = new(data, CompressionMode.Decompress, leaveOpen: true);
        using StreamReader reader = new(deflate, Encoding.Unicode, detectEncodingFromByteOrderMarks: false, bufferSize: 8192);
        char[] buffer = ArrayPool<char>.Shared.Rent(8192);
        try
        {
            StringBuilder text = new();
            int count;
            while ((count = reader.Read(buffer.AsSpan())) > 0)
            {
                if (text.Length + count > MAX_CLIPBOARD_FILE_SIZE_CAN_BE_SENT / sizeof(char))
                {
                    throw new InvalidDataException("Expanded clipboard text exceeds the transfer limit.");
                }

                text.Append(buffer, 0, count);
            }

            return text.ToString();
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer, clearArray: true);
        }
    }

    // Keep the completion of the STA write observable to a following
    // paste on the message channel. The stream is owned by the reader and
    // must be decoded/copied before returning to it.
    private static async Task PostClipboardWrite(Action write, IDisposable resource = null)
    {
        try
        {
            if (Common.MainForm is { IsDisposed: false } form)
            {
                await form.InvokeAsync(write).ConfigureAwait(false);
            }
        }
        catch (Exception error)
        {
            Logger.Log(error);
        }
        finally
        {
            resource?.Dispose();
        }
    }

    private static Task SetClipboardData(Stream data, long expectedRevision)
    {
        string text = DecodeText(data);
        return PostClipboardWrite(() =>
        {
            if (Revision == expectedRevision)
            {
                LastClipboardEventTime = Common.GetTick();
                ApplyTextFormats(text);
            }
        });
    }

    private static void ApplyTextFormats(string st)
    {
        int textTypeCount = 0;
        string[] texts = st.Split(new string[] { TEXT_TYPE_SEP }, StringSplitOptions.RemoveEmptyEntries);
        string tmp;
        DataObject data1 = new();

        foreach (string txt in texts)
        {
            if (string.IsNullOrEmpty(txt.Trim(NullSeparator)))
            {
                continue;
            }

            tmp = txt.Length >= 3 ? txt[3..] : string.Empty;

            if (txt.StartsWith("RTF", StringComparison.CurrentCultureIgnoreCase))
            {
                Logger.LogDebug(((double)tmp.Length / 1024).ToString("0.00", CultureInfo.InvariantCulture) + "KB of RTF <-");
                data1.SetData(DataFormats.Rtf, tmp);
            }
            else if (txt.StartsWith("HTM", StringComparison.CurrentCultureIgnoreCase))
            {
                Logger.LogDebug(((double)tmp.Length / 1024).ToString("0.00", CultureInfo.InvariantCulture) + "KB of HTM <-");
                data1.SetData(DataFormats.Html, tmp);
            }
            else if (txt.StartsWith("TXT", StringComparison.CurrentCultureIgnoreCase))
            {
                Logger.LogDebug(((double)tmp.Length / 1024).ToString("0.00", CultureInfo.InvariantCulture) + "KB of TXT <-");
                data1.SetData(DataFormats.UnicodeText, tmp);
            }
            else
            {
                if (textTypeCount == 0)
                {
                    Logger.LogDebug(((double)txt.Length / 1024).ToString("0.00", CultureInfo.InvariantCulture) + "KB of UNI <-");
                    data1.SetData(DataFormats.UnicodeText, txt);
                }

                Logger.Log("Invalid clipboard format received!");
            }

            textTypeCount++;
        }

        if (textTypeCount > 0)
        {
            Clipboard.SetDataObject(data1);
        }
    }

    private static void SetFileDropList(StringCollection filePaths, long expectedRevision)
    {
        Common.DoSomethingInUIThread(() =>
        {
            if (Revision != expectedRevision)
            {
                return;
            }

            try
            {
                _ = IpcChannelHelper.Retry(
                    nameof(SystemClipboard.SetFileDropList),
                    () =>
                    {
                        SystemClipboard.SetFileDropList(filePaths);
                        return true;
                    },
                    (log) => Logger.TelemetryLogTrace(
                        log,
                        SeverityLevel.Information),
                    () => Clipboard.LastClipboardEventTime = Common.GetTick());
            }
            catch (ExternalException e)
            {
                Logger.Log(e);
            }
            catch (ThreadStateException e)
            {
                Logger.Log(e);
            }
            catch (ArgumentNullException e)
            {
                Logger.Log(e);
            }
            catch (ArgumentException e)
            {
                Logger.Log(e);
            }
        });
    }

    private static Task SetImage(Stream data, long expectedRevision)
    {
        data.Position = 0;
        Bitmap image;
        using (Image decoded = Image.FromStream(data))
        {
            image = new Bitmap(decoded);
        }

        return PostClipboardWrite(() =>
        {
            if (Revision != expectedRevision)
            {
                return;
            }

            try
            {
                _ = IpcChannelHelper.Retry(
                    nameof(SystemClipboard.SetImage),
                    () =>
                {
                    SystemClipboard.SetImage(image);
                    return true;
                },
                    (log) => Logger.TelemetryLogTrace(log, SeverityLevel.Information),
                    () => Clipboard.LastClipboardEventTime = Common.GetTick());
            }
            catch (ExternalException e)
            {
                Logger.Log(e);
            }
            catch (ThreadStateException e)
            {
                Logger.Log(e);
            }
            catch (ArgumentNullException e)
            {
                Logger.Log(e);
            }
        }, image);
    }

    internal static void SetText(string text)
    {
        Common.DoSomethingInUIThread(() =>
        {
            try
            {
                _ = IpcChannelHelper.Retry(
                    nameof(SystemClipboard.SetText),
                    () =>
                {
                    SystemClipboard.SetText(text);
                    return true;
                },
                    (log) => Logger.TelemetryLogTrace(log, SeverityLevel.Information),
                    () => Clipboard.LastClipboardEventTime = Common.GetTick());
            }
            catch (ExternalException e)
            {
                Logger.Log(e);
            }
            catch (ThreadStateException e)
            {
                Logger.Log(e);
            }
            catch (ArgumentNullException e)
            {
                Logger.Log(e);
            }
        });
    }

    private static void SetDataObject(DataObject dataObject)
    {
        Common.DoSomethingInUIThread(() =>
        {
            try
            {
                SystemClipboard.SetDataObject(dataObject, true, 10, 200);
            }
            catch (ExternalException e)
            {
                string dataFormats = string.Join(",", dataObject.GetFormats());
                Logger.Log($"{e.Message}: {dataFormats}");
            }
            catch (ThreadStateException e)
            {
                Logger.Log(e);
            }
            catch (ArgumentNullException e)
            {
                Logger.Log(e);
            }
        });
    }
}
