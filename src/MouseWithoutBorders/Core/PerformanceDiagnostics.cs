// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders.Core;

internal readonly record struct PerfHistoryPoint(double? RttMs, double SendMaxMs, int RxBacklogFrames, int TotalPktPerSec);

internal sealed class PeerMetricSnapshot
{
    internal string MachineName { get; init; } = string.Empty;

    internal string IpAddress { get; init; } = string.Empty;

    internal bool ClientConnected { get; init; }

    internal bool ServerConnected { get; init; }

    internal int ConnectionCount { get; init; }

    internal IReadOnlyList<(bool Client, TcpConnectionStats Stats)> TcpConnections { get; init; } = [];

    internal double? LastRttMs { get; init; }

    internal double? AvgRttMs { get; init; }

    internal double? MaxRttMs { get; init; }

    internal double? JitterMs { get; init; }

    internal bool UsingTcpRttFallback { get; init; }

    internal int PingTimeouts { get; init; }

    private readonly string _pingStatus;

    internal string PingStatus
    {
        get => _pingStatus ?? Loc.T("检测中", "Probing");
        init => _pingStatus = value;
    }

    internal int RxBacklogBytes { get; init; }

    internal int RxBacklogFrames { get; init; }

    internal int MaxRxBacklogBytes { get; init; }

    internal double SendMaxMs { get; init; }

    internal LatencySnapshot QueueLatency { get; init; }

    internal LatencySnapshot WriteLatency { get; init; }

    internal LatencySnapshot ReceiveLatency { get; init; }

    internal LatencySnapshot ReceiveBatchLatency { get; init; }

    internal long RelativeMoves { get; init; }

    internal long AbsoluteMoves { get; init; }

    internal long CoalescedMoves { get; init; }

    internal long BatchedMoves { get; init; }

    internal long MoveBatches { get; init; }

    internal long BatchFallbacks { get; init; }

    internal int SendBufferBytes { get; init; }

    internal int ReceiveBufferBytes { get; init; }

    internal string ChannelSummary => (ClientConnected, ServerConnected) switch
    {
        (true, true) => Loc.T("双向 C/S", "Duplex C/S"),
        (true, false) => Loc.T("出站 C", "Out C"),
        (false, true) => Loc.T("入站 S", "In S"),
        _ => Loc.T("离线", "Offline"),
    };
}

internal sealed class PerformanceSnapshot
{
    internal static readonly PerformanceSnapshot Empty = new();

    internal DateTime CapturedAtLocal { get; init; } = DateTime.Now;

    internal double? CurrentRttMs { get; init; }

    internal double? AvgRttMs { get; init; }

    internal double? MaxRttMs { get; init; }

    internal double? JitterMs { get; init; }

    internal bool UsingTcpRttFallback { get; init; }

    private readonly string _rttStatusText;

    internal string RttStatusText
    {
        get => _rttStatusText ?? Loc.T("等待连接", "Waiting");
        init => _rttStatusText = value;
    }

    internal int RxBacklogBytes { get; init; }

    internal int RxBacklogFrames { get; init; }

    internal int MaxRxBacklogBytes { get; init; }

    internal int MaxRxBacklogFrames => MaxRxBacklogBytes / PerformanceDiagnostics.WireFrameBytes;

    internal double SendQueueWaitMaxMs { get; init; }

    internal double SendAvgMs { get; init; }

    internal double SendMaxMs { get; init; }

    internal long SlowSend5ms { get; init; }

    internal long SlowSend20ms { get; init; }

    internal long SendErrors { get; init; }

    internal LatencySnapshot HookLatency { get; init; }

    internal LatencySnapshot RawLatency { get; init; }

    internal PollingRateSnapshot PollingRate { get; init; } = PollingRateSnapshot.Empty;

    internal double HookAvgMs { get; init; }

    internal double HookMaxMs { get; init; }

    internal bool UsingHookFallback { get; init; }

    internal bool UsingWinRtInjector { get; init; }

    internal int TxMousePerSec { get; init; }

    internal int TxKeyPerSec { get; init; }

    internal int TxTotalPerSec { get; init; }

    internal int RxMousePerSec { get; init; }

    internal int RxKeyPerSec { get; init; }

    internal int RxTotalPerSec { get; init; }

    internal int DupSkippedPerSec { get; init; }

    internal ulong InvalidPackages { get; init; }

    internal double WorkingSetMb { get; init; }

    internal int GcGen0 { get; init; }

    internal int GcGen1 { get; init; }

    internal int GcGen2 { get; init; }

    internal string ProcessPriority { get; init; } = "Normal";

    internal IReadOnlyList<PeerMetricSnapshot> Peers { get; init; } = Array.Empty<PeerMetricSnapshot>();

    internal IReadOnlyList<PerfHistoryPoint> History { get; init; } = Array.Empty<PerfHistoryPoint>();

    internal double IntervalSendMaxMs => History.Count == 0 ? 0 : History[^1].SendMaxMs;

    internal string FormatDiagnosticReport()
    {
        var sb = new StringBuilder(2048);
        void AppendLatency(string label, LatencySnapshot data)
        {
            if (data.Count > 0)
            {
                sb.AppendLine(Loc.F(
                    "    {0}  最近 {1} 次 | p50/p95/p99/峰值 {2:F3}/{3:F3}/{4:F3}/{5:F3} ms | >1 ms {6} 次",
                    "    {0}  last {1} | p50/p95/p99/max {2:F3}/{3:F3}/{4:F3}/{5:F3} ms | >1 ms {6}",
                    label, data.Count, data.P50, data.P95, data.P99, data.Max, data.OverOneMs));
            }
        }

        sb.AppendLine("========================================");
        sb.AppendLine(Loc.F("桌无界 性能诊断快照 ({0:yyyy-MM-dd HH:mm:ss})", "Desk without Borders Performance Snapshot ({0:yyyy-MM-dd HH:mm:ss})", CapturedAtLocal));
        sb.AppendLine("========================================");
        if (CurrentRttMs.HasValue)
        {
            string sourceTag = UsingTcpRttFallback ? Loc.T(" (TCP 估算)", " (TCP est.)") : string.Empty;
            sb.AppendLine(Loc.F(
                "网络延迟 (RTT): 当前 {0:F1} ms | 均值 {1:F1} ms | 峰值 {2:F1} ms | 抖动 {3:F1} ms{4}",
                "Latency (RTT):  cur {0:F1} ms | avg {1:F1} ms | peak {2:F1} ms | jitter {3:F1} ms{4}",
                CurrentRttMs.Value,
                AvgRttMs ?? CurrentRttMs.Value,
                MaxRttMs ?? CurrentRttMs.Value,
                JitterMs ?? 0,
                sourceTag));
        }
        else
        {
            sb.AppendLine(Loc.F("网络延迟 (RTT): {0}", "Latency (RTT):  {0}", RttStatusText));
        }

        sb.AppendLine(Loc.F(
            "接收堆积 (RX):  当前约 {0} 帧 ({1} B) | 峰值约 {2} 帧 ({3} B) | 发送排队峰值 {4:F2} ms",
            "RX Backlog:     cur ~{0} frames ({1} B) | peak ~{2} frames ({3} B) | TX queue wait peak {4:F2} ms",
            RxBacklogFrames,
            RxBacklogBytes,
            MaxRxBacklogFrames,
            MaxRxBacklogBytes,
            SendQueueWaitMaxMs));
        if (History.Count > 0)
        {
            sb.AppendLine(Loc.F(
                "最近 {0} 次采样  接收堆积峰值约 {1} 帧 | 发送峰值 {2:F2} ms | 本次采样发送峰值 {3:F2} ms",
                "Last {0} samples  RX peak ~{1} frames | TX peak {2:F2} ms | latest TX peak {3:F2} ms",
                History.Count, History.Max(p => p.RxBacklogFrames), History.Max(p => p.SendMaxMs), IntervalSendMaxMs));
        }

        sb.AppendLine(Loc.F(
            "发送耗时 (TX):  均值 {0:F2} ms | 峰值 {1:F2} ms | 慢包>=5ms: {2} | >=20ms: {3} | 发送错误: {4}",
            "TX Latency:     avg {0:F2} ms | peak {1:F2} ms | slow>=5ms: {2} | >=20ms: {3} | errors: {4}",
            SendAvgMs,
            SendMaxMs,
            SlowSend5ms,
            SlowSend20ms,
            SendErrors));
        sb.AppendLine(Loc.F(
            "输入钩子:       均值 {0:F2} ms | 峰值 {1:F2} ms | 状态: {2} | 注入: {3}",
            "Input Hook:     avg {0:F2} ms | peak {1:F2} ms | mode: {2} | inject: {3}",
            HookAvgMs,
            HookMaxMs,
            UsingHookFallback ? Loc.T("钩子回退", "Hook Fallback") : Loc.T("Raw Input 正常", "Raw Input OK"),
            UsingWinRtInjector ? "WinRT" : "SendInput"));
        AppendLatency(Loc.T("低级鼠标钩子", "Low-level mouse hook"), HookLatency);
        AppendLatency("Raw Input", RawLatency);
        if (PollingRate is { ReadingCount: > 0 } pr)
        {
            sb.AppendLine(Loc.F(
                "鼠标回报率:     实时 {0:F0} Hz | 识别档位 {1} Hz | ±10%内 {2:F0}% | 均值 {3:F0} Hz | 峰值 {4:F0} Hz ({5} 次读数)",
                "Polling Rate:   live {0:F0} Hz | tier {1} Hz | within ±10% {2:F0}% | avg {3:F0} Hz | peak {4:F0} Hz ({5} readings)",
                pr.CurrentHz ?? 0,
                pr.NominalTierHz ?? 0,
                pr.WithinTenPercentRatio * 100.0,
                pr.AverageHz ?? 0,
                pr.PeakHz ?? 0,
                pr.ReadingCount));
        }

        sb.AppendLine(Loc.F(
            "收发速率:       TX {0}/s (鼠标 {1}, 键盘 {2}) | RX {3}/s (鼠标 {4}, 键盘 {5}) | 去重 {6}/s | 无效包 {7}",
            "Throughput:     TX {0}/s (mouse {1}, key {2}) | RX {3}/s (mouse {4}, key {5}) | dup {6}/s | invalid {7}",
            TxTotalPerSec,
            TxMousePerSec,
            TxKeyPerSec,
            RxTotalPerSec,
            RxMousePerSec,
            RxKeyPerSec,
            DupSkippedPerSec,
            InvalidPackages));
        sb.AppendLine(Loc.F(
            "进程状态:       内存 {0:F1} MB | GC G0={1} G1={2} G2={3} | 优先级 {4}",
            "Process:        mem {0:F1} MB | GC G0={1} G1={2} G2={3} | priority {4}",
            WorkingSetMb,
            GcGen0,
            GcGen1,
            GcGen2,
            ProcessPriority));

        if (Peers.Count > 0)
        {
            sb.AppendLine("----------------------------------------");
            sb.AppendLine(Loc.T("连接设备明细:", "Connected Peers:"));
            foreach (PeerMetricSnapshot peer in Peers)
            {
                string rtt = peer.LastRttMs.HasValue
                    ? Loc.F("{0:F1}ms (峰值 {1:F1}ms, 抖动 {2:F1}ms)", "{0:F1}ms (peak {1:F1}ms, jitter {2:F1}ms)", peer.LastRttMs.Value, peer.MaxRttMs ?? peer.LastRttMs.Value, peer.JitterMs ?? 0)
                    : peer.PingStatus;
                sb.AppendLine(Loc.F(
                    "  - {0} ({1}) [{2}] RTT={3} | RX堆积={4}帧({5}B) 峰值={6}B | 发送峰值={7:F2}ms | 缓冲={8}KB/{9}KB",
                    "  - {0} ({1}) [{2}] RTT={3} | RX={4}fr({5}B) peak={6}B | TX peak={7:F2}ms | buf={8}KB/{9}KB",
                    peer.MachineName,
                    string.IsNullOrWhiteSpace(peer.IpAddress) ? Loc.T("未知IP", "Unknown IP") : peer.IpAddress,
                    peer.ChannelSummary,
                    rtt,
                    peer.RxBacklogFrames,
                    peer.RxBacklogBytes,
                    peer.MaxRxBacklogBytes,
                    peer.SendMaxMs,
                    peer.SendBufferBytes / 1024,
                    peer.ReceiveBufferBytes / 1024));
                foreach (var (client, tcp) in peer.TcpConnections)
                {
                    sb.AppendLine(Loc.F(
                        "    TCP {0}  估算 RTT {1} | 未确认 {2} B | 本连接发送/接收 {3}/{4} B | 本机重传 {5} B | 超时 {6} 次",
                        "    TCP {0}  est. RTT {1} | unacked {2} B | connection TX/RX {3}/{4} B | local retransmits {5} B | timeouts {6}",
                        client ? "C" : "S", tcp.RttMs is double ms ? $"{ms:F2} ms" : "--",
                        tcp.BytesInFlight, tcp.BytesOut, tcp.BytesIn, tcp.BytesRetrans, tcp.TimeoutEpisodes));
                }

                AppendLatency(Loc.T("输入排队", "Input queue"), peer.QueueLatency);
                AppendLatency(Loc.T("输入写入", "Input write"), peer.WriteLatency);
                if (peer.RelativeMoves + peer.AbsoluteMoves > 0)
                {
                    sb.AppendLine(Loc.F(
                        "    接收移动  相对 {0} 次 | 绝对 {1} 次 | 绝对合并跳过 {2} 次 | 相对批量 {3} 次 / {4} 批 | 回退 {5} 次",
                        "    RX motion  relative {0} | absolute {1} | coalesced {2} | relative batched {3} in {4} calls | fallbacks {5}",
                        peer.RelativeMoves, peer.AbsoluteMoves, peer.CoalescedMoves, peer.BatchedMoves, peer.MoveBatches, peer.BatchFallbacks));
                }

                AppendLatency(Loc.T("接收处理（单条）", "RX handling (single)"), peer.ReceiveLatency);
                AppendLatency(Loc.T("接收处理（整批）", "RX handling (whole batch)"), peer.ReceiveBatchLatency);
            }
        }

        sb.AppendLine("========================================");
        return sb.ToString();
    }
}

internal static class PerformanceDiagnostics
{
    internal const int WireFrameBytes = 50; // Header (2B) + Payload (32B) + AES-GCM Tag (16B)
    private const int HistoryCapacity = 60;
    private const int PingTimeoutMs = 800;

    private static readonly object LifecycleLock = new();
    private static readonly object HistoryLock = new();
    private static readonly ConcurrentDictionary<string, PeerAccumulator> PeerStats = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<PerfHistoryPoint> HistoryBuffer = new(HistoryCapacity);

    private static volatile bool _enabled;
    private static CancellationTokenSource _samplerCts;
    private static PerformanceSnapshot _latestSnapshot = PerformanceSnapshot.Empty;
    private static PerformanceSnapshot _previewOverride;

    // Hot-path atomic accumulators (Stopwatch ticks).
    private static long _sendCount;
    private static long _sendTicksSum;
    private static long _sendTicksMax;
    private static long _intervalSendTicksMax;
    private static long _intervalRxBacklogMaxBytes;
    private static long _queueWaitTicksMax;
    private static long _slowSend5ms;
    private static long _slowSend20ms;
    private static long _sendErrors;

    private static long _rxBacklogMaxBytes;

    private static readonly LatencyWindow HookLatency = new();
    private static readonly LatencyWindow RawLatency = new();
    private static long _hookCount;
    private static long _hookTicksSum;
    private static long _hookTicksMax;

    // Previous second counters for delta calculation.
    private static ulong _prevTxMouse;
    private static ulong _prevTxKey;
    private static ulong _prevTxTotal;
    private static ulong _prevRxMouse;
    private static ulong _prevRxKey;
    private static ulong _prevRxTotal;
    private static long _prevDupSkipped;
    private static long _lastDeltaTick;

    internal static bool Enabled => _enabled;

    internal static void SetEnabled(bool enabled)
    {
        if (_enabled == enabled)
        {
            return;
        }

        CancellationTokenSource toStop = null;
        CancellationTokenSource toStart = null;
        CancellationToken token = default;

        lock (LifecycleLock)
        {
            if (_enabled == enabled)
            {
                return;
            }

            _enabled = enabled;
            if (enabled)
            {
                _prevTxMouse = Package.PackageSent.Mouse;
                _prevTxKey = Package.PackageSent.Keyboard;
                _prevTxTotal = GetTotalSent();
                _prevRxMouse = Package.PackageReceived.Mouse;
                _prevRxKey = Package.PackageReceived.Keyboard;
                _prevRxTotal = GetTotalReceived();
                _prevDupSkipped = Interlocked.Read(ref Receiver.skippedPackageCount);
                _lastDeltaTick = Environment.TickCount64;

                toStart = new CancellationTokenSource();
                _samplerCts = toStart;
                token = toStart.Token;
            }
            else
            {
                PollingRateMonitor.Stop();
                toStop = _samplerCts;
                _samplerCts = null;
            }
        }

        if (toStop != null)
        {
            try
            {
                toStop.Cancel();
            }
            catch
            {
                // Ignored on shutdown.
            }

            toStop.Dispose();
        }

        if (toStart != null)
        {
            _ = Task.Run(() => SamplerLoopAsync(token));
        }
    }

    internal static PerformanceSnapshot GetSnapshot()
    {
        PerformanceSnapshot preview = Volatile.Read(ref _previewOverride);
        if (preview != null)
        {
            return preview;
        }

        return Volatile.Read(ref _latestSnapshot) ?? PerformanceSnapshot.Empty;
    }

    internal static void InjectTestSnapshotForPreview(PerformanceSnapshot snapshot)
    {
        Volatile.Write(ref _previewOverride, snapshot);
    }

    internal static void ResetPeaks()
    {
        Interlocked.Exchange(ref _sendCount, 0);
        Interlocked.Exchange(ref _sendTicksSum, 0);
        Interlocked.Exchange(ref _sendTicksMax, 0);
        Interlocked.Exchange(ref _intervalSendTicksMax, 0);
        Interlocked.Exchange(ref _intervalRxBacklogMaxBytes, 0);
        Interlocked.Exchange(ref _queueWaitTicksMax, 0);
        Interlocked.Exchange(ref _slowSend5ms, 0);
        Interlocked.Exchange(ref _slowSend20ms, 0);
        Interlocked.Exchange(ref _sendErrors, 0);
        Interlocked.Exchange(ref _rxBacklogMaxBytes, 0);
        HookLatency.Reset();
        RawLatency.Reset();
        PollingRateMonitor.Reset();
        Interlocked.Exchange(ref _hookCount, 0);
        Interlocked.Exchange(ref _hookTicksSum, 0);
        Interlocked.Exchange(ref _hookTicksMax, 0);

        foreach (PeerAccumulator peer in PeerStats.Values)
        {
            peer.ResetPeaks();
        }

        lock (HistoryLock)
        {
            HistoryBuffer.Clear();
        }
    }

    internal static void RecordTcpSend(string machineName, long elapsedTicks, long queueWaitTicks, bool success, bool input)
    {
        if (!_enabled)
        {
            return;
        }

        if (elapsedTicks < 0)
        {
            elapsedTicks = 0;
        }

        if (queueWaitTicks < 0)
        {
            queueWaitTicks = 0;
        }

        Interlocked.Increment(ref _sendCount);
        Interlocked.Add(ref _sendTicksSum, elapsedTicks);
        UpdateMax(ref _sendTicksMax, elapsedTicks);
        UpdateMax(ref _intervalSendTicksMax, elapsedTicks);
        UpdateMax(ref _queueWaitTicksMax, queueWaitTicks);

        double elapsedMs = TicksToMs(elapsedTicks);
        if (elapsedMs >= 20.0)
        {
            Interlocked.Increment(ref _slowSend20ms);
            Interlocked.Increment(ref _slowSend5ms);
        }
        else if (elapsedMs >= 5.0)
        {
            Interlocked.Increment(ref _slowSend5ms);
        }

        if (!success)
        {
            Interlocked.Increment(ref _sendErrors);
        }

        if (!string.IsNullOrWhiteSpace(machineName))
        {
            PeerAccumulator acc = PeerStats.GetOrAdd(machineName.Trim(), static _ => new PeerAccumulator());
            UpdateMax(ref acc.SendTicksMax, elapsedTicks);
            if (input)
            {
                acc.QueueLatency.Record(queueWaitTicks);
                acc.WriteLatency.Record(elapsedTicks);
            }
        }
    }

    internal static void RecordRxSample(string machineName, int availableBytes)
    {
        if (!_enabled || availableBytes < 0)
        {
            return;
        }

        UpdateMax(ref _rxBacklogMaxBytes, availableBytes);
        UpdateMax(ref _intervalRxBacklogMaxBytes, availableBytes);
        if (!string.IsNullOrWhiteSpace(machineName))
        {
            PeerAccumulator acc = PeerStats.GetOrAdd(machineName.Trim(), static _ => new PeerAccumulator());
            UpdateMax(ref acc.MaxRxBacklogBytes, availableBytes);
        }
    }

    internal static void RecordReceivedInput(string machineName, long elapsedTicks, int moves = 0, bool relative = false, bool fallback = false)
    {
        if (_enabled && !string.IsNullOrWhiteSpace(machineName))
        {
            PeerAccumulator acc = PeerStats.GetOrAdd(machineName.Trim(), static _ => new PeerAccumulator());
            if (moves > 0)
            {
                Interlocked.Add(ref (relative ? ref acc.RelativeMoves : ref acc.AbsoluteMoves), moves);
            }

            if (fallback)
            {
                Interlocked.Increment(ref acc.BatchFallbacks);
            }

            if (moves > 1)
            {
                if (relative)
                {
                    Interlocked.Add(ref acc.BatchedMoves, moves);
                    Interlocked.Increment(ref acc.MoveBatches);
                }
                else
                {
                    Interlocked.Add(ref acc.CoalescedMoves, moves - 1);
                }

                acc.ReceiveBatchLatency.Record(elapsedTicks);
            }
            else
            {
                acc.ReceiveLatency.Record(elapsedTicks);
            }
        }
    }

    internal static void RecordRawCallback(long elapsedTicks)
    {
        if (_enabled)
        {
            RawLatency.Record(elapsedTicks);
        }
    }

    internal static void RecordHookCallback(long elapsedTicks)
    {
        if (!_enabled)
        {
            return;
        }

        if (elapsedTicks < 0)
        {
            elapsedTicks = 0;
        }

        HookLatency.Record(elapsedTicks);
        Interlocked.Increment(ref _hookCount);
        Interlocked.Add(ref _hookTicksSum, elapsedTicks);
        UpdateMax(ref _hookTicksMax, elapsedTicks);
    }

    private static async Task SamplerLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await SampleOnceAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Logger.LogDebug($"PerformanceDiagnostics sample error: {ex.Message}");
            }

            try
            {
                await timer.WaitForNextTickAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static async Task SampleOnceAsync(CancellationToken ct)
    {
        var peerSamples = new Dictionary<string, SocketGroupSample>(StringComparer.OrdinalIgnoreCase);

        SocketStuff sk = Common.Sk;
        if (sk != null)
        {
            TcpSk[] sockets;
            lock (sk.TcpSocketsLock)
            {
                sockets = sk.TcpSockets?.ToArray() ?? [];
            }

            foreach (TcpSk t in sockets)
            {
                if (t == null || t.IsRetired || t.Status != SocketStatus.Connected || string.IsNullOrWhiteSpace(t.MachineName))
                {
                    continue;
                }

                string name = t.MachineName.Trim();
                if (!peerSamples.TryGetValue(name, out SocketGroupSample group))
                {
                    group = new SocketGroupSample { MachineName = name };
                    peerSamples[name] = group;
                }

                group.ConnectionCount++;
                if (t.IsClient)
                {
                    group.ClientConnected = true;
                }
                else
                {
                    group.ServerConnected = true;
                }

                IPAddress remoteEpAddr = null;
                IPAddress addr = t.Address;
                int available = 0;
                int sendBuf = 0;
                int recvBuf = 0;
                try
                {
                    var sock = t.BackingSocket;
                    if (sock != null)
                    {
                        remoteEpAddr = (sock.RemoteEndPoint as IPEndPoint)?.Address;
                        available = sock.Available + t.MessageStream.BufferedBytes + t.Frames.BufferedBytes;
                        sendBuf = sock.SendBufferSize;
                        recvBuf = sock.ReceiveBufferSize;
                        if (TcpConnectionStats.Read(sock) is { } stats)
                        {
                            group.TcpConnections.Add((t.IsClient, stats));
                        }
                    }
                }
                catch
                {
                    // Socket may close concurrently.
                }

                if (remoteEpAddr != null)
                {
                    group.CandidateIps.Add(remoteEpAddr);
                }

                if (addr != null)
                {
                    group.CandidateIps.Add(addr);
                }

                group.RxBacklogBytes += Math.Max(0, available);
                group.SendBufferBytes = Math.Max(group.SendBufferBytes, sendBuf);
                group.ReceiveBufferBytes = Math.Max(group.ReceiveBufferBytes, recvBuf);
            }
        }

        // Update RX peaks outside lock and ping distinct connected peers in parallel.
        var pingTasks = new List<Task>();
        foreach (SocketGroupSample group in peerSamples.Values)
        {
            if (SocketStuff.TryGetKnownPeerAddress(group.MachineName, out IPAddress knownIp))
            {
                group.CandidateIps.Add(knownIp);
            }

            AddName2IpCandidates(group.MachineName, group.CandidateIps);

            IReadOnlyList<IPAddress> orderedCandidates = OrderPingCandidates(group.CandidateIps);
            group.OrderedCandidates = orderedCandidates;
            group.IpAddress = orderedCandidates.Count > 0 ? orderedCandidates[0] : null;

            PeerAccumulator acc = PeerStats.GetOrAdd(group.MachineName, static _ => new PeerAccumulator());
            UpdateMax(ref acc.MaxRxBacklogBytes, group.RxBacklogBytes);
            UpdateMax(ref _rxBacklogMaxBytes, group.RxBacklogBytes);

            double? tcpRttMs = null;
            foreach (var (_, tcp) in group.TcpConnections)
            {
                if (tcp.RttMs is double ms && ms > 0 && (!tcpRttMs.HasValue || ms < tcpRttMs.Value))
                {
                    tcpRttMs = ms;
                }
            }

            if (tcpRttMs.HasValue)
            {
                acc.RecordTcpRtt(tcpRttMs.Value);
            }

            if (orderedCandidates.Count > 0)
            {
                pingTasks.Add(PingPeerAsync(orderedCandidates, acc, ct));
            }
        }

        if (pingTasks.Count > 0)
        {
            await Task.WhenAll(pingTasks).ConfigureAwait(false);
        }

        if (ct.IsCancellationRequested)
        {
            return;
        }

        // Build per-peer snapshots.
        var peerSnapshots = new List<PeerMetricSnapshot>(peerSamples.Count);
        double? bestCurrentRtt = null;
        double? bestAvgRtt = null;
        double? bestMaxRtt = null;
        double? bestJitter = null;
        bool bestUsingTcpFallback = false;
        int totalRxBacklog = 0;
        bool anyIcmpBlocked = false;

        foreach (SocketGroupSample group in peerSamples.Values.OrderBy(p => p.MachineName, StringComparer.OrdinalIgnoreCase))
        {
            PeerAccumulator acc = PeerStats.GetOrAdd(group.MachineName, static _ => new PeerAccumulator());
            PingSnapshot pingSnap = acc.GetPingSnapshot();
            TcpRttSnapshot tcpSnap = acc.GetTcpRttSnapshot();
            RttDisplaySnapshot resolved = ResolveRtt(pingSnap, tcpSnap);

            totalRxBacklog += group.RxBacklogBytes;
            if (resolved.LastRttMs.HasValue)
            {
                if (!bestCurrentRtt.HasValue || resolved.LastRttMs.Value > bestCurrentRtt.Value)
                {
                    bestCurrentRtt = resolved.LastRttMs.Value;
                    bestAvgRtt = resolved.AvgRttMs;
                    bestMaxRtt = resolved.MaxRttMs;
                    bestJitter = resolved.JitterMs;
                    bestUsingTcpFallback = resolved.IsTcpFallback;
                }
            }
            else if (resolved.IsIcmpRestricted)
            {
                anyIcmpBlocked = true;
            }

            peerSnapshots.Add(new PeerMetricSnapshot
            {
                MachineName = group.MachineName,
                IpAddress = group.IpAddress?.ToString() ?? string.Empty,
                ClientConnected = group.ClientConnected,
                ServerConnected = group.ServerConnected,
                ConnectionCount = group.ConnectionCount,
                TcpConnections = group.TcpConnections,
                LastRttMs = resolved.LastRttMs,
                AvgRttMs = resolved.AvgRttMs,
                MaxRttMs = resolved.MaxRttMs,
                JitterMs = resolved.JitterMs,
                UsingTcpRttFallback = resolved.IsTcpFallback,
                PingTimeouts = pingSnap.Timeouts,
                PingStatus = resolved.Status,
                RxBacklogBytes = group.RxBacklogBytes,
                RxBacklogFrames = group.RxBacklogBytes / WireFrameBytes,
                MaxRxBacklogBytes = (int)Math.Min(int.MaxValue, Interlocked.Read(ref acc.MaxRxBacklogBytes)),
                SendMaxMs = TicksToMs(Interlocked.Read(ref acc.SendTicksMax)),
                QueueLatency = acc.QueueLatency.Snapshot(),
                WriteLatency = acc.WriteLatency.Snapshot(),
                ReceiveLatency = acc.ReceiveLatency.Snapshot(),
                ReceiveBatchLatency = acc.ReceiveBatchLatency.Snapshot(),
                RelativeMoves = Interlocked.Read(ref acc.RelativeMoves),
                AbsoluteMoves = Interlocked.Read(ref acc.AbsoluteMoves),
                CoalescedMoves = Interlocked.Read(ref acc.CoalescedMoves),
                BatchedMoves = Interlocked.Read(ref acc.BatchedMoves),
                MoveBatches = Interlocked.Read(ref acc.MoveBatches),
                BatchFallbacks = Interlocked.Read(ref acc.BatchFallbacks),
                SendBufferBytes = group.SendBufferBytes,
                ReceiveBufferBytes = group.ReceiveBufferBytes,
            });
        }

        // Throughput deltas.
        long nowTick = Environment.TickCount64;
        double elapsedSec = Math.Max(0.25, (nowTick - _lastDeltaTick) / 1000.0);
        _lastDeltaTick = nowTick;

        ulong curTxMouse = Package.PackageSent.Mouse;
        ulong curTxKey = Package.PackageSent.Keyboard;
        ulong curTxTotal = GetTotalSent();
        ulong curRxMouse = Package.PackageReceived.Mouse;
        ulong curRxKey = Package.PackageReceived.Keyboard;
        ulong curRxTotal = GetTotalReceived();
        long curDupSkipped = Interlocked.Read(ref Receiver.skippedPackageCount);

        int txMouseRate = DeltaRate(curTxMouse, ref _prevTxMouse, elapsedSec);
        int txKeyRate = DeltaRate(curTxKey, ref _prevTxKey, elapsedSec);
        int txTotalRate = DeltaRate(curTxTotal, ref _prevTxTotal, elapsedSec);
        int rxMouseRate = DeltaRate(curRxMouse, ref _prevRxMouse, elapsedSec);
        int rxKeyRate = DeltaRate(curRxKey, ref _prevRxKey, elapsedSec);
        int rxTotalRate = DeltaRate(curRxTotal, ref _prevRxTotal, elapsedSec);
        int dupRate = (int)Math.Max(0, Math.Round((curDupSkipped - _prevDupSkipped) / elapsedSec));
        _prevDupSkipped = curDupSkipped;

        long sendCount = Interlocked.Read(ref _sendCount);
        long sendSum = Interlocked.Read(ref _sendTicksSum);
        double sendAvgMs = sendCount > 0 ? TicksToMs(sendSum) / sendCount : 0;
        double sendMaxMs = TicksToMs(Interlocked.Read(ref _sendTicksMax));
        double queueWaitMaxMs = TicksToMs(Interlocked.Read(ref _queueWaitTicksMax));

        long hookCount = Interlocked.Read(ref _hookCount);
        long hookSum = Interlocked.Read(ref _hookTicksSum);
        double hookAvgMs = hookCount > 0 ? TicksToMs(hookSum) / hookCount : 0;
        double hookMaxMs = TicksToMs(Interlocked.Read(ref _hookTicksMax));

        int totalRxFrames = totalRxBacklog / WireFrameBytes;
        UpdateMax(ref _rxBacklogMaxBytes, totalRxBacklog);

        PerfHistoryPoint[] historyCopy;
        lock (HistoryLock)
        {
            if (HistoryBuffer.Count >= HistoryCapacity)
            {
                HistoryBuffer.RemoveAt(0);
            }

            HistoryBuffer.Add(TakeInterval(bestCurrentRtt, totalRxBacklog, txTotalRate + rxTotalRate));
            historyCopy = HistoryBuffer.ToArray();
        }

        double workingSetMb = 0;
        string priorityText = "Normal";
        try
        {
            using var proc = Process.GetCurrentProcess();
            workingSetMb = proc.WorkingSet64 / (1024.0 * 1024.0);
            priorityText = proc.PriorityClass.ToString();
        }
        catch
        {
            // Ignore transient process inspection error.
        }

        string rttStatusText = bestCurrentRtt.HasValue
            ? (bestUsingTcpFallback ? Loc.T("TCP 估算", "TCP est.") : Loc.T("正常", "OK"))
            : peerSnapshots.Count == 0
                ? Loc.T("等待设备连接", "Waiting for peers")
                : anyIcmpBlocked
                    ? Loc.T("ICMP 未响应", "No ICMP reply")
                    : Loc.T("检测中...", "Probing...");

        var snapshot = new PerformanceSnapshot
        {
            CapturedAtLocal = DateTime.Now,
            CurrentRttMs = bestCurrentRtt,
            AvgRttMs = bestAvgRtt,
            MaxRttMs = bestMaxRtt,
            JitterMs = bestJitter,
            UsingTcpRttFallback = bestUsingTcpFallback,
            RttStatusText = rttStatusText,
            RxBacklogBytes = totalRxBacklog,
            RxBacklogFrames = totalRxFrames,
            MaxRxBacklogBytes = (int)Math.Min(int.MaxValue, Interlocked.Read(ref _rxBacklogMaxBytes)),
            SendQueueWaitMaxMs = queueWaitMaxMs,
            SendAvgMs = sendAvgMs,
            SendMaxMs = sendMaxMs,
            SlowSend5ms = Interlocked.Read(ref _slowSend5ms),
            SlowSend20ms = Interlocked.Read(ref _slowSend20ms),
            SendErrors = Interlocked.Read(ref _sendErrors),
            HookLatency = HookLatency.Snapshot(),
            RawLatency = RawLatency.Snapshot(),
            PollingRate = PollingRateMonitor.GetSnapshot(),
            HookAvgMs = hookAvgMs,
            HookMaxMs = hookMaxMs,
            UsingHookFallback = Common.Hook?.IsUsingHookDeltaFallback ?? false,
            UsingWinRtInjector = NativeMethods.InjectMouseInputAvailable && InputSimulation.Injector != null,
            TxMousePerSec = txMouseRate,
            TxKeyPerSec = txKeyRate,
            TxTotalPerSec = txTotalRate,
            RxMousePerSec = rxMouseRate,
            RxKeyPerSec = rxKeyRate,
            RxTotalPerSec = rxTotalRate,
            DupSkippedPerSec = dupRate,
            InvalidPackages = Event.InvalidPackageCount,
            WorkingSetMb = workingSetMb,
            GcGen0 = GC.CollectionCount(0),
            GcGen1 = GC.CollectionCount(1),
            GcGen2 = GC.CollectionCount(2),
            ProcessPriority = priorityText,
            Peers = peerSnapshots,
            History = historyCopy,
        };

        Volatile.Write(ref _latestSnapshot, snapshot);
    }

    internal static PerfHistoryPoint TakeInterval(double? rttMs, int rxBytes, int packetsPerSecond)
    {
        double sendMs = TicksToMs(Interlocked.Exchange(ref _intervalSendTicksMax, 0));
        long peakBytes = Math.Max(rxBytes, Interlocked.Exchange(ref _intervalRxBacklogMaxBytes, 0));
        return new PerfHistoryPoint(rttMs, sendMs, (int)(peakBytes / WireFrameBytes), packetsPerSecond);
    }

    internal static IReadOnlyList<IPAddress> OrderPingCandidates(IEnumerable<IPAddress> candidates)
    {
        if (candidates == null)
        {
            return Array.Empty<IPAddress>();
        }

        var seen = new HashSet<IPAddress>();
        var list = new List<IPAddress>();
        foreach (IPAddress raw in candidates)
        {
            IPAddress norm = SocketStuff.NormalizePeerAddress(raw);
            if (norm == null ||
                norm.Equals(IPAddress.Any) ||
                norm.Equals(IPAddress.IPv6Any) ||
                IPAddress.IsLoopback(norm))
            {
                continue;
            }

            if (seen.Add(norm))
            {
                list.Add(norm);
            }
        }

        list.Sort(static (a, b) => CandidateRank(a).CompareTo(CandidateRank(b)));
        return list;

        static int CandidateRank(IPAddress addr) => addr.AddressFamily == AddressFamily.InterNetwork
            ? 0
            : addr.IsIPv6LinkLocal
                ? 2
                : 1;
    }

    internal static RttDisplaySnapshot ResolveRtt(PingSnapshot ping, TcpRttSnapshot tcp)
    {
        if (ping.LastRttMs.HasValue)
        {
            return new RttDisplaySnapshot
            {
                LastRttMs = ping.LastRttMs,
                AvgRttMs = ping.AvgRttMs,
                MaxRttMs = ping.MaxRttMs,
                JitterMs = ping.JitterMs,
                IsTcpFallback = false,
                Status = ping.Status,
            };
        }

        if (tcp.LastRttMs.HasValue)
        {
            return new RttDisplaySnapshot
            {
                LastRttMs = tcp.LastRttMs,
                AvgRttMs = tcp.AvgRttMs,
                MaxRttMs = tcp.MaxRttMs,
                JitterMs = tcp.JitterMs,
                IsTcpFallback = true,
                Status = Loc.T("TCP 估算", "TCP est."),
            };
        }

        return new RttDisplaySnapshot
        {
            LastRttMs = null,
            Status = ping.Status,
            IsIcmpRestricted = ping.IsIcmpRestricted,
        };
    }

    private static void AddName2IpCandidates(string machineName, List<IPAddress> target)
    {
        if (string.IsNullOrWhiteSpace(machineName))
        {
            return;
        }

        string mapping = Setting.Values.Name2IP;
        if (string.IsNullOrWhiteSpace(mapping))
        {
            return;
        }

        string[] lines = mapping.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string line in lines)
        {
            string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 &&
                parts[0].Equals(machineName, StringComparison.OrdinalIgnoreCase) &&
                IPAddress.TryParse(parts[1], out IPAddress parsed))
            {
                target.Add(parsed);
            }
        }
    }

    private static async Task PingPeerAsync(IReadOnlyList<IPAddress> candidates, PeerAccumulator acc, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || candidates == null || candidates.Count == 0)
        {
            return;
        }

        string lastFailure = null;
        foreach (IPAddress ip in candidates)
        {
            if (ct.IsCancellationRequested)
            {
                return;
            }

            try
            {
                using var ping = new Ping();
                PingReply reply = await ping.SendPingAsync(ip, PingTimeoutMs).ConfigureAwait(false);
                if (reply.Status == IPStatus.Success)
                {
                    acc.RecordPingSuccess(reply.RoundtripTime);
                    return;
                }

                lastFailure = $"{ip}: {reply.Status}";
            }
            catch (Exception ex)
            {
                lastFailure = $"{ip}: {ex.Message}";
            }
        }

        if (acc.RecordPingFailure() && lastFailure != null)
        {
            Logger.LogDebug($"PerformanceDiagnostics ping failed for all candidates: {lastFailure}");
        }
    }

    private static ulong GetTotalSent()
    {
        PackageMonitor m = Package.PackageSent;
        return m.Mouse + m.Keyboard + m.Heartbeat + m.Hello + m.ByeBye + m.Matrix +
               m.ClipboardText + m.ClipboardImage + m.Clipboard + m.ClipboardDragDrop +
               m.ClipboardDragDropEnd + m.ClipboardAsk + m.ExplorerDragDrop;
    }

    private static ulong GetTotalReceived()
    {
        PackageMonitor m = Package.PackageReceived;
        return m.Mouse + m.Keyboard + m.Heartbeat + m.Hello + m.ByeBye + m.Matrix +
               m.ClipboardText + m.ClipboardImage + m.Clipboard + m.ClipboardDragDrop +
               m.ClipboardDragDropEnd + m.ClipboardAsk + m.ExplorerDragDrop;
    }

    private static int DeltaRate(ulong current, ref ulong previous, double elapsedSec)
    {
        ulong delta = current >= previous ? current - previous : 0;
        previous = current;
        return (int)Math.Min(int.MaxValue, Math.Round(delta / elapsedSec));
    }

    private static double TicksToMs(long ticks)
    {
        return ticks * 1000.0 / Stopwatch.Frequency;
    }

    private static void UpdateMax(ref long target, long value)
    {
        while (true)
        {
            long current = Volatile.Read(ref target);
            if (value <= current)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref target, value, current) == current)
            {
                return;
            }
        }
    }

    private sealed class SocketGroupSample
    {
        internal string MachineName { get; init; }

        internal IPAddress IpAddress { get; set; }

        internal List<IPAddress> CandidateIps { get; } = new();

        internal IReadOnlyList<IPAddress> OrderedCandidates { get; set; } = Array.Empty<IPAddress>();

        internal bool ClientConnected { get; set; }

        internal bool ServerConnected { get; set; }

        internal int ConnectionCount { get; set; }

        internal List<(bool Client, TcpConnectionStats Stats)> TcpConnections { get; } = new();

        internal int RxBacklogBytes { get; set; }

        internal int SendBufferBytes { get; set; }

        internal int ReceiveBufferBytes { get; set; }
    }

    internal readonly struct PingSnapshot
    {
        internal double? LastRttMs { get; init; }

        internal double? AvgRttMs { get; init; }

        internal double? MaxRttMs { get; init; }

        internal double? JitterMs { get; init; }

        internal int Timeouts { get; init; }

        internal string Status { get; init; }

        internal bool IsIcmpRestricted { get; init; }
    }

    internal readonly struct TcpRttSnapshot
    {
        internal double? LastRttMs { get; init; }

        internal double? AvgRttMs { get; init; }

        internal double? MaxRttMs { get; init; }

        internal double? JitterMs { get; init; }
    }

    internal readonly struct RttDisplaySnapshot
    {
        internal double? LastRttMs { get; init; }

        internal double? AvgRttMs { get; init; }

        internal double? MaxRttMs { get; init; }

        internal double? JitterMs { get; init; }

        internal bool IsTcpFallback { get; init; }

        internal string Status { get; init; }

        internal bool IsIcmpRestricted { get; init; }
    }

    private sealed class PeerAccumulator
    {
        private readonly object _pingLock = new();
        private double? _lastRtt;
        private double? _avgRtt;
        private double? _maxRtt;
        private double? _jitter;
        private int _consecutiveFailures;
        private int _totalTimeouts;

        private double? _tcpLastRtt;
        private double? _tcpAvgRtt;
        private double? _tcpMaxRtt;
        private double? _tcpJitter;

        internal readonly LatencyWindow QueueLatency = new();
        internal readonly LatencyWindow WriteLatency = new();
        internal readonly LatencyWindow ReceiveLatency = new();
        internal readonly LatencyWindow ReceiveBatchLatency = new();
        internal long RelativeMoves;
        internal long AbsoluteMoves;
        internal long CoalescedMoves;
        internal long BatchedMoves;
        internal long MoveBatches;
        internal long BatchFallbacks;
        internal long SendTicksMax;
        internal long MaxRxBacklogBytes;

        internal void RecordPingSuccess(double rttMs)
        {
            lock (_pingLock)
            {
                if (_lastRtt.HasValue)
                {
                    double diff = Math.Abs(rttMs - _lastRtt.Value);
                    _jitter = _jitter.HasValue ? (_jitter.Value * 0.75) + (diff * 0.25) : diff;
                }
                else
                {
                    _jitter = 0;
                }

                _lastRtt = rttMs;
                _avgRtt = _avgRtt.HasValue ? (_avgRtt.Value * 0.8) + (rttMs * 0.2) : rttMs;
                _maxRtt = _maxRtt.HasValue ? Math.Max(_maxRtt.Value, rttMs) : rttMs;
                _consecutiveFailures = 0;
            }
        }

        internal bool RecordPingFailure()
        {
            lock (_pingLock)
            {
                _consecutiveFailures++;
                _totalTimeouts++;
                return _consecutiveFailures == 2;
            }
        }

        internal void RecordTcpRtt(double rttMs)
        {
            lock (_pingLock)
            {
                if (_tcpLastRtt.HasValue)
                {
                    double diff = Math.Abs(rttMs - _tcpLastRtt.Value);
                    _tcpJitter = _tcpJitter.HasValue ? (_tcpJitter.Value * 0.75) + (diff * 0.25) : diff;
                }
                else
                {
                    _tcpJitter = 0;
                }

                _tcpLastRtt = rttMs;
                _tcpAvgRtt = _tcpAvgRtt.HasValue ? (_tcpAvgRtt.Value * 0.8) + (rttMs * 0.2) : rttMs;
                _tcpMaxRtt = _tcpMaxRtt.HasValue ? Math.Max(_tcpMaxRtt.Value, rttMs) : rttMs;
            }
        }

        internal TcpRttSnapshot GetTcpRttSnapshot()
        {
            lock (_pingLock)
            {
                return new TcpRttSnapshot
                {
                    LastRttMs = _tcpLastRtt,
                    AvgRttMs = _tcpAvgRtt,
                    MaxRttMs = _tcpMaxRtt,
                    JitterMs = _tcpJitter,
                };
            }
        }

        internal PingSnapshot GetPingSnapshot()
        {
            lock (_pingLock)
            {
                if (_consecutiveFailures >= 2)
                {
                    return new PingSnapshot
                    {
                        LastRttMs = null,
                        AvgRttMs = _avgRtt,
                        MaxRttMs = _maxRtt,
                        JitterMs = _jitter,
                        Timeouts = _totalTimeouts,
                        Status = Loc.T("ICMP 未响应", "No ICMP reply"),
                        IsIcmpRestricted = true,
                    };
                }

                return new PingSnapshot
                {
                    LastRttMs = _lastRtt,
                    AvgRttMs = _avgRtt,
                    MaxRttMs = _maxRtt,
                    JitterMs = _jitter,
                    Timeouts = _totalTimeouts,
                    Status = _lastRtt.HasValue ? Loc.T("正常", "OK") : Loc.T("检测中", "Probing"),
                };
            }
        }

        internal void ResetPeaks()
        {
            QueueLatency.Reset();
            WriteLatency.Reset();
            ReceiveLatency.Reset();
            ReceiveBatchLatency.Reset();
            Interlocked.Exchange(ref RelativeMoves, 0);
            Interlocked.Exchange(ref AbsoluteMoves, 0);
            Interlocked.Exchange(ref CoalescedMoves, 0);
            Interlocked.Exchange(ref BatchedMoves, 0);
            Interlocked.Exchange(ref MoveBatches, 0);
            Interlocked.Exchange(ref BatchFallbacks, 0);
            Interlocked.Exchange(ref SendTicksMax, 0);
            Interlocked.Exchange(ref MaxRxBacklogBytes, 0);
            lock (_pingLock)
            {
                _maxRtt = _lastRtt;
                _jitter = _lastRtt.HasValue ? 0 : null;
                _tcpMaxRtt = _tcpLastRtt;
                _tcpJitter = _tcpLastRtt.HasValue ? 0 : null;
                _totalTimeouts = 0;
            }
        }
    }
}
