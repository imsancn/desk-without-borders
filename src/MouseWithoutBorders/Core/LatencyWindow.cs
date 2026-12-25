using System;
using System.Buffers;
using System.Diagnostics;
using System.Threading;

namespace MouseWithoutBorders.Core;

internal readonly record struct LatencySnapshot(int Count, int OverOneMs, double P50, double P95, double P99, double Max);

// Only durations are stored. A concurrent snapshot may see either side of
// a slot replacement, but recording never waits for the sampler or sorting.
internal sealed class LatencyWindow
{
    internal const int Capacity = 4096;
    private long[] samples = new long[Capacity];
    private int next;

    internal void Record(long ticks)
    {
        int index = (Interlocked.Increment(ref next) - 1) & (Capacity - 1);
        // Zero is an unused slot. A measurement of zero ticks is valid.
        Volatile.Write(ref Volatile.Read(ref samples)[index], Math.Max(0, ticks) + 1);
    }

    internal void Reset() => Volatile.Write(ref samples, new long[Capacity]);

    internal LatencySnapshot Snapshot()
    {
        var source = Volatile.Read(ref samples);
        var copy = ArrayPool<long>.Shared.Rent(Capacity);
        try
        {
            int count = 0;
            int slow = 0;
            for (int i = 0; i < source.Length; i++)
            {
                long value = Volatile.Read(ref source[i]) - 1;
                if (value >= 0)
                {
                    copy[count++] = value;
                    if (value > Stopwatch.Frequency / 1000)
                    {
                        slow++;
                    }
                }
            }

            if (count == 0)
            {
                return default;
            }

            copy.AsSpan(0, count).Sort();
            double Percentile(int p) => copy[((p * count + 99) / 100) - 1] * 1000.0 / Stopwatch.Frequency;
            return new LatencySnapshot(count, slow, Percentile(50), Percentile(95), Percentile(99), Percentile(100));
        }
        finally
        {
            ArrayPool<long>.Shared.Return(copy);
        }
    }
}
