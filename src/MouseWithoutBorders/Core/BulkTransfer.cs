using System;
using System.Diagnostics;
using System.Threading;

namespace MouseWithoutBorders.Core;

// The 15100 paths are long synchronous operations. Bound both thread count
// and lifetime; a stalled transfer must not occupy a message or pool thread.
internal static class BulkTransfer
{
    private static readonly SemaphoreSlim Slots = new(2 * MachineStuff.MAX_MACHINE);

    internal static bool TryStart(string name, CancellationToken lifetime, Action work)
    {
        if (lifetime.IsCancellationRequested || !Slots.Wait(0))
        {
            return false;
        }

        try
        {
            var worker = new System.Threading.Thread(() =>
            {
                try
                {
                    // Service-mode file access uses explicit logged-on-user
                    // impersonation. Never propagate it to subsequent tasks.
                    using var flow = ExecutionContext.SuppressFlow();
                    Thread.UpdateThreads(Thread.CurrentThread);
                    work();
                }
                catch (Exception error) when (Clipboard.IsConnectionCancellation(error, lifetime))
                {
                    Logger.LogDebug("Bulk transfer canceled.");
                }
                catch (Exception error)
                {
                    Logger.Log(error);
                }
                finally
                {
                    Slots.Release();
                }
            })
            {
                Name = name,
                IsBackground = true,
                Priority = LatencyOptions.PrioritizeInput ? ThreadPriority.BelowNormal : ThreadPriority.Normal,
            };
            worker.UnsafeStart();
            return true;
        }
        catch
        {
            Slots.Release();
            throw;
        }
    }
}

// Only the payload sender paces. A write that has already blocked consumes
// its own time budget. Charge actual bytes, never one timer tick per chunk.
internal sealed class TransferPacer(PeerSession peer, CancellationToken lifetime)
{
    internal const int QuietMs = 150;
    private const int SampleMs = 125;
    private const int MiB = 1024 * 1024;
    private const int InitialRate = 8 * MiB;
    private const int MinimumRate = MiB / 2;
    private const int MaximumRate = 64 * MiB;
    private readonly long start = Stopwatch.GetTimestamp();
    private double next;
    private double windowStart;
    private long windowBytes;
    private double measuredRate;
    private double rate;
    private bool wasActive;
    private bool pressure;

    internal void BeforeWrite(int bytes)
    {
        lifetime.ThrowIfCancellationRequested();
        if (!LatencyOptions.PaceTransfers || peer == null)
        {
            return;
        }

        long now = Environment.TickCount64;
        long activeFor = QuietMs - (now - peer.LastInput);
        int delay = Schedule(Stopwatch.GetElapsedTime(start).TotalMilliseconds, bytes,
            activeFor > 0, now - peer.LastDelay < SampleMs);
        if (delay > 0 && lifetime.WaitHandle.WaitOne((int)Math.Min(delay, activeFor)))
        {
            lifetime.ThrowIfCancellationRequested();
        }
    }

    internal int Schedule(double nowMs, int bytes, bool active, bool delayed)
    {
        double elapsed = nowMs - windowStart;
        if (elapsed >= SampleMs)
        {
            double sample = windowBytes * 1000.0 / elapsed;
            if (!wasActive && sample > 0)
            {
                measuredRate = measuredRate == 0 ? sample : (measuredRate + sample) / 2;
            }
            else if (wasActive)
            {
                if (pressure || delayed)
                {
                    rate = Math.Max(MinimumRate, rate * 0.65);
                }
                else if (sample < rate * 0.75)
                {
                    rate = Math.Max(MinimumRate, sample * 0.85);
                }
                else
                {
                    rate = Math.Min(MaximumRate, rate * 1.12);
                }
            }

            windowStart = nowMs;
            windowBytes = 0;
            pressure = false;
        }

        windowBytes += bytes;
        if (!active)
        {
            wasActive = false;
            next = nowMs;
            return 0;
        }

        if (!wasActive)
        {
            wasActive = true;
            rate = measuredRate > 0 ? Math.Clamp(measuredRate * 0.70, MinimumRate, MaximumRate) : InitialRate;
            next = nowMs;
        }

        pressure |= delayed;
        // Keep at most one coarse Windows timer tick of credit after a late
        // wake-up. Short delays accumulate until an actual wait is worthwhile.
        double due = Math.Max(next, nowMs - 16);
        next = due + bytes * 1000.0 / rate;
        double ahead = due - nowMs;
        return ahead < 3 ? 0 : (int)Math.Min(QuietMs, Math.Ceiling(ahead));
    }
}
