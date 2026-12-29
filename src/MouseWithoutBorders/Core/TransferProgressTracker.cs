// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders.Core;

internal enum TransferDirection
{
    Sending,
    Receiving,
}

internal enum TransferPhase
{
    Connecting,
    Transferring,
    Completed,
    Failed,
    Canceled,
}

internal readonly record struct TransferProgressSnapshot(
    long TransferId,
    TransferDirection Direction,
    TransferPhase Phase,
    string FileName,
    string RemoteMachine,
    string DestinationFolder,
    long BytesTransferred,
    long TotalBytes,
    double ProgressRatio,
    double BytesPerSecond,
    TimeSpan? EstimatedRemaining,
    string StatusMessage,
    bool CanCancel);

internal sealed class TransferProgressSession : IDisposable
{
    private const double EmitIntervalSeconds = 0.08;
    private const double SpeedWindowSeconds = 0.15;
    private const double SpeedEmaAlpha = 0.30;

    private readonly object _gate = new();
    private readonly long _transferId;
    private readonly TransferDirection _direction;
    private readonly string _remoteMachine;
    private readonly long _frequency;
    private readonly Action<TransferProgressSnapshot> _emit;
    private readonly Action<long> _onTerminal;

    private Action _cancelAction;
    private int _cancelInvoked;

    private TransferPhase _phase;
    private string _fileName;
    private string _destinationFolder;
    private string _statusMessage;
    private long _bytesTransferred;
    private long _totalBytes;
    private double _smoothedBytesPerSecond;

    private long _startTicks;
    private long _lastEmitTicks;
    private long _lastSampleTicks;
    private long _lastSampleBytes;
    private bool _hasEmittedBytes;
    private bool _terminal;

    internal TransferProgressSession(
        long transferId,
        TransferDirection direction,
        string remoteMachine,
        string fileName,
        long totalBytes,
        string destinationFolder,
        Action cancelAction,
        Action<TransferProgressSnapshot> emit,
        Action<long> onTerminal,
        long? startTicks = null,
        long? frequency = null,
        bool emitInitial = true)
    {
        _transferId = transferId;
        _direction = direction;
        _remoteMachine = remoteMachine ?? string.Empty;
        _fileName = fileName ?? string.Empty;
        _totalBytes = Math.Max(0, totalBytes);
        _destinationFolder = destinationFolder;
        _cancelAction = cancelAction;
        _emit = emit;
        _onTerminal = onTerminal;
        _frequency = frequency.HasValue && frequency.Value > 0 ? frequency.Value : Stopwatch.Frequency;

        long now = startTicks ?? Stopwatch.GetTimestamp();
        _startTicks = now;
        _lastEmitTicks = now;
        _lastSampleTicks = now;
        _lastSampleBytes = 0;

        _phase = string.IsNullOrEmpty(_fileName) && _totalBytes == 0
            ? TransferPhase.Connecting
            : TransferPhase.Transferring;

        if (emitInitial)
        {
            EmitSnapshotLocked(estimatedRemaining: null);
        }
    }

    internal void EmitCurrent()
    {
        TransferProgressSnapshot snapshot;
        lock (_gate)
        {
            snapshot = BuildSnapshotLocked(ComputeEtaLocked());
        }

        _emit(snapshot);
    }

    internal long TransferId => _transferId;

    internal TransferProgressSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                return BuildSnapshotLocked(ComputeEtaLocked());
            }
        }
    }

    internal void UpdateMetadata(string fileName, long totalBytes, string destinationFolder = null, long? timestampTicks = null)
    {
        TransferProgressSnapshot snapshot;
        lock (_gate)
        {
            if (_terminal)
            {
                return;
            }

            _fileName = fileName ?? string.Empty;
            _totalBytes = Math.Max(0, totalBytes);
            if (!string.IsNullOrEmpty(destinationFolder))
            {
                _destinationFolder = destinationFolder;
            }

            long now = timestampTicks ?? Stopwatch.GetTimestamp();
            if (_phase == TransferPhase.Connecting)
            {
                _startTicks = now;
                _lastSampleTicks = now;
                _lastSampleBytes = 0;
            }

            _phase = TransferPhase.Transferring;
            _bytesTransferred = _totalBytes > 0 ? Math.Min(_bytesTransferred, _totalBytes) : _bytesTransferred;
            _lastEmitTicks = now;
            snapshot = BuildSnapshotLocked(ComputeEtaLocked());
        }

        _emit(snapshot);
    }

    internal void ReportBytes(long bytesTransferred, long? timestampTicks = null)
    {
        TransferProgressSnapshot snapshot;
        bool shouldEmit;
        lock (_gate)
        {
            if (_terminal)
            {
                return;
            }

            long now = timestampTicks ?? Stopwatch.GetTimestamp();
            long clamped = Math.Max(0, bytesTransferred);
            if (_totalBytes > 0 && clamped > _totalBytes)
            {
                clamped = _totalBytes;
            }

            _bytesTransferred = clamped;
            if (_phase == TransferPhase.Connecting)
            {
                _phase = TransferPhase.Transferring;
            }

            double sampleElapsed = (now - _lastSampleTicks) / (double)_frequency;
            if (sampleElapsed >= SpeedWindowSeconds)
            {
                long deltaBytes = clamped - _lastSampleBytes;
                if (deltaBytes >= 0)
                {
                    double instant = deltaBytes / sampleElapsed;
                    _smoothedBytesPerSecond = _smoothedBytesPerSecond <= 0
                        ? instant
                        : (SpeedEmaAlpha * instant) + ((1.0 - SpeedEmaAlpha) * _smoothedBytesPerSecond);
                }

                _lastSampleTicks = now;
                _lastSampleBytes = clamped;
            }

            double emitElapsed = (now - _lastEmitTicks) / (double)_frequency;
            bool boundary = !_hasEmittedBytes || clamped == 0 || (_totalBytes > 0 && clamped >= _totalBytes);
            shouldEmit = boundary || emitElapsed >= EmitIntervalSeconds;
            if (!shouldEmit)
            {
                return;
            }

            _hasEmittedBytes = true;
            _lastEmitTicks = now;
            snapshot = BuildSnapshotLocked(ComputeEtaLocked());
        }

        _emit(snapshot);
    }

    internal void Complete(string destinationFolder = null, long? timestampTicks = null)
    {
        TransferProgressSnapshot snapshot;
        lock (_gate)
        {
            if (_terminal)
            {
                return;
            }

            long now = timestampTicks ?? Stopwatch.GetTimestamp();
            if (!string.IsNullOrEmpty(destinationFolder))
            {
                _destinationFolder = destinationFolder;
            }

            if (_totalBytes > 0)
            {
                _bytesTransferred = _totalBytes;
            }

            double elapsed = (now - _startTicks) / (double)_frequency;
            if (elapsed > 0.001 && _bytesTransferred > 0)
            {
                _smoothedBytesPerSecond = _bytesTransferred / elapsed;
            }

            _phase = TransferPhase.Completed;
            _statusMessage = null;
            _cancelAction = null;
            _terminal = true;
            snapshot = BuildSnapshotLocked(TimeSpan.Zero);
        }

        _onTerminal(_transferId);
        _emit(snapshot);
    }

    internal void Fail(string errorMessage)
    {
        TransferProgressSnapshot snapshot;
        lock (_gate)
        {
            if (_terminal)
            {
                return;
            }

            _phase = TransferPhase.Failed;
            _statusMessage = errorMessage;
            _cancelAction = null;
            _terminal = true;
            snapshot = BuildSnapshotLocked(estimatedRemaining: null);
        }

        _onTerminal(_transferId);
        _emit(snapshot);
    }

    internal void Cancel()
    {
        TransferProgressSnapshot snapshot;
        lock (_gate)
        {
            if (_terminal)
            {
                return;
            }

            _phase = TransferPhase.Canceled;
            _statusMessage = null;
            _cancelAction = null;
            _terminal = true;
            snapshot = BuildSnapshotLocked(estimatedRemaining: null);
        }

        _onTerminal(_transferId);
        _emit(snapshot);
    }

    internal bool TryInvokeCancel()
    {
        Action action;
        lock (_gate)
        {
            if (_terminal || _cancelAction == null)
            {
                return false;
            }

            if (Interlocked.Exchange(ref _cancelInvoked, 1) != 0)
            {
                return false;
            }

            action = _cancelAction;
        }

        try
        {
            action();
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Logger.Log($"Transfer cancel callback error: {ex.Message}");
        }

        return true;
    }

    public void Dispose()
    {
        bool wasActive;
        lock (_gate)
        {
            wasActive = !_terminal;
        }

        if (wasActive)
        {
            Fail(Loc.T("传输已中断。", "Transfer interrupted."));
        }
    }

    private void EmitSnapshotLocked(TimeSpan? estimatedRemaining)
    {
        TransferProgressSnapshot snapshot = BuildSnapshotLocked(estimatedRemaining);
        _emit(snapshot);
    }

    private TimeSpan? ComputeEtaLocked()
    {
        if (_phase != TransferPhase.Transferring || _totalBytes <= 0 || _smoothedBytesPerSecond <= 1)
        {
            return null;
        }

        long remainingBytes = _totalBytes - _bytesTransferred;
        if (remainingBytes <= 0)
        {
            return TimeSpan.Zero;
        }

        double seconds = remainingBytes / _smoothedBytesPerSecond;
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds > TimeSpan.FromHours(24).TotalSeconds)
        {
            return null;
        }

        return TimeSpan.FromSeconds(seconds);
    }

    private TransferProgressSnapshot BuildSnapshotLocked(TimeSpan? estimatedRemaining)
    {
        double ratio = _phase switch
        {
            TransferPhase.Completed => 1.0,
            TransferPhase.Connecting => -1.0,
            _ when _totalBytes > 0 => Math.Clamp(_bytesTransferred / (double)_totalBytes, 0.0, 1.0),
            _ => -1.0,
        };

        bool canCancel = !_terminal && _cancelAction != null;
        return new TransferProgressSnapshot(
            _transferId,
            _direction,
            _phase,
            _fileName,
            _remoteMachine,
            _destinationFolder,
            _bytesTransferred,
            _totalBytes,
            ratio,
            _smoothedBytesPerSecond,
            estimatedRemaining,
            _statusMessage,
            canCancel);
    }
}

internal static class TransferProgressTracker
{
    private static readonly object Gate = new();
    private static long _nextId;
    private static TransferProgressSession _activeSession;

    internal static event Action<TransferProgressSnapshot> Updated;

    internal static TransferProgressSnapshot? LatestSnapshot { get; private set; }

    internal static TransferProgressSession BeginSession(
        TransferDirection direction,
        string remoteMachine,
        string fileName,
        long totalBytes,
        string destinationFolder,
        Action cancelAction,
        long? startTicks = null,
        long? frequency = null)
    {
        long id = Interlocked.Increment(ref _nextId);
        TransferProgressSession session = null;
        session = new TransferProgressSession(
            id,
            direction,
            remoteMachine,
            fileName,
            totalBytes,
            destinationFolder,
            cancelAction,
            emit: snapshot => PublishIfCurrent(snapshot),
            onTerminal: terminalId => ClearActiveIfMatch(terminalId),
            startTicks: startTicks,
            frequency: frequency,
            emitInitial: false);

        lock (Gate)
        {
            _activeSession = session;
        }

        session.EmitCurrent();
        return session;
    }

    internal static bool RequestCancel(long transferId)
    {
        TransferProgressSession session;
        lock (Gate)
        {
            if (_activeSession == null || _activeSession.TransferId != transferId)
            {
                return false;
            }

            session = _activeSession;
        }

        return session.TryInvokeCancel();
    }

    private static void PublishIfCurrent(TransferProgressSnapshot snapshot)
    {
        lock (Gate)
        {
            if (snapshot.TransferId != Volatile.Read(ref _nextId))
            {
                return;
            }

            LatestSnapshot = snapshot;
        }

        Updated?.Invoke(snapshot);
    }

    private static void ClearActiveIfMatch(long transferId)
    {
        lock (Gate)
        {
            if (_activeSession != null && _activeSession.TransferId == transferId)
            {
                _activeSession = null;
            }
        }
    }

    internal static string FormatBytes(long bytes)
    {
        double value = Math.Max(0, bytes);
        if (value < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{value:F0} B");
        }

        value /= 1024.0;
        if (value < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{value:F1} KB");
        }

        value /= 1024.0;
        if (value < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{value:F1} MB");
        }

        value /= 1024.0;
        return string.Create(CultureInfo.InvariantCulture, $"{value:F2} GB");
    }

    internal static string FormatSpeed(double bytesPerSecond)
    {
        if (bytesPerSecond <= 0 || double.IsNaN(bytesPerSecond) || double.IsInfinity(bytesPerSecond))
        {
            return "--";
        }

        double kb = bytesPerSecond / 1024.0;
        if (kb < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kb:F1} KB/s");
        }

        double mb = kb / 1024.0;
        if (mb < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{mb:F1} MB/s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{mb / 1024.0:F2} GB/s");
    }

    internal static string FormatEta(TimeSpan? eta)
    {
        if (!eta.HasValue)
        {
            return string.Empty;
        }

        int totalSeconds = Math.Max(0, (int)Math.Ceiling(eta.Value.TotalSeconds));
        if (totalSeconds < 60)
        {
            return Loc.F("剩余 {0} 秒", "{0}s left", totalSeconds);
        }

        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return Loc.F("剩余 {0} 分 {1} 秒", "{0}m {1}s left", minutes, seconds);
    }
}
