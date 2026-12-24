// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders.Core;

internal static class PairingManager
{
    private const int ConnectTimeoutMs = 8000;
    private static int activeIncomingPairing;

    internal static void EnsureLocalKeyReady()
    {
        if (string.IsNullOrWhiteSpace(Encryption.MyKey) || !Encryption.IsKeyValid(Encryption.MyKey, out _))
        {
            var key = Encryption.CreateRandomKey();
            Setting.Values.PauseInstantSaving = true;
            try
            {
                Setting.Values.MyKey = key;
                Encryption.MyKey = key;
                Encryption.MagicNumber = Encryption.Get24BitHash(key);
                Encryption.GeneratedKey = true;
            }
            finally
            {
                Setting.Values.PauseInstantSaving = false;
            }

            Setting.Values.SaveSettings(synchronous: true);
        }
        else
        {
            Encryption.MagicNumber = Encryption.Get24BitHash(Encryption.MyKey);
            Encryption.GeneratedKey = true;
        }
    }

    internal static bool HasExistingPairedPeers()
    {
        if (Setting.Values.FirstRun)
        {
            return false;
        }

        if (Common.AtLeastOneSocketConnected())
        {
            return true;
        }

        string localName = (Common.MachineName ?? Environment.MachineName).Trim();
        var matrix = MachineStuff.MachineMatrix;
        return matrix != null && matrix.Any(m =>
            !string.IsNullOrWhiteSpace(m) &&
            !m.Trim().Equals(localName, StringComparison.OrdinalIgnoreCase));
    }

    internal static PairingEndpointInfo BuildLocalEndpointInfo()
    {
        EnsureLocalKeyReady();
        string localName = (Common.MachineName ?? Environment.MachineName).Trim();
        if (Common.MachineID is ID.NONE or ID.ALL)
        {
            Common.GetMachineName();
        }

        return new PairingEndpointInfo
        {
            MachineName = localName,
            MachineId = (uint)Common.MachineID,
            HasExistingPeers = HasExistingPairedPeers(),
            CurrentKey = Encryption.MyKey,
            CurrentMatrix = MachineStuff.MachineMatrix?.ToArray() ?? Array.Empty<string>(),
        };
    }

    internal static bool ValidateTargetHost(string input, out string normalizedHost, out string error)
    {
        normalizedHost = (input ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedHost))
        {
            error = Loc.T("请输入对方电脑的局域网 IP 地址或电脑名称。", "Please enter the peer computer's LAN IP address or name.");
            return false;
        }

        string localName = (Common.MachineName ?? Environment.MachineName).Trim();
        if (normalizedHost.Equals(localName, StringComparison.OrdinalIgnoreCase) ||
            normalizedHost.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            error = Loc.T("不能输入本机名称或 localhost，请输入另一台电脑的 IP 地址。", "Cannot use this PC's name or localhost. Enter another computer's IP address.");
            return false;
        }

        if (IPAddress.TryParse(normalizedHost, out IPAddress parsedIp))
        {
            if (SocketStuff.IsLocalAddress(parsedIp))
            {
                error = Loc.T("不能输入本机 IP 地址，请输入另一台电脑的局域网 IP。", "Cannot use this PC's IP address. Enter another computer's LAN IP.");
                return false;
            }
        }

        error = null;
        return true;
    }

    internal static void HandleIncomingPairingSocket(Socket socket, CancellationToken lifetime)
    {
        _ = Task.Run(async () =>
        {
            bool acquired = false;
            try
            {
                if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
                {
                    await PairingProtocol.SendImmediateRejectAsync(
                        socket,
                        "Unavailable",
                        Loc.T("对方当前处于锁屏或不可用桌面，请在登录后重试。", "The peer is locked or on an unavailable desktop. Sign in and try again."),
                        lifetime).ConfigureAwait(false);
                    return;
                }

                if (Interlocked.CompareExchange(ref activeIncomingPairing, 1, 0) != 0)
                {
                    await PairingProtocol.SendImmediateRejectAsync(
                        socket,
                        "Busy",
                        Loc.T("对方正在处理另一条配对请求，请稍后再试。", "The peer is handling another pairing request. Please try again shortly."),
                        lifetime).ConfigureAwait(false);
                    return;
                }

                acquired = true;
                var localInfo = BuildLocalEndpointInfo();

                var result = await PairingProtocol.RunResponderAsync(
                    socket,
                    localInfo,
                    FrmPairingConfirm.ShowAsync,
                    lifetime).ConfigureAwait(false);

                if (result.Outcome == PairingOutcome.Success)
                {
                    Logger.Log($"IP pairing succeeded (responder) with {Logger.MaskName(result.PeerMachineName)}.");
                    ApplyPairingResult(result, isInitiator: false);
                    NotifyResponderPaired(result.PeerMachineName);
                }
                else
                {
                    Logger.Log($"IP pairing ended (responder): {result.Outcome} - {result.ErrorMessage}");
                }
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
            finally
            {
                if (acquired)
                {
                    Interlocked.Exchange(ref activeIncomingPairing, 0);
                }

                socket.Dispose();
            }
        });
    }

    internal static async Task<PairingResult> StartOutgoingPairingAsync(
        string targetHost,
        Action<string> onStatus,
        Action<PairingChallengeInfo> onChallengeReady,
        CancellationToken cancellationToken)
    {
        if (!ValidateTargetHost(targetHost, out string normalizedHost, out string validationError))
        {
            return new PairingResult
            {
                Outcome = PairingOutcome.ProtocolError,
                ErrorMessage = validationError,
            };
        }

        IPAddress resolvedIp;
        if (IPAddress.TryParse(normalizedHost, out IPAddress parsedIp))
        {
            resolvedIp = SocketStuff.NormalizePeerAddress(parsedIp);
        }
        else
        {
            onStatus?.Invoke(Loc.F("正在解析「{0}」的地址...", "Resolving address for \"{0}\"...", normalizedHost));
            try
            {
                using var dnsCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                dnsCts.CancelAfter(ConnectTimeoutMs);
                var addresses = await Dns.GetHostAddressesAsync(normalizedHost, dnsCts.Token).ConfigureAwait(false);
                resolvedIp = addresses
                    .Select(SocketStuff.NormalizePeerAddress)
                    .FirstOrDefault(a => a != null && a.AddressFamily == AddressFamily.InterNetwork)
                    ?? addresses.Select(SocketStuff.NormalizePeerAddress).FirstOrDefault(a => a != null && a.AddressFamily == AddressFamily.InterNetworkV6);

                if (resolvedIp == null)
                {
                    return new PairingResult
                    {
                        Outcome = PairingOutcome.ConnectionFailed,
                        ErrorMessage = Loc.F("无法解析「{0}」的 IP 地址，请直接填写对方局域网 IP。", "Unable to resolve IP address for \"{0}\". Enter its LAN IP directly.", normalizedHost),
                    };
                }

                if (SocketStuff.IsLocalAddress(resolvedIp))
                {
                    return new PairingResult
                    {
                        Outcome = PairingOutcome.SameMachineName,
                        ErrorMessage = Loc.T("目标地址指向本机，请输入另一台电脑的局域网 IP。", "Target address resolves to this PC. Enter another computer's LAN IP."),
                    };
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return new PairingResult
                {
                    Outcome = PairingOutcome.Canceled,
                    ErrorMessage = Loc.T("已取消配对请求。", "Pairing request canceled."),
                };
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                return new PairingResult
                {
                    Outcome = PairingOutcome.ConnectionFailed,
                    ErrorMessage = Loc.F("无法解析「{0}」，请确认电脑名正确或直接输入局域网 IP。", "Unable to resolve \"{0}\". Verify the computer name or enter its LAN IP directly.", normalizedHost),
                };
            }
        }

        int port = Setting.Values.TcpPort + 1;
        onStatus?.Invoke(Loc.F("正在连接 {0}:{1}...", "Connecting to {0}:{1}...", resolvedIp, port));

        using var tcpClient = new TcpClient(AddressFamily.InterNetworkV6);
        tcpClient.Client.DualMode = true;

        try
        {
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(ConnectTimeoutMs);
            await tcpClient.ConnectAsync(resolvedIp, port, connectCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new PairingResult
            {
                Outcome = PairingOutcome.Canceled,
                ErrorMessage = Loc.T("已取消配对请求。", "Pairing request canceled."),
            };
        }
        catch (OperationCanceledException)
        {
            return new PairingResult
            {
                Outcome = PairingOutcome.ConnectionFailed,
                ErrorMessage = Loc.F(
                    "连接 {0}:{1} 超时。请确认对方已启动桌无界、两台电脑处于同一局域网，且防火墙已放行端口 {2}-{1}。",
                    "Timed out connecting to {0}:{1}. Make sure DWB is running on the peer, both PCs are on the same LAN, and firewall ports {2}-{1} are allowed.",
                    resolvedIp,
                    port,
                    port - 1),
            };
        }
        catch (SocketException ex)
        {
            return new PairingResult
            {
                Outcome = PairingOutcome.ConnectionFailed,
                ErrorMessage = Loc.F(
                    "无法连接到 {0}:{1}（{2}）。请确认对方已启动桌无界，且防火墙已放行端口 {3}-{1}。",
                    "Unable to connect to {0}:{1} ({2}). Make sure DWB is running on the peer and firewall ports {3}-{1} are allowed.",
                    resolvedIp,
                    port,
                    ex.SocketErrorCode,
                    port - 1),
            };
        }

        onStatus?.Invoke(Loc.T("已建立安全通道，正在交换配对验证码...", "Secure channel established. Exchanging verification code..."));
        var localInfo = BuildLocalEndpointInfo();
        using var stream = new NetworkStream(tcpClient.Client, ownsSocket: false);

        var result = await PairingProtocol.RunInitiatorAsync(
            stream,
            resolvedIp,
            localInfo,
            onChallengeReady,
            cancellationToken).ConfigureAwait(false);

        if (result.Outcome == PairingOutcome.Success)
        {
            Logger.Log($"IP pairing succeeded (initiator) with {Logger.MaskName(result.PeerMachineName)}.");
            ApplyPairingResult(result, isInitiator: true);
        }

        return result;
    }

    internal static void ApplyPairingResult(PairingResult result, bool isInitiator)
    {
        ArgumentNullException.ThrowIfNull(result);
        _ = isInitiator;

        string peerName = (result.PeerMachineName ?? string.Empty).Trim();
        string localName = (Common.MachineName ?? Environment.MachineName).Trim();
        string[] matrix = result.MergedMatrix != null && result.MergedMatrix.Length == MachineStuff.MAX_MACHINE
            ? result.MergedMatrix.Select(m => (m ?? string.Empty).Trim()).ToArray()
            : PairingProtocol.MergePeerIntoMatrix(MachineStuff.MachineMatrix, localName, peerName);

        Setting.Values.PauseInstantSaving = true;
        try
        {
            Encryption.MyKey = result.SharedKey;
            Encryption.MagicNumber = Encryption.Get24BitHash(result.SharedKey);
            Encryption.GeneratedKey = true;
            Setting.Values.MyKey = result.SharedKey;
            Setting.Values.FirstRun = false;

            if (!string.IsNullOrEmpty(peerName) && result.PeerIp != null)
            {
                SocketStuff.UpsertName2IpMapping(peerName, result.PeerIp, saveImmediately: false);
                SocketStuff.RecordPeerAddress(peerName, result.PeerIp);
            }

            MachineStuff.MachineMatrix = matrix;

            if (result.AdoptedPeerKey)
            {
                MachineStuff.MachinePool.Initialize(matrix);
                _ = MachineStuff.MachinePool.TryUpdateMachineID(localName, Common.MachineID, true);
            }
            else if (!string.IsNullOrEmpty(peerName))
            {
                _ = MachineStuff.MachinePool.LearnMachine(peerName);
            }

            MachineStuff.UpdateMachinePoolStringSetting();
            Setting.Values.Changed = true;
        }
        finally
        {
            Setting.Values.PauseInstantSaving = false;
        }

        Setting.Values.SaveSettings(synchronous: true);
        SocketStuff.ResetClientDiagnostics();
    }

    private static void NotifyResponderPaired(string peerName)
    {
        _ = Task.Run(() =>
        {
            try
            {
                InitAndCleanup.ReopenSocketDueToReadError = true;
                Common.ReopenSockets(true);
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        });

        Common.DoSomethingInUIThread(
            () =>
            {
                if (MachineStuff.Settings != null && !MachineStuff.Settings.IsDisposed)
                {
                    var currentPage = MachineStuff.Settings.GetCurrentPage();
                    if (currentPage is SetupPage1 or SetupPage2b)
                    {
                        MachineStuff.Settings.SetControlPage(new SetupPage4(isServer: true, peerName: peerName, isIpPairing: true));
                        return;
                    }
                }

                if (Common.MatrixForm != null && !Common.MatrixForm.IsDisposed)
                {
                    Common.MatrixForm.RefreshFromSettings();
                }

                Common.ShowToolTip(
                    Loc.F("已与电脑「{0}」完成配对！", "Paired with \"{0}\"!", peerName),
                    5000,
                    ToolTipIcon.Info,
                    showBalloonTip: true,
                    forceEvenIfHidingOldUI: true);
            },
            blocking: false);
    }

    internal static void ShowIpPairingDialog()
    {
        Common.DoSomethingInUIThread(
            () => MachineStuff.ShowSetupForm(reopenSockets: false, clearMatrix: false),
            blocking: false);
    }
}
