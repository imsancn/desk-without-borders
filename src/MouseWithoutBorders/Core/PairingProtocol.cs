// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders.Core;

internal enum PairingOutcome
{
    Success,
    Rejected,
    Timeout,
    Busy,
    Unavailable,
    SameMachineName,
    Canceled,
    ConnectionFailed,
    ProtocolError,
}

internal enum PairingUserDecision
{
    Accept,
    Reject,
    Timeout,
    RemoteCanceled,
}

internal sealed class PairingEndpointInfo
{
    public string MachineName { get; init; } = string.Empty;

    public uint MachineId { get; init; }

    public bool HasExistingPeers { get; init; }

    public string CurrentKey { get; init; } = string.Empty;

    public string[] CurrentMatrix { get; init; } = Array.Empty<string>();
}

internal sealed class PairingChallengeInfo
{
    public string PeerMachineName { get; init; } = string.Empty;

    public uint PeerMachineId { get; init; }

    public IPAddress PeerIp { get; init; }

    public string VerificationCode { get; init; } = string.Empty;

    public bool PeerHasExistingPeers { get; init; }

    public bool WillAdoptPeerKey { get; init; }
}

internal sealed class PairingResult
{
    public PairingOutcome Outcome { get; init; }

    public string ErrorMessage { get; init; } = string.Empty;

    public string PeerMachineName { get; init; } = string.Empty;

    public uint PeerMachineId { get; init; }

    public IPAddress PeerIp { get; init; }

    public string SharedKey { get; init; } = string.Empty;

    public string[] MergedMatrix { get; init; } = Array.Empty<string>();

    public bool AdoptedPeerKey { get; init; }
}

internal static class PairingProtocol
{
    internal static readonly byte[] MagicBytes = "DWBP"u8.ToArray();
    internal const byte ProtocolVersion = 1;
    private const int MaxPlaintextHelloSize = 8192;
    private const int MaxEncryptedPayloadSize = 16 * 1024;
    private const int KeySize = 32;
    private const int TagSize = 16;
    private const int NonceSize = 12;
    private const int SasBytesSize = 4;
    private const int HandshakeTimeoutMs = 15000;
    private const int DecisionTimeoutMs = 70000;
    private const int CommitTimeoutMs = 15000;

    private static readonly byte[] TranscriptPrefix = "DWBP-v1"u8.ToArray();
    private static readonly byte[] HkdfInfo = "DWB-PAIRING-V1"u8.ToArray();

    private sealed class ClientHelloDto
    {
        public string PublicKey { get; set; } = string.Empty;

        public string Nonce { get; set; } = string.Empty;

        public string MachineName { get; set; } = string.Empty;

        public uint MachineId { get; set; }

        public bool HasExistingPeers { get; set; }
    }

    private sealed class ServerHelloDto
    {
        public string Status { get; set; } = "Ok";

        public string Message { get; set; } = string.Empty;

        public string PublicKey { get; set; } = string.Empty;

        public string Nonce { get; set; } = string.Empty;

        public string MachineName { get; set; } = string.Empty;

        public uint MachineId { get; set; }

        public bool HasExistingPeers { get; set; }
    }

    private sealed class PairingDecisionDto
    {
        public bool Accepted { get; set; }

        public string Reason { get; set; } = string.Empty;

        public bool UseInitiatorKey { get; set; }

        public string PairingKey { get; set; } = string.Empty;

        public string[] MachineMatrix { get; set; }
    }

    private sealed class PairingCommitDto
    {
        public bool Confirmed { get; set; }

        public string PairingKey { get; set; } = string.Empty;

        public string[] MachineMatrix { get; set; }
    }

    private sealed class PairingAckDto
    {
        public bool Ok { get; set; }

        public string Message { get; set; } = string.Empty;
    }

    internal static string[] MergePeerIntoMatrix(string[] baseMatrix, string localName, string peerName)
    {
        const int maxMachine = MachineStuff.MAX_MACHINE;
        string trimmedLocal = (localName ?? string.Empty).Trim();
        string trimmedPeer = (peerName ?? string.Empty).Trim();

        var ordered = new List<string>(maxMachine);

        void AddUnique(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            string trimmed = name.Trim();
            if (!ordered.Any(item => item.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                ordered.Add(trimmed);
            }
        }

        if (baseMatrix != null)
        {
            foreach (var entry in baseMatrix)
            {
                AddUnique(entry);
            }
        }

        AddUnique(trimmedLocal);

        if (!string.IsNullOrWhiteSpace(trimmedPeer) &&
            !ordered.Any(item => item.Equals(trimmedPeer, StringComparison.OrdinalIgnoreCase)))
        {
            if (ordered.Count < maxMachine)
            {
                ordered.Add(trimmedPeer);
            }
            else
            {
                int replaceIndex = -1;
                for (int i = ordered.Count - 1; i >= 0; i--)
                {
                    if (!ordered[i].Equals(trimmedLocal, StringComparison.OrdinalIgnoreCase))
                    {
                        replaceIndex = i;
                        break;
                    }
                }

                if (replaceIndex >= 0)
                {
                    ordered[replaceIndex] = trimmedPeer;
                }
            }
        }

        var result = new string[maxMachine];
        Array.Fill(result, string.Empty);
        for (int i = 0; i < Math.Min(ordered.Count, maxMachine); i++)
        {
            result[i] = ordered[i];
        }

        return result;
    }

    internal static async Task<PairingResult> RunInitiatorAsync(
        Stream stream,
        IPAddress remoteIp,
        PairingEndpointInfo localInfo,
        Action<PairingChallengeInfo> onChallengeReady,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(localInfo);

        byte[] localNonce = RandomNumberGenerator.GetBytes(16);
        using var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        byte[] localPubKey = ecdh.ExportSubjectPublicKeyInfo();

        byte[] derived = new byte[(KeySize * 2) + SasBytesSize];
        PairingCipher cipher = null;
        try
        {
            // Write magic + version + client hello.
            var header = new byte[MagicBytes.Length + 1];
            MagicBytes.CopyTo(header, 0);
            header[MagicBytes.Length] = ProtocolVersion;
            await WriteWithTimeoutAsync(stream, header, HandshakeTimeoutMs, cancellationToken).ConfigureAwait(false);

            var clientHello = new ClientHelloDto
            {
                PublicKey = Convert.ToBase64String(localPubKey),
                Nonce = Convert.ToBase64String(localNonce),
                MachineName = (localInfo.MachineName ?? string.Empty).Trim(),
                MachineId = localInfo.MachineId,
                HasExistingPeers = localInfo.HasExistingPeers,
            };
            byte[] clientHelloBytes = JsonSerializer.SerializeToUtf8Bytes(clientHello);
            await WritePlainFrameAsync(stream, clientHelloBytes, HandshakeTimeoutMs, cancellationToken).ConfigureAwait(false);

            // Read server hello.
            byte[] serverHelloBytes = await ReadPlainFrameAsync(stream, HandshakeTimeoutMs, cancellationToken).ConfigureAwait(false);
            var serverHello = JsonSerializer.Deserialize<ServerHelloDto>(serverHelloBytes);
            if (serverHello == null)
            {
                return Failure(PairingOutcome.ProtocolError, Loc.T("对方返回的配对响应无效。", "Invalid pairing response received from peer."));
            }

            if (!string.Equals(serverHello.Status, "Ok", StringComparison.Ordinal))
            {
                return serverHello.Status switch
                {
                    "Busy" => Failure(PairingOutcome.Busy, Loc.T("对方正在处理另一条配对请求，请稍后再试。", "The peer is handling another pairing request. Please try again shortly.")),
                    "Unavailable" => Failure(PairingOutcome.Unavailable, Loc.T("对方当前处于锁屏或不可用状态，请在对方登录后重试。", "The peer is locked or unavailable. Sign in on the peer and try again.")),
                    "SameMachineName" => Failure(PairingOutcome.SameMachineName, Loc.T("不能与本机名称相同的电脑配对，请修改其中一台电脑名称或确认 IP 地址。", "Cannot pair with a computer that has the same name. Rename one PC or verify the IP address.")),
                    "UnsupportedVersion" => Failure(PairingOutcome.ProtocolError, Loc.T("配对协议版本不兼容，请将两台电脑更新到同一版本的桌无界。", "Incompatible pairing protocol version. Update DWB to the same version on both PCs.")),
                    "BadRequest" => Failure(PairingOutcome.ProtocolError, Loc.T("配对请求参数无效。", "Invalid pairing request parameters.")),
                    _ => Failure(PairingOutcome.ProtocolError, string.IsNullOrWhiteSpace(serverHello.Message) ? Loc.T("对方拒绝处理配对请求。", "The peer declined to process the pairing request.") : serverHello.Message),
                };
            }

            if (string.IsNullOrWhiteSpace(serverHello.PublicKey) ||
                string.IsNullOrWhiteSpace(serverHello.Nonce) ||
                string.IsNullOrWhiteSpace(serverHello.MachineName) ||
                serverHello.MachineId == 0)
            {
                return Failure(PairingOutcome.ProtocolError, Loc.T("对方返回的配对参数不完整。", "Incomplete pairing parameters received from peer."));
            }

            string peerName = serverHello.MachineName.Trim();
            if (peerName.Equals((localInfo.MachineName ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Failure(PairingOutcome.SameMachineName, Loc.T("不能与本机（相同电脑名称）配对，请确认输入的 IP 地址。", "Cannot pair with this PC (same machine name). Verify the IP address."));
            }

            byte[] peerPubKeyBytes = Convert.FromBase64String(serverHello.PublicKey);
            using var peerEcdh = ECDiffieHellman.Create();
            peerEcdh.ImportSubjectPublicKeyInfo(peerPubKeyBytes, out int readBytes);
            if (readBytes != peerPubKeyBytes.Length)
            {
                return Failure(PairingOutcome.ProtocolError, Loc.T("对方公钥格式无效。", "Invalid public key format from peer."));
            }

            DeriveSessionSecrets(ecdh, peerEcdh, clientHelloBytes, serverHelloBytes, derived, out string verificationCode);

            cipher = new PairingCipher(
                stream,
                sendKey: derived.AsSpan(0, KeySize),
                receiveKey: derived.AsSpan(KeySize, KeySize));

            bool useInitiatorKey = localInfo.HasExistingPeers && !serverHello.HasExistingPeers;
            var challenge = new PairingChallengeInfo
            {
                PeerMachineName = peerName,
                PeerMachineId = serverHello.MachineId,
                PeerIp = remoteIp,
                VerificationCode = verificationCode,
                PeerHasExistingPeers = serverHello.HasExistingPeers,
                WillAdoptPeerKey = !useInitiatorKey,
            };
            onChallengeReady?.Invoke(challenge);

            // Wait for responder decision.
            byte[] decisionBytes = await cipher.ReadEncryptedFrameAsync(DecisionTimeoutMs, cancellationToken).ConfigureAwait(false);
            var decision = JsonSerializer.Deserialize<PairingDecisionDto>(decisionBytes);
            if (decision == null)
            {
                return Failure(PairingOutcome.ProtocolError, Loc.T("对方返回的确认结果无效。", "Invalid confirmation received from peer."));
            }

            if (!decision.Accepted)
            {
                if (string.Equals(decision.Reason, "Timeout", StringComparison.OrdinalIgnoreCase))
                {
                    return Failure(PairingOutcome.Timeout, Loc.T("等待对方确认超时，请重新发起配对。", "Timed out waiting for peer confirmation. Please try again."));
                }

                return Failure(PairingOutcome.Rejected, Loc.T("对方已拒绝此次配对请求。", "The peer rejected the pairing request."));
            }

            string finalKey;
            string[] finalMatrix;
            bool adoptedPeerKey;
            PairingCommitDto commit;

            if (decision.UseInitiatorKey)
            {
                if (string.IsNullOrWhiteSpace(localInfo.CurrentKey) || !Encryption.IsKeyValid(localInfo.CurrentKey, out _))
                {
                    return Failure(PairingOutcome.ProtocolError, Loc.T("本机当前安全密钥无效，无法完成配对。", "This PC's current security key is invalid; cannot complete pairing."));
                }

                finalKey = localInfo.CurrentKey;
                finalMatrix = MergePeerIntoMatrix(localInfo.CurrentMatrix, localInfo.MachineName, peerName);
                adoptedPeerKey = false;
                commit = new PairingCommitDto
                {
                    Confirmed = true,
                    PairingKey = finalKey,
                    MachineMatrix = finalMatrix,
                };
            }
            else
            {
                if (string.IsNullOrWhiteSpace(decision.PairingKey) || !Encryption.IsKeyValid(decision.PairingKey, out _))
                {
                    return Failure(PairingOutcome.ProtocolError, Loc.T("对方提供的安全密钥无效。", "The security key provided by the peer is invalid."));
                }

                finalKey = decision.PairingKey;
                finalMatrix = MergePeerIntoMatrix(decision.MachineMatrix, peerName, localInfo.MachineName);
                adoptedPeerKey = true;
                commit = new PairingCommitDto
                {
                    Confirmed = true,
                };
            }

            byte[] commitBytes = JsonSerializer.SerializeToUtf8Bytes(commit);
            await cipher.WriteEncryptedFrameAsync(commitBytes, CommitTimeoutMs, cancellationToken).ConfigureAwait(false);

            byte[] ackBytes = await cipher.ReadEncryptedFrameAsync(CommitTimeoutMs, cancellationToken).ConfigureAwait(false);
            var ack = JsonSerializer.Deserialize<PairingAckDto>(ackBytes);
            if (ack == null || !ack.Ok)
            {
                return Failure(PairingOutcome.ProtocolError, string.IsNullOrWhiteSpace(ack?.Message) ? Loc.T("对方未能完成配对确认。", "The peer failed to complete pairing confirmation.") : ack.Message);
            }

            return new PairingResult
            {
                Outcome = PairingOutcome.Success,
                PeerMachineName = peerName,
                PeerMachineId = serverHello.MachineId,
                PeerIp = remoteIp,
                SharedKey = finalKey,
                MergedMatrix = finalMatrix,
                AdoptedPeerKey = adoptedPeerKey,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Failure(PairingOutcome.Canceled, Loc.T("已取消配对请求。", "Pairing request canceled."));
        }
        catch (OperationCanceledException)
        {
            return Failure(PairingOutcome.Timeout, Loc.T("配对超时，请重试。", "Pairing timed out. Please try again."));
        }
        catch (AuthenticationTagMismatchException)
        {
            return Failure(PairingOutcome.ProtocolError, Loc.T("配对加密校验失败，请重试。", "Pairing encryption verification failed. Please try again."));
        }
        catch (Exception ex) when (ex is IOException or SocketException or FormatException or JsonException or CryptographicException)
        {
            return Failure(PairingOutcome.ConnectionFailed, Loc.F("配对连接中断：{0}", "Pairing connection interrupted: {0}", ex.Message));
        }
        finally
        {
            cipher?.Dispose();
            CryptographicOperations.ZeroMemory(derived);
            CryptographicOperations.ZeroMemory(localNonce);
        }
    }

    internal static async Task<PairingResult> RunResponderAsync(
        Socket socket,
        PairingEndpointInfo localInfo,
        Func<PairingChallengeInfo, CancellationToken, Task<PairingUserDecision>> confirmCallback,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(socket);
        ArgumentNullException.ThrowIfNull(localInfo);
        ArgumentNullException.ThrowIfNull(confirmCallback);

        var rawRemoteIp = (socket.RemoteEndPoint as IPEndPoint)?.Address;
        var remoteIp = rawRemoteIp != null && rawRemoteIp.IsIPv4MappedToIPv6 ? rawRemoteIp.MapToIPv4() : rawRemoteIp;
        using var stream = new NetworkStream(socket, ownsSocket: false);

        byte[] localNonce = RandomNumberGenerator.GetBytes(16);
        using var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        byte[] localPubKey = ecdh.ExportSubjectPublicKeyInfo();

        byte[] derived = new byte[(KeySize * 2) + SasBytesSize];
        PairingCipher cipher = null;
        try
        {
            // Read 1-byte version (4-byte magic was already consumed by SocketStuff.AddSocket).
            var versionBuf = new byte[1];
            await ReadExactWithTimeoutAsync(stream, versionBuf, HandshakeTimeoutMs, cancellationToken).ConfigureAwait(false);
            if (versionBuf[0] != ProtocolVersion)
            {
                await SendErrorServerHelloAsync(stream, "UnsupportedVersion", Loc.T("配对协议版本不兼容，请将两台电脑更新到同一版本的桌无界。", "Incompatible pairing protocol version. Update DWB to the same version on both PCs."), cancellationToken).ConfigureAwait(false);
                return Failure(PairingOutcome.ProtocolError, Loc.T("配对协议版本不兼容。", "Incompatible pairing protocol version."));
            }

            byte[] clientHelloBytes = await ReadPlainFrameAsync(stream, HandshakeTimeoutMs, cancellationToken).ConfigureAwait(false);
            var clientHello = JsonSerializer.Deserialize<ClientHelloDto>(clientHelloBytes);
            if (clientHello == null ||
                string.IsNullOrWhiteSpace(clientHello.PublicKey) ||
                string.IsNullOrWhiteSpace(clientHello.Nonce) ||
                string.IsNullOrWhiteSpace(clientHello.MachineName) ||
                clientHello.MachineId == 0)
            {
                await SendErrorServerHelloAsync(stream, "BadRequest", Loc.T("配对请求参数无效。", "Invalid pairing request parameters."), cancellationToken).ConfigureAwait(false);
                return Failure(PairingOutcome.ProtocolError, Loc.T("配对请求参数无效。", "Invalid pairing request parameters."));
            }

            string peerName = clientHello.MachineName.Trim();
            if (peerName.Equals((localInfo.MachineName ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
            {
                await SendErrorServerHelloAsync(stream, "SameMachineName", Loc.T("不能与相同电脑名称的设备配对。", "Cannot pair with a device that has the same name."), cancellationToken).ConfigureAwait(false);
                return Failure(PairingOutcome.SameMachineName, Loc.T("不能与相同电脑名称的设备配对。", "Cannot pair with a device that has the same name."));
            }

            byte[] peerPubKeyBytes = Convert.FromBase64String(clientHello.PublicKey);
            using var peerEcdh = ECDiffieHellman.Create();
            peerEcdh.ImportSubjectPublicKeyInfo(peerPubKeyBytes, out int readBytes);
            if (readBytes != peerPubKeyBytes.Length)
            {
                await SendErrorServerHelloAsync(stream, "BadRequest", Loc.T("客户端公钥格式无效。", "Invalid client public key format."), cancellationToken).ConfigureAwait(false);
                return Failure(PairingOutcome.ProtocolError, Loc.T("客户端公钥格式无效。", "Invalid client public key format."));
            }

            var serverHello = new ServerHelloDto
            {
                Status = "Ok",
                PublicKey = Convert.ToBase64String(localPubKey),
                Nonce = Convert.ToBase64String(localNonce),
                MachineName = (localInfo.MachineName ?? string.Empty).Trim(),
                MachineId = localInfo.MachineId,
                HasExistingPeers = localInfo.HasExistingPeers,
            };
            byte[] serverHelloBytes = JsonSerializer.SerializeToUtf8Bytes(serverHello);
            await WritePlainFrameAsync(stream, serverHelloBytes, HandshakeTimeoutMs, cancellationToken).ConfigureAwait(false);

            DeriveSessionSecrets(ecdh, peerEcdh, clientHelloBytes, serverHelloBytes, derived, out string verificationCode);

            cipher = new PairingCipher(
                stream,
                sendKey: derived.AsSpan(KeySize, KeySize),
                receiveKey: derived.AsSpan(0, KeySize));

            bool useInitiatorKey = clientHello.HasExistingPeers && !localInfo.HasExistingPeers;
            var challenge = new PairingChallengeInfo
            {
                PeerMachineName = peerName,
                PeerMachineId = clientHello.MachineId,
                PeerIp = remoteIp,
                VerificationCode = verificationCode,
                PeerHasExistingPeers = clientHello.HasExistingPeers,
                WillAdoptPeerKey = useInitiatorKey,
            };

            PairingUserDecision userDecision;
            using (var promptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            using (var monitorStopCts = new CancellationTokenSource())
            {
                var disconnectMonitor = Task.Run(async () =>
                {
                    try
                    {
                        while (!monitorStopCts.IsCancellationRequested && !promptCts.IsCancellationRequested)
                        {
                            if (socket.Poll(100_000, SelectMode.SelectRead) && socket.Available == 0)
                            {
                                promptCts.Cancel();
                                return;
                            }

                            await Task.Delay(50, monitorStopCts.Token).ConfigureAwait(false);
                        }
                    }
                    catch
                    {
                        // Ignore monitor teardown or socket errors; main flow handles them.
                    }
                });

                try
                {
                    userDecision = await confirmCallback(challenge, promptCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    userDecision = PairingUserDecision.RemoteCanceled;
                }
                finally
                {
                    monitorStopCts.Cancel();
                    try
                    {
                        await disconnectMonitor.ConfigureAwait(false);
                    }
                    catch
                    {
                        // Ignored.
                    }
                }
            }

            if (userDecision == PairingUserDecision.RemoteCanceled)
            {
                return Failure(PairingOutcome.Canceled, Loc.T("对方已取消配对请求。", "The peer canceled the pairing request."));
            }

            if (userDecision != PairingUserDecision.Accept)
            {
                var rejectDecision = new PairingDecisionDto
                {
                    Accepted = false,
                    Reason = userDecision == PairingUserDecision.Timeout ? "Timeout" : "Rejected",
                };
                try
                {
                    await cipher.WriteEncryptedFrameAsync(
                        JsonSerializer.SerializeToUtf8Bytes(rejectDecision),
                        CommitTimeoutMs,
                        cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    // Peer may already have disconnected.
                }

                return userDecision == PairingUserDecision.Timeout
                    ? Failure(PairingOutcome.Timeout, Loc.T("配对请求已超时。", "Pairing request timed out."))
                    : Failure(PairingOutcome.Rejected, Loc.T("已拒绝配对请求。", "Pairing request rejected."));
            }

            string finalKey;
            string[] finalMatrix;
            bool adoptedPeerKey;
            PairingDecisionDto acceptDecision;

            if (useInitiatorKey)
            {
                acceptDecision = new PairingDecisionDto
                {
                    Accepted = true,
                    UseInitiatorKey = true,
                };
            }
            else
            {
                if (string.IsNullOrWhiteSpace(localInfo.CurrentKey) || !Encryption.IsKeyValid(localInfo.CurrentKey, out _))
                {
                    return Failure(PairingOutcome.ProtocolError, Loc.T("本机安全密钥无效，无法完成配对。", "This PC's security key is invalid; cannot complete pairing."));
                }

                finalKey = localInfo.CurrentKey;
                finalMatrix = MergePeerIntoMatrix(localInfo.CurrentMatrix, localInfo.MachineName, peerName);
                acceptDecision = new PairingDecisionDto
                {
                    Accepted = true,
                    UseInitiatorKey = false,
                    PairingKey = finalKey,
                    MachineMatrix = finalMatrix,
                };
            }

            await cipher.WriteEncryptedFrameAsync(
                JsonSerializer.SerializeToUtf8Bytes(acceptDecision),
                CommitTimeoutMs,
                cancellationToken).ConfigureAwait(false);

            byte[] commitBytes = await cipher.ReadEncryptedFrameAsync(CommitTimeoutMs, cancellationToken).ConfigureAwait(false);
            var commit = JsonSerializer.Deserialize<PairingCommitDto>(commitBytes);
            if (commit == null || !commit.Confirmed)
            {
                return Failure(PairingOutcome.Canceled, Loc.T("对方未确认完成配对。", "The peer did not confirm pairing."));
            }

            if (useInitiatorKey)
            {
                if (string.IsNullOrWhiteSpace(commit.PairingKey) || !Encryption.IsKeyValid(commit.PairingKey, out _))
                {
                    await TrySendAckAsync(cipher, ok: false, Loc.T("提供的安全密钥无效。", "Invalid security key provided."), cancellationToken).ConfigureAwait(false);
                    return Failure(PairingOutcome.ProtocolError, Loc.T("对方提供的安全密钥无效。", "The security key provided by the peer is invalid."));
                }

                finalKey = commit.PairingKey;
                finalMatrix = MergePeerIntoMatrix(commit.MachineMatrix, peerName, localInfo.MachineName);
                adoptedPeerKey = true;
            }
            else
            {
                finalKey = acceptDecision.PairingKey;
                finalMatrix = acceptDecision.MachineMatrix;
                adoptedPeerKey = false;
            }

            await TrySendAckAsync(cipher, ok: true, string.Empty, cancellationToken).ConfigureAwait(false);

            return new PairingResult
            {
                Outcome = PairingOutcome.Success,
                PeerMachineName = peerName,
                PeerMachineId = clientHello.MachineId,
                PeerIp = remoteIp,
                SharedKey = finalKey,
                MergedMatrix = finalMatrix,
                AdoptedPeerKey = adoptedPeerKey,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Failure(PairingOutcome.Canceled, Loc.T("配对已取消。", "Pairing canceled."));
        }
        catch (OperationCanceledException)
        {
            return Failure(PairingOutcome.Timeout, Loc.T("配对超时。", "Pairing timed out."));
        }
        catch (AuthenticationTagMismatchException)
        {
            return Failure(PairingOutcome.ProtocolError, Loc.T("配对加密校验失败。", "Pairing encryption verification failed."));
        }
        catch (Exception ex) when (ex is IOException or SocketException or FormatException or JsonException or CryptographicException)
        {
            return Failure(PairingOutcome.ConnectionFailed, Loc.F("配对连接异常：{0}", "Pairing connection error: {0}", ex.Message));
        }
        finally
        {
            cipher?.Dispose();
            CryptographicOperations.ZeroMemory(derived);
            CryptographicOperations.ZeroMemory(localNonce);
        }
    }

    internal static async Task SendImmediateRejectAsync(Socket socket, string status, string message, CancellationToken cancellationToken)
    {
        try
        {
            using var stream = new NetworkStream(socket, ownsSocket: false);
            var versionBuf = new byte[1];
            await ReadExactWithTimeoutAsync(stream, versionBuf, 3000, cancellationToken).ConfigureAwait(false);
            if (versionBuf[0] == ProtocolVersion)
            {
                _ = await ReadPlainFrameAsync(stream, 3000, cancellationToken).ConfigureAwait(false);
            }

            await SendErrorServerHelloAsync(stream, status, message, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort rejection notice.
        }
    }

    private static async Task TrySendAckAsync(PairingCipher cipher, bool ok, string message, CancellationToken cancellationToken)
    {
        var ack = new PairingAckDto { Ok = ok, Message = message ?? string.Empty };
        await cipher.WriteEncryptedFrameAsync(
            JsonSerializer.SerializeToUtf8Bytes(ack),
            CommitTimeoutMs,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task SendErrorServerHelloAsync(Stream stream, string status, string message, CancellationToken cancellationToken)
    {
        var hello = new ServerHelloDto
        {
            Status = status,
            Message = message ?? string.Empty,
        };
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(hello);
        await WritePlainFrameAsync(stream, payload, 3000, cancellationToken).ConfigureAwait(false);
    }

    private static void DeriveSessionSecrets(
        ECDiffieHellman localEcdh,
        ECDiffieHellman peerEcdh,
        byte[] clientHelloBytes,
        byte[] serverHelloBytes,
        byte[] derivedOutput,
        out string verificationCode)
    {
        byte[] transcriptInput = new byte[TranscriptPrefix.Length + clientHelloBytes.Length + serverHelloBytes.Length];
        TranscriptPrefix.CopyTo(transcriptInput, 0);
        clientHelloBytes.CopyTo(transcriptInput, TranscriptPrefix.Length);
        serverHelloBytes.CopyTo(transcriptInput, TranscriptPrefix.Length + clientHelloBytes.Length);

        byte[] transcriptHash = SHA256.HashData(transcriptInput);
        byte[] rawShared = localEcdh.DeriveRawSecretAgreement(peerEcdh.PublicKey);
        try
        {
            HKDF.DeriveKey(HashAlgorithmName.SHA256, rawShared, derivedOutput, transcriptHash, HkdfInfo);
            uint sasVal = BinaryPrimitives.ReadUInt32BigEndian(derivedOutput.AsSpan(KeySize * 2, SasBytesSize)) % 1_000_000;
            verificationCode = $"{sasVal / 1000:D3} {sasVal % 1000:D3}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(rawShared);
            CryptographicOperations.ZeroMemory(transcriptHash);
            CryptographicOperations.ZeroMemory(transcriptInput);
        }
    }

    private static async Task WritePlainFrameAsync(Stream stream, byte[] payload, int timeoutMs, CancellationToken cancellationToken)
    {
        if (payload.Length == 0 || payload.Length > MaxPlaintextHelloSize)
        {
            throw new InvalidDataException("Invalid pairing hello size.");
        }

        byte[] frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(0, 4), (uint)payload.Length);
        payload.CopyTo(frame, 4);
        await WriteWithTimeoutAsync(stream, frame, timeoutMs, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<byte[]> ReadPlainFrameAsync(Stream stream, int timeoutMs, CancellationToken cancellationToken)
    {
        byte[] lenBuf = new byte[4];
        await ReadExactWithTimeoutAsync(stream, lenBuf, timeoutMs, cancellationToken).ConfigureAwait(false);
        uint len = BinaryPrimitives.ReadUInt32BigEndian(lenBuf);
        if (len == 0 || len > MaxPlaintextHelloSize)
        {
            throw new InvalidDataException("Invalid pairing hello length.");
        }

        byte[] payload = new byte[len];
        await ReadExactWithTimeoutAsync(stream, payload, timeoutMs, cancellationToken).ConfigureAwait(false);
        return payload;
    }

    private static async Task WriteWithTimeoutAsync(Stream stream, byte[] buffer, int timeoutMs, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeoutMs);
        await stream.WriteAsync(buffer.AsMemory(), cts.Token).ConfigureAwait(false);
        await stream.FlushAsync(cts.Token).ConfigureAwait(false);
    }

    private static async Task ReadExactWithTimeoutAsync(Stream stream, byte[] buffer, int timeoutMs, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeoutMs);
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset), cts.Token).ConfigureAwait(false);
            if (read <= 0)
            {
                throw new EndOfStreamException("Connection closed during pairing.");
            }

            offset += read;
        }
    }

    private static PairingResult Failure(PairingOutcome outcome, string message)
    {
        return new PairingResult
        {
            Outcome = outcome,
            ErrorMessage = message,
        };
    }

    private sealed class PairingCipher : IDisposable
    {
        private readonly Stream stream;
        private readonly AesGcm sendCipher;
        private readonly AesGcm receiveCipher;
        private uint sendSeq;
        private uint receiveSeq;

        internal PairingCipher(Stream stream, ReadOnlySpan<byte> sendKey, ReadOnlySpan<byte> receiveKey)
        {
            this.stream = stream;
            sendCipher = new AesGcm(sendKey, TagSize);
            receiveCipher = new AesGcm(receiveKey, TagSize);
        }

        internal async Task WriteEncryptedFrameAsync(byte[] plaintext, int timeoutMs, CancellationToken cancellationToken)
        {
            if (plaintext.Length > MaxEncryptedPayloadSize)
            {
                throw new InvalidDataException("Encrypted pairing frame exceeds maximum size.");
            }

            byte[] frame = new byte[4 + plaintext.Length + TagSize];
            BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(0, 4), (uint)plaintext.Length);
            Span<byte> nonce = stackalloc byte[NonceSize];
            WriteNonce(nonce, ref sendSeq);
            sendCipher.Encrypt(
                nonce,
                plaintext,
                frame.AsSpan(4, plaintext.Length),
                frame.AsSpan(4 + plaintext.Length, TagSize),
                frame.AsSpan(0, 4));
            await WriteWithTimeoutAsync(stream, frame, timeoutMs, cancellationToken).ConfigureAwait(false);
        }

        internal async Task<byte[]> ReadEncryptedFrameAsync(int timeoutMs, CancellationToken cancellationToken)
        {
            byte[] header = new byte[4];
            await ReadExactWithTimeoutAsync(stream, header, timeoutMs, cancellationToken).ConfigureAwait(false);
            uint len = BinaryPrimitives.ReadUInt32BigEndian(header);
            if (len > MaxEncryptedPayloadSize)
            {
                throw new InvalidDataException("Encrypted pairing frame length out of bounds.");
            }

            byte[] body = new byte[len + TagSize];
            await ReadExactWithTimeoutAsync(stream, body, timeoutMs, cancellationToken).ConfigureAwait(false);
            byte[] plaintext = new byte[len];
            Span<byte> nonce = stackalloc byte[NonceSize];
            WriteNonce(nonce, ref receiveSeq);
            receiveCipher.Decrypt(
                nonce,
                body.AsSpan(0, (int)len),
                body.AsSpan((int)len, TagSize),
                plaintext,
                header);
            return plaintext;
        }

        private static void WriteNonce(Span<byte> nonce, ref uint seq)
        {
            if (seq == uint.MaxValue)
            {
                throw new IOException("Pairing cipher sequence limit reached.");
            }

            nonce.Clear();
            BinaryPrimitives.WriteUInt32BigEndian(nonce[^sizeof(uint)..], seq++);
        }

        public void Dispose()
        {
            sendCipher.Dispose();
            receiveCipher.Dispose();
        }
    }
}
