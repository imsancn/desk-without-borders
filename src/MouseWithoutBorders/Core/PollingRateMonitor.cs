// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Buffers;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace MouseWithoutBorders.Core;

internal sealed class PollingRateSnapshot
{
    internal static readonly PollingRateSnapshot Empty = new();

    internal bool IsMeasuring { get; init; }

    internal double? CurrentHz { get; init; }

    internal int? NominalTierHz { get; init; }

    internal double? AverageHz { get; init; }

    internal double? PeakHz { get; init; }

    internal int ReadingCount { get; init; }

    internal int ReadingsPerDot { get; init; } = 1;

    internal double WithinTenPercentRatio { get; init; }

    internal int[] Bins { get; init; } = new int[PollingRateTracker.BinCount];

    internal int[] LitDots { get; init; } = new int[PollingRateTracker.BinCount];
}

internal sealed class PollingRateTracker
{
    internal const int BinCount = 40;
    internal const int MaxRows = 7;
    internal static readonly int[] StandardTiers = [125, 250, 500, 1000, 2000, 4000, 8000];

    private const int RingCapacity = 32768;
    private const int MaxStoredReadings = 4000;

    private readonly long _frequency;
    private readonly long _windowTicks;
    private readonly long _maxGapTicks;
    private readonly long _minSpanTicks;
    private readonly long _minBurstSpanTicks;
    private readonly long _staleLiveTicks;
    private readonly long _physicalGraceTicks;

    private volatile bool _isMeasuring;
    private int _hasStoppedPendingFlush;
    private int _hasPhysicalTick;
    private long _lastPhysicalTick;

    private readonly object _ringLock = new();
    private readonly long[] _ring = new long[RingCapacity];
    private int _ringHead;
    private int _ringCount;

    private readonly object _stateLock = new();
    private readonly long[] _drainScratch = new long[RingCapacity];
    private readonly double[] _readings = new double[MaxStoredReadings];
    private int _readingHead;
    private int _readingCount;

    private bool _hasWindow;
    private long _windowStartTick;
    private bool _hasLastSample;
    private long _lastSampleTick;
    private long _windowActiveTicks;
    private int _windowActiveIntervals;
    private double? _lastNonZeroHz;

    internal PollingRateTracker(long frequency)
    {
        if (frequency <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frequency));
        }

        _frequency = frequency;
        _windowTicks = Math.Max(1, frequency / 10);
        _maxGapTicks = Math.Max(1, frequency / 20);
        _minSpanTicks = Math.Max(1, frequency / 100);
        _minBurstSpanTicks = Math.Max(1, frequency / 500);
        _staleLiveTicks = Math.Max(1, frequency * 6 / 10);
        _physicalGraceTicks = Math.Max(1, frequency / 2);
    }

    internal bool IsMeasuring => _isMeasuring;

    internal void Start(long nowTimestamp)
    {
        _ = nowTimestamp;
        lock (_stateLock)
        {
            lock (_ringLock)
            {
                _ringHead = 0;
                _ringCount = 0;
            }

            _readingHead = 0;
            _readingCount = 0;
            _hasWindow = false;
            _windowStartTick = 0;
            _hasLastSample = false;
            _lastSampleTick = 0;
            _windowActiveTicks = 0;
            _windowActiveIntervals = 0;
            _lastNonZeroHz = null;
            Volatile.Write(ref _hasPhysicalTick, 0);
            Volatile.Write(ref _lastPhysicalTick, 0);
            Volatile.Write(ref _hasStoppedPendingFlush, 0);
            _isMeasuring = true;
        }
    }

    internal void Stop()
    {
        // Lock-free so it is safe to call from the low-level keyboard hook.
        _isMeasuring = false;
        Volatile.Write(ref _hasStoppedPendingFlush, 1);
    }

    internal void Reset()
    {
        lock (_stateLock)
        {
            lock (_ringLock)
            {
                _ringHead = 0;
                _ringCount = 0;
            }

            _readingHead = 0;
            _readingCount = 0;
            _hasWindow = false;
            _windowStartTick = 0;
            _hasLastSample = false;
            _lastSampleTick = 0;
            _windowActiveTicks = 0;
            _windowActiveIntervals = 0;
            _lastNonZeroHz = null;
            Volatile.Write(ref _hasPhysicalTick, 0);
            Volatile.Write(ref _lastPhysicalTick, 0);
            Volatile.Write(ref _hasStoppedPendingFlush, 0);
        }
    }

    internal void RecordRawMove(long timestamp, bool isPhysical)
    {
        if (!_isMeasuring)
        {
            return;
        }

        if (isPhysical)
        {
            Volatile.Write(ref _lastPhysicalTick, timestamp);
            Volatile.Write(ref _hasPhysicalTick, 1);
        }
        else if (Volatile.Read(ref _hasPhysicalTick) != 0)
        {
            long lastPhys = Volatile.Read(ref _lastPhysicalTick);
            if ((timestamp - lastPhys) < _physicalGraceTicks)
            {
                return;
            }
        }

        lock (_ringLock)
        {
            if (_ringCount == RingCapacity)
            {
                _ring[_ringHead] = timestamp;
                _ringHead = (_ringHead + 1) % RingCapacity;
            }
            else
            {
                int tail = (_ringHead + _ringCount) % RingCapacity;
                _ring[tail] = timestamp;
                _ringCount++;
            }
        }
    }

    internal PollingRateSnapshot GetSnapshot(long nowTimestamp)
    {
        lock (_stateLock)
        {
            int drained = 0;
            lock (_ringLock)
            {
                if (_ringCount > 0)
                {
                    drained = _ringCount;
                    int firstPart = Math.Min(drained, RingCapacity - _ringHead);
                    Array.Copy(_ring, _ringHead, _drainScratch, 0, firstPart);
                    if (drained > firstPart)
                    {
                        Array.Copy(_ring, 0, _drainScratch, firstPart, drained - firstPart);
                    }

                    _ringHead = 0;
                    _ringCount = 0;
                }
            }

            for (int i = 0; i < drained; i++)
            {
                ProcessTimestamp(_drainScratch[i]);
            }

            bool measuring = _isMeasuring;
            if (_hasWindow && (!measuring || Volatile.Read(ref _hasStoppedPendingFlush) != 0 || (_hasLastSample && (nowTimestamp - _lastSampleTick) > _maxGapTicks)))
            {
                FlushWindow();
                _hasWindow = false;
                _windowStartTick = 0;
                _windowActiveTicks = 0;
                _windowActiveIntervals = 0;
                if (!measuring)
                {
                    Volatile.Write(ref _hasStoppedPendingFlush, 0);
                }
            }
            else if (!measuring)
            {
                Volatile.Write(ref _hasStoppedPendingFlush, 0);
            }

            if (_readingCount == 0)
            {
                return new PollingRateSnapshot
                {
                    IsMeasuring = measuring,
                };
            }

            int count = _readingCount;
            double sum = 0;
            double peak = 0;
            double[] sorted = ArrayPool<double>.Shared.Rent(count);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    double hz = _readings[(_readingHead + i) % MaxStoredReadings];
                    sorted[i] = hz;
                    sum += hz;
                    if (hz > peak)
                    {
                        peak = hz;
                    }
                }

                sorted.AsSpan(0, count).Sort();
                int p90Index = (int)Math.Floor(0.90 * (count - 1));
                int nominalTier = SnapToNominalTier(sorted[p90Index]);

                var bins = new int[BinCount];
                int withinCount = 0;
                for (int i = 0; i < count; i++)
                {
                    double hz = sorted[i];
                    double devPct = (hz - nominalTier) * 100.0 / nominalTier;
                    bool within10 = Math.Abs(devPct) <= 10.0;
                    if (within10)
                    {
                        withinCount++;
                    }

                    int bin = (int)Math.Floor(devPct + 20.0);
                    if (within10)
                    {
                        bin = Math.Clamp(bin, 10, 29);
                    }
                    else if (devPct < -10.0)
                    {
                        bin = Math.Clamp(bin, 0, 9);
                    }
                    else
                    {
                        bin = Math.Clamp(bin, 30, BinCount - 1);
                    }

                    bins[bin]++;
                }

                int maxBin = bins.Max();
                int perDot = Math.Max(1, (maxBin + MaxRows - 1) / MaxRows);
                var litDots = new int[BinCount];
                for (int i = 0; i < BinCount; i++)
                {
                    litDots[i] = bins[i] == 0 ? 0 : Math.Min(MaxRows, (bins[i] + perDot - 1) / perDot);
                }

                double? currentHz = measuring && _hasLastSample && (nowTimestamp - _lastSampleTick) > _staleLiveTicks
                    ? 0.0
                    : _lastNonZeroHz;

                return new PollingRateSnapshot
                {
                    IsMeasuring = measuring,
                    CurrentHz = currentHz,
                    NominalTierHz = nominalTier,
                    AverageHz = sum / count,
                    PeakHz = peak,
                    ReadingCount = count,
                    ReadingsPerDot = perDot,
                    WithinTenPercentRatio = withinCount / (double)count,
                    Bins = bins,
                    LitDots = litDots,
                };
            }
            finally
            {
                ArrayPool<double>.Shared.Return(sorted);
            }
        }
    }

    internal static int SnapToNominalTier(double hz)
    {
        for (int i = 0; i < StandardTiers.Length - 1; i++)
        {
            double midpoint = Math.Sqrt((double)StandardTiers[i] * StandardTiers[i + 1]);
            if (hz < midpoint)
            {
                return StandardTiers[i];
            }
        }

        return StandardTiers[^1];
    }

    private void ProcessTimestamp(long ts)
    {
        if (_hasLastSample && ts < _lastSampleTick)
        {
            ts = _lastSampleTick;
        }

        if (!_hasWindow)
        {
            _hasWindow = true;
            _windowStartTick = ts;
            _hasLastSample = true;
            _lastSampleTick = ts;
            _windowActiveTicks = 0;
            _windowActiveIntervals = 0;
            return;
        }

        long dt = ts - _lastSampleTick;
        long span = ts - _windowStartTick;
        if (span >= _windowTicks)
        {
            if (dt <= _maxGapTicks && span <= _windowTicks + _maxGapTicks)
            {
                _windowActiveTicks += dt;
                _windowActiveIntervals++;
            }

            FlushWindow();
            _windowStartTick = ts;
            _lastSampleTick = ts;
            _windowActiveTicks = 0;
            _windowActiveIntervals = 0;
        }
        else
        {
            if (dt <= _maxGapTicks)
            {
                _windowActiveTicks += dt;
                _windowActiveIntervals++;
            }

            _lastSampleTick = ts;
        }
    }

    private void FlushWindow()
    {
        bool valid = (_windowActiveIntervals >= 2 && _windowActiveTicks >= _minSpanTicks) ||
                     (_windowActiveIntervals >= 8 && _windowActiveTicks >= _minBurstSpanTicks);
        if (!valid)
        {
            return;
        }

        double hz = _windowActiveIntervals * (double)_frequency / _windowActiveTicks;
        if (hz < 10.0 || hz > 16000.0)
        {
            return;
        }

        if (_readingCount == MaxStoredReadings)
        {
            _readings[_readingHead] = hz;
            _readingHead = (_readingHead + 1) % MaxStoredReadings;
        }
        else
        {
            int tail = (_readingHead + _readingCount) % MaxStoredReadings;
            _readings[tail] = hz;
            _readingCount++;
        }

        _lastNonZeroHz = hz;
    }
}

internal static class PollingRateMonitor
{
    private static readonly PollingRateTracker Tracker = new(Stopwatch.Frequency);

    internal static bool IsMeasuring => Tracker.IsMeasuring;

    internal static void Start() => Tracker.Start(Stopwatch.GetTimestamp());

    internal static void Stop() => Tracker.Stop();

    internal static void Reset() => Tracker.Reset();

    internal static void RecordRawMove(long timestamp, bool isPhysical) => Tracker.RecordRawMove(timestamp, isPhysical);

    internal static PollingRateSnapshot GetSnapshot() => Tracker.GetSnapshot(Stopwatch.GetTimestamp());
}
