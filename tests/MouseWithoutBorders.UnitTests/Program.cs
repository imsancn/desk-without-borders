using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Settings.UI.Library.Utilities;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using Clipboard = MouseWithoutBorders.Core.Clipboard;
using AppSettings = MouseWithoutBorders.Class.Settings;

namespace MouseWithoutBorders.UnitTests;

// Offline, no UI, SendInput, user config, real clipboard or network required.
internal static partial class Program
{
    private static int Main(string[] args)
    {
        Action[] tests =
        [
            WireLayout, InputLayout, InputEcho, PeerDeduplication, ClipboardInterleaving, ClipboardBoundaries,
            ClipboardText, PendingClipboard, BlockedSettingsWriter, FailedSettingsWriter, ReloadSettings, DispatchOrder, MergeBoundaries,
            SlowPeerIsolation, ExpiredInput, UnknownWrite, QueueExhaustion, ClipboardScheduling, StickyRoutingAndRelease,
            BroadcastGesture, PinnedControl, FirstEventAfterSwitch, ExplorerDragRelease, ScreenEdges, ScreenMatrix, MatrixPublication,
            BufferedCuts, BurstDrain, TruncatedRecord, InterleavedMessageStream, LegacyClipboardReader, PasteOrdering,
            MoveBatchOrder, MoveBatchEdges, MoveBatchSubmission, MoveBatchPartialRead, MoveBatchBacklog, MoveBatchAbsoluteCoalescing, MoveBatchRetirementAndContention, QueuedMoveRecords,
            BulkPayloads, BulkCommitAndCancellation, PacingBudget, BulkWorkerIsolation,
            LatestUiOnly, MessageSocketOptions, LatencyPercentiles, DiagnosticIntervals, PollingRateMeasurement, IcmpFirewallRuleMatching,
            FileTransferCachePathTests, TransferProgressTests, DiagnosticsRttFallback, StartupManagerTests,
            TcpFirewallRuleMatching, UpdateCheckerTests,
        ];

        if (args.Contains("--stress"))
        {
            Console.WriteLine($"Stress: send={LatencyOptions.TuneSendBuffer}, buffers={LatencyOptions.TuneBuffers}, pacing={LatencyOptions.PaceTransfers}, priority={LatencyOptions.PrioritizeInput}, rxBatch={LatencyOptions.BatchReceivedMoves}, txBatch={LatencyOptions.BatchQueuedMoves}");
            tests = [.. tests, LoopbackIdentification, LoopbackCrossTraffic, LoopbackTransfers, LoopbackClipboardMulticast, LoopbackStalledReader];
        }

        int failed = 0;
        foreach (Action test in tests)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"FAIL {test.Method.Name} {ex}");
                failed++;
            }
        }

        Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool condition, string reason = null)
    {
        if (!condition)
        {
            throw new InvalidOperationException(reason ?? "Unexpected result");
        }
    }

    private static void LatencyPercentiles()
    {
        var samples = new LatencyWindow();
        Check(samples.Snapshot() == default);
        long ms = System.Diagnostics.Stopwatch.Frequency / 1000;
        for (int i = 99; i >= 0; i--)
        {
            samples.Record(ms * i);
        }

        var first = samples.Snapshot();
        Check(first.Count == 100 && first.OverOneMs == 98);
        Check(first.P50 == 49 && first.P95 == 94 && first.P99 == 98 && first.Max == 99);
        Parallel.For(0, LatencyWindow.Capacity, _ => samples.Record(0));
        var wrapped = samples.Snapshot();
        Check(wrapped.Count == LatencyWindow.Capacity && wrapped.OverOneMs == 0 && wrapped.Max == 0);
        samples.Reset();
        Check(samples.Snapshot() == default && first.Count == 100);
    }

    private static void PollingRateMeasurement()
    {
        // 1. Tier snapping including geometric midpoints.
        Check(PollingRateTracker.SnapToNominalTier(90) == 125);
        Check(PollingRateTracker.SnapToNominalTier(125) == 125);
        Check(PollingRateTracker.SnapToNominalTier(Math.Sqrt(125 * 250) - 1) == 125);
        Check(PollingRateTracker.SnapToNominalTier(Math.Sqrt(125 * 250) + 1) == 250);
        Check(PollingRateTracker.SnapToNominalTier(500) == 500);
        Check(PollingRateTracker.SnapToNominalTier(1000) == 1000);
        Check(PollingRateTracker.SnapToNominalTier(2000) == 2000);
        Check(PollingRateTracker.SnapToNominalTier(4000) == 4000);
        Check(PollingRateTracker.SnapToNominalTier(8000) == 8000);
        Check(PollingRateTracker.SnapToNominalTier(10000) == 8000);

        const long freq = 10_000_000; // 10 MHz synthetic clock (100 ns/tick)
        static long FeedWindow(PollingRateTracker tracker, long start, double hz, int durationMs, bool isPhysical = true)
        {
            long step = (long)Math.Round(freq / hz);
            int count = Math.Max(3, (int)Math.Floor(durationMs * hz / 1000.0));
            long t = start;
            for (int i = 0; i <= count; i++)
            {
                tracker.RecordRawMove(t, isPhysical);
                t += step;
            }

            return t;
        }

        // 2. Accurate rate detection across standard tiers.
        foreach (int targetHz in new[] { 125, 500, 1000, 4000, 8000 })
        {
            var tracker = new PollingRateTracker(freq);
            tracker.Start(0);
            long t = FeedWindow(tracker, 0, targetHz, 350);
            var snap = tracker.GetSnapshot(t);
            Check(snap.ReadingCount > 0, $"No readings at {targetHz} Hz");
            Check(snap.NominalTierHz == targetHz, $"Expected tier {targetHz}, got {snap.NominalTierHz}");
            Check(snap.AverageHz.HasValue && Math.Abs(snap.AverageHz.Value - targetHz) <= targetHz * 0.03,
                $"Expected avg ~{targetHz}, got {snap.AverageHz}");
            Check(snap.WithinTenPercentRatio >= 0.99, $"Expected ~100% within ±10% at {targetHz} Hz");
        }

        // 3. Screenshot scenario: 30 slow (~140 Hz) windows + 10 nominal (500 Hz) windows.
        {
            var tracker = new PollingRateTracker(freq);
            tracker.Start(0);
            long t = 0;
            for (int i = 0; i < 30; i++)
            {
                t = FeedWindow(tracker, t, 140.0, 90);
                t += freq * 60 / 1000; // 60 ms pause flushes window cleanly
            }

            for (int i = 0; i < 10; i++)
            {
                t = FeedWindow(tracker, t, 500.0, 90);
                t += freq * 60 / 1000;
            }

            var snap = tracker.GetSnapshot(t);
            Check(snap.ReadingCount == 40, $"Expected 40 readings, got {snap.ReadingCount}");
            Check(snap.NominalTierHz == 500, $"Expected tier 500, got {snap.NominalTierHz}");
            Check(Math.Abs(snap.WithinTenPercentRatio - 0.25) < 0.001, $"Expected 25% within ±10%, got {snap.WithinTenPercentRatio}");
            Check(snap.Bins[0] == 30, $"Expected 30 readings in bin 0, got {snap.Bins[0]}");
            int inRangeSum = 0;
            for (int b = 10; b <= 29; b++)
            {
                inRangeSum += snap.Bins[b];
            }

            Check(inRangeSum == 10, $"Expected 10 readings in bins 10..29, got {inRangeSum}");
            Check(snap.ReadingsPerDot == Math.Max(1, (snap.Bins.Max() + PollingRateTracker.MaxRows - 1) / PollingRateTracker.MaxRows));
            Check(snap.LitDots.All(d => d >= 0 && d <= PollingRateTracker.MaxRows));
            Check(snap.LitDots[0] > 0 && snap.LitDots[20] > 0);
        }

        // 4. Pause exclusion (> 50 ms gap doesn't deflate Hz) & stationary timeout (> 600 ms sets CurrentHz = 0).
        {
            var tracker = new PollingRateTracker(freq);
            tracker.Start(0);
            long t = FeedWindow(tracker, 0, 1000.0, 40);
            t += freq * 120 / 1000; // 120 ms idle pause
            t = FeedWindow(tracker, t, 1000.0, 40);
            var activeSnap = tracker.GetSnapshot(t);
            Check(activeSnap.ReadingCount >= 1);
            Check(activeSnap.AverageHz.HasValue && Math.Abs(activeSnap.AverageHz.Value - 1000.0) <= 30.0,
                $"Idle gap deflated Hz to {activeSnap.AverageHz}");
            Check(activeSnap.CurrentHz.HasValue && activeSnap.CurrentHz.Value > 900.0);

            var idleSnap = tracker.GetSnapshot(t + freq * 700 / 1000);
            Check(idleSnap.CurrentHz == 0.0, $"Expected 0 Hz after idle timeout, got {idleSnap.CurrentHz}");
            Check(idleSnap.Bins[0] == 0 && idleSnap.AverageHz.HasValue && Math.Abs(idleSnap.AverageHz.Value - 1000.0) <= 30.0,
                "Stationary timeout must not emit 0 Hz bin");
            var laterIdleSnap = tracker.GetSnapshot(t + freq * 2);
            Check(laterIdleSnap.CurrentHz == 0.0 && laterIdleSnap.ReadingCount == idleSnap.ReadingCount,
                "Continued idle polling must not emit additional readings");
        }

        // 5. Physical mouse priority over injected moves & fallback after > 500 ms.
        {
            var tracker = new PollingRateTracker(freq);
            tracker.Start(0);
            long t = FeedWindow(tracker, 0, 500.0, 120, isPhysical: true);
            // Injected moves within 500 ms grace window must be ignored.
            long injEnd = FeedWindow(tracker, t + freq * 100 / 1000, 1000.0, 120, isPhysical: false);
            var snap1 = tracker.GetSnapshot(injEnd);
            Check(snap1.NominalTierHz == 500, $"Injected moves broke physical priority: tier={snap1.NominalTierHz}");

            // After > 500 ms without physical input, remote injected moves are accepted.
            var trackerRemote = new PollingRateTracker(freq);
            trackerRemote.Start(0);
            long rStart = freq;
            long rEnd = FeedWindow(trackerRemote, rStart, 1000.0, 220, isPhysical: false);
            var snapRemote = trackerRemote.GetSnapshot(rEnd);
            Check(snapRemote.ReadingCount > 0 && snapRemote.NominalTierHz == 1000,
                $"Expected remote injected fallback at 1000 Hz, got count={snapRemote.ReadingCount}, tier={snapRemote.NominalTierHz}");

            // After physical input stops for > 500 ms on tracker, injected moves are accepted.
            long tAfterGrace = t + freq * 600 / 1000;
            long tFallbackEnd = FeedWindow(tracker, tAfterGrace, 2000.0, 150, isPhysical: false);
            var snapAfter = tracker.GetSnapshot(tFallbackEnd);
            Check(snapAfter.PeakHz.HasValue && snapAfter.PeakHz.Value > 1800.0,
                $"Expected injected fallback after grace period, peak={snapAfter.PeakHz}");
        }

        // 6. Stop() freezes CurrentHz to last non-zero reading & ignores subsequent events; Reset() keeps IsMeasuring.
        {
            var tracker = new PollingRateTracker(freq);
            tracker.Start(0);
            long t = FeedWindow(tracker, 0, 500.0, 200);
            var beforeStop = tracker.GetSnapshot(t);
            Check(beforeStop.IsMeasuring && beforeStop.CurrentHz.HasValue && beforeStop.CurrentHz.Value > 400.0);

            tracker.Stop();
            int countAtStop = tracker.GetSnapshot(t + freq).ReadingCount;
            double? frozenHz = tracker.GetSnapshot(t + freq).CurrentHz;
            Check(!tracker.IsMeasuring);
            Check(frozenHz.HasValue && frozenHz.Value > 400.0, $"Stop() should freeze last non-zero Hz, got {frozenHz}");

            // Events after Stop() must be ignored.
            long t2 = FeedWindow(tracker, t + freq * 2, 2000.0, 200);
            var afterIgnored = tracker.GetSnapshot(t2);
            Check(afterIgnored.ReadingCount == countAtStop, "Events after Stop() must be ignored");
            Check(afterIgnored.CurrentHz == frozenHz);

            // Reset() clears readings while keeping IsMeasuring unchanged.
            tracker.Start(t2);
            long t3 = FeedWindow(tracker, t2, 1000.0, 150);
            Check(tracker.GetSnapshot(t3).ReadingCount > 0 && tracker.IsMeasuring);
            tracker.Reset();
            var resetSnap = tracker.GetSnapshot(t3);
            Check(resetSnap.IsMeasuring, "Reset() must preserve IsMeasuring");
            Check(resetSnap.ReadingCount == 0 && resetSnap.CurrentHz == null && resetSnap.NominalTierHz == null);
        }
    }

    private static void IcmpFirewallRuleMatching()
    {
        // CLI command parsing
        Check(FirewallHelper.TryParseCliCommand("SetIcmpFirewall:1", out bool en1) && en1);
        Check(FirewallHelper.TryParseCliCommand("seticmpfirewall:0", out bool en0) && !en0);
        Check(!FirewallHelper.TryParseCliCommand("SetIcmpFirewall:2", out _));
        Check(!FirewallHelper.TryParseCliCommand("ServiceStart", out _));
        Check(!FirewallHelper.TryParseCliCommand(null, out _));

        // Positive rule matches
        Check(FirewallHelper.IsTargetIcmpEchoInRule("文件和打印机共享(回显请求 - ICMPv4-In)", "@FirewallAPI.dll,-28502", 1, 1, 1, "8:*"));
        Check(FirewallHelper.IsTargetIcmpEchoInRule("File and Printer Sharing (Echo Request - ICMPv4-In)", "@FirewallAPI.dll,-28502", 1, 1, 1, "8:*"));
        Check(FirewallHelper.IsTargetIcmpEchoInRule("檔案及印表機共用 (回應要求 - ICMPv4-In)", "檔案及印表機共用", 1, 1, 1, "8:*"));
        Check(FirewallHelper.IsTargetIcmpEchoInRule(FirewallHelper.FallbackRuleName, string.Empty, 1, 1, 1, "8"));

        // ICMPv6 positive rule matches
        Check(FirewallHelper.IsTargetIcmpV6EchoInRule("文件和打印机共享(回显请求 - ICMPv6-In)", "@FirewallAPI.dll,-28502", 58, 1, 1, "128:*"));
        Check(FirewallHelper.IsTargetIcmpV6EchoInRule("File and Printer Sharing (Echo Request - ICMPv6-In)", "@FirewallAPI.dll,-28502", 58, 1, 1, "128:*"));
        Check(FirewallHelper.IsTargetIcmpV6EchoInRule("檔案及印表機共用 (回應要求 - ICMPv6-In)", "檔案及印表機共用", 58, 1, 1, "128:*"));
        Check(FirewallHelper.IsTargetIcmpV6EchoInRule(FirewallHelper.FallbackRuleNameV6, string.Empty, 58, 1, 1, "128"));
        Check(FirewallHelper.IsAnyTargetIcmpEchoInRule("文件和打印机共享(回显请求 - ICMPv4-In)", "@FirewallAPI.dll,-28502", 1, 1, 1, "8:*"));
        Check(FirewallHelper.IsAnyTargetIcmpEchoInRule("文件和打印机共享(回显请求 - ICMPv6-In)", "@FirewallAPI.dll,-28502", 58, 1, 1, "128:*"));

        // Negative rule matches
        Check(!FirewallHelper.IsTargetIcmpEchoInRule("文件和打印机共享(回显请求 - ICMPv6-In)", "@FirewallAPI.dll,-28502", 58, 1, 1, "128:*"));
        Check(!FirewallHelper.IsTargetIcmpEchoInRule("文件和打印机共享(回显请求 - ICMPv4-Out)", "@FirewallAPI.dll,-28502", 1, 2, 1, "8:*"));
        Check(!FirewallHelper.IsTargetIcmpEchoInRule("文件和打印机共享(回显请求 - ICMPv4-In)", "@FirewallAPI.dll,-28502", 1, 1, 0, "8:*"));
        Check(!FirewallHelper.IsTargetIcmpEchoInRule("文件和打印机共享(回显请求 - ICMPv4-In)", "@FirewallAPI.dll,-28502", 1, 1, 1, "3:*"));
        Check(!FirewallHelper.IsTargetIcmpEchoInRule("核心网络诊断 - ICMP 目标不可达(ICMPv4-In)", "@FirewallAPI.dll,-25000", 1, 1, 1, "8:*"));
        Check(!FirewallHelper.IsTargetIcmpV6EchoInRule("文件和打印机共享(回显请求 - ICMPv6-Out)", "@FirewallAPI.dll,-28502", 58, 2, 1, "128:*"));
        Check(!FirewallHelper.IsTargetIcmpV6EchoInRule("文件和打印机共享(回显请求 - ICMPv6-In)", "@FirewallAPI.dll,-28502", 58, 1, 0, "128:*"));
        Check(!FirewallHelper.IsTargetIcmpV6EchoInRule("文件和打印机共享(回显请求 - ICMPv6-In)", "@FirewallAPI.dll,-28502", 58, 1, 1, "129:*"));
        Check(!FirewallHelper.IsTargetIcmpV6EchoInRule("核心网络诊断 - ICMP 回显请求(ICMPv6-In)", "@FirewallAPI.dll,-27000", 58, 1, 1, "128:*"));
        Check(!FirewallHelper.IsAnyTargetIcmpEchoInRule("核心网络诊断 - ICMP 回显请求(ICMPv6-In)", "@FirewallAPI.dll,-27000", 58, 1, 1, "128:*"));

        // Profile activity check
        Check(!FirewallHelper.IsRuleActiveForProfiles(false, int.MaxValue, 2));
        Check(FirewallHelper.IsRuleActiveForProfiles(true, 2, 2));
        Check(!FirewallHelper.IsRuleActiveForProfiles(true, 2, 4));
        Check(FirewallHelper.IsRuleActiveForProfiles(true, int.MaxValue, 4));
        Check(FirewallHelper.IsRuleActiveForProfiles(true, 2, 0));
    }

    private static void DiagnosticsRttFallback()
    {
        var linkLocal = System.Net.IPAddress.Parse("fe80::1234:5678:9abc:def0");
        var globalV6 = System.Net.IPAddress.Parse("2001:db8::1");
        var mappedV4 = System.Net.IPAddress.Parse("::ffff:192.168.22.17");
        var ipv4 = System.Net.IPAddress.Parse("192.168.22.17");

        var ordered = PerformanceDiagnostics.OrderPingCandidates(
        [
            null,
            System.Net.IPAddress.Any,
            System.Net.IPAddress.IPv6Any,
            System.Net.IPAddress.Loopback,
            System.Net.IPAddress.IPv6Loopback,
            linkLocal,
            globalV6,
            mappedV4,
            ipv4,
        ]);

        Check(ordered.Count == 3, $"Expected 3 unique candidates, got {ordered.Count}");
        Check(ordered[0].Equals(ipv4), $"Expected IPv4 first, got {ordered[0]}");
        Check(ordered[1].Equals(globalV6), $"Expected global IPv6 second, got {ordered[1]}");
        Check(ordered[2].Equals(linkLocal), $"Expected link-local IPv6 third, got {ordered[2]}");

        var restrictedPing = new PerformanceDiagnostics.PingSnapshot
        {
            LastRttMs = null,
            Status = "ICMP 未响应",
            IsIcmpRestricted = true,
        };
        var tcpStats = new PerformanceDiagnostics.TcpRttSnapshot
        {
            LastRttMs = 3.5,
            AvgRttMs = 3.2,
            MaxRttMs = 5.1,
            JitterMs = 0.8,
        };

        var fallback = PerformanceDiagnostics.ResolveRtt(restrictedPing, tcpStats);
        Check(fallback.IsTcpFallback && fallback.LastRttMs == 3.5 && fallback.MaxRttMs == 5.1 && fallback.JitterMs == 0.8);

        var okPing = new PerformanceDiagnostics.PingSnapshot
        {
            LastRttMs = 2.0,
            AvgRttMs = 2.1,
            MaxRttMs = 4.0,
            JitterMs = 0.4,
            Status = "正常",
        };
        var recovered = PerformanceDiagnostics.ResolveRtt(okPing, tcpStats);
        Check(!recovered.IsTcpFallback && recovered.LastRttMs == 2.0 && recovered.MaxRttMs == 4.0 && recovered.JitterMs == 0.4);

        var none = PerformanceDiagnostics.ResolveRtt(restrictedPing, default);
        Check(!none.LastRttMs.HasValue && none.IsIcmpRestricted && !none.IsTcpFallback);
    }

    private static void WireLayout()
    {
        Check(Marshal.SizeOf<DATA>() == 64 && Marshal.SizeOf<MessagePacket>() == 64);
        var data = new DATA { Id = int.MinValue, Src = (ID)123, Des = ID.ALL, MachineName = "DWB-TEST" };
        data.Md = new MOUSEDATA { X = -100015, Y = 100065, WheelDelta = -120, dwFlags = WM.WM_MOUSEMOVE };
        foreach (PackageType type in new[] { PackageType.Mouse, PackageType.Keyboard, PackageType.Heartbeat, PackageType.ClipboardImage, PackageType.Matrix | PackageType.MatrixSwapFlag, PackageType.NextMachine })
        {
            data.Type = type;
            if (type == PackageType.Keyboard)
            {
                data.DateTime = 0x1_0000_0001L;
                data.Kd = new KEYBDDATA { wVk = 65, dwFlags = 128 };
            }

            int length = type is PackageType.Mouse or PackageType.Keyboard or PackageType.NextMachine ? 32 : 64;
            byte[] expected = new byte[64];
            var pinned = GCHandle.Alloc(expected, GCHandleType.Pinned);
            try
            {
                Marshal.StructureToPtr(data, pinned.AddrOfPinnedObject(), false);
            }
            finally
            {
                pinned.Free();
            }

            byte[] actual = new byte[64];
            Array.Fill(actual, (byte)0xA5);
            MessagePacket snapshot = data.Packet;
            data.Id++;
            Check(snapshot.WriteTo(actual) == length);
            Check(expected.AsSpan(0, length).SequenceEqual(actual.AsSpan(0, length)), type.ToString());
            Check(length == 64 || actual[32] == 0xA5);
            DATA copy = new(actual[..length]);
            Check(copy.Id == snapshot.Id && copy.Bytes.SequenceEqual(expected[..length]));
        }
    }

    private static void InputLayout()
    {
        // Check the blittable arguments without invoking user32.
        Check(Marshal.OffsetOf<NativeMethods.INPUT>(nameof(NativeMethods.INPUT.mi)) == 4);
        Check(Marshal.OffsetOf<NativeMethods.INPUT64>(nameof(NativeMethods.INPUT64.mi)) == 8);
        Check(Environment.Is64BitProcess
            ? Marshal.SizeOf<NativeMethods.INPUT64>() == 40
            : Marshal.SizeOf<NativeMethods.INPUT>() == 28);
        NativeMethods.INPUT mouse = default;
        mouse.mi = new() { dx = -50, dy = 46, mouseData = 120, dwFlags = 1, time = 7, dwExtraInfo = (IntPtr)17 };
        var native = InputSimulation.ToNative64(mouse);
        Check(native.type == 0 && native.mi.Equals(mouse.mi));
        NativeMethods.INPUT keyboard = default;
        keyboard.type = 1;
        keyboard.ki = new() { wVk = 65, wScan = 30, dwFlags = 2, time = 1, dwExtraInfo = (IntPtr)91 };
        native = InputSimulation.ToNative64(keyboard);
        Check(native.type == 1 && native.ki.Equals(keyboard.ki));
        Check(InputSimulation.ScaleCoordinate(0, -1920, 1920, 1920) == -65535);
        Check(InputSimulation.ScaleCoordinate(65535, -1920, 1920, 1920) == 65535);
        Check(InputSimulation.ScaleCoordinate(65535, -20000, 30000, 2000) == 15 * 65535);
        Check(InputSimulation.ScaleCoordinate(1000, 0, 1080, 1080) == 1000);
    }

    private static void InputEcho()
    {
        // dwExtraInfo is pointer-sized and aligned in both hook records.
        Check(Marshal.OffsetOf<InputHook.MouseLLHookStruct>(nameof(InputHook.MouseLLHookStruct.DwExtraInfo)) ==
            (Environment.Is64BitProcess ? 24 : 20));
        Check(Marshal.OffsetOf<InputHook.KeyboardHookStruct>(nameof(InputHook.KeyboardHookStruct.DwExtraInfo)) == 16);
        Check(Marshal.SizeOf<InputHook.MouseLLHookStruct>() == (Environment.Is64BitProcess ? 32 : 24));
        Check(Marshal.SizeOf<InputHook.KeyboardHookStruct>() == (Environment.Is64BitProcess ? 24 : 20));

        NativeMethods.INPUT mouse = default;
        mouse.mi = new() { dx = -42, dy = 8, dwFlags = 1 };
        InputSimulation.MarkInjected(ref mouse);
        var hook = new InputHook.MouseLLHookStruct { Flags = 1, DwExtraInfo = mouse.mi.dwExtraInfo };
        Check(mouse.mi.dx == -42 && mouse.mi.dy == 8 && mouse.mi.dwFlags == 1);
        Check(InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));
        Check(InputHook.IsOwnMouseInput(hook, WM.WM_LBUTTONUP));
        hook.Flags = 0;
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));

        NativeMethods.INPUT keyboard = new() { type = 1 };
        keyboard.ki = new() { wVk = 65, wScan = 30, dwFlags = 2 };
        InputSimulation.MarkInjected(ref keyboard);
        var key = new InputHook.KeyboardHookStruct { Flags = (int)(WM.LLKHF.INJECTED | WM.LLKHF.UP), DwExtraInfo = keyboard.ki.dwExtraInfo };
        Check(keyboard.ki.wVk == 65 && keyboard.ki.wScan == 30 && keyboard.ki.dwFlags == 2);
        Check(InputHook.IsOwnKeyInput(key));
        key.DwExtraInfo = 7;
        Check(!InputHook.IsOwnKeyInput(key));

        InputHook.ExpectWinRtMove();
        hook.DwExtraInfo = 0;
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE)); // Physical motion.
        hook.Flags = 1;
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_LBUTTONDOWN));
        hook.DwExtraInfo = 7;
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE)); // Different marker does not consume credit.
        hook.DwExtraInfo = 0;
        Check(InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE)); // One echo only.
        InputHook.ExpectWinRtMove();
        InputHook.CancelWinRtMove();
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));

        InputHook.ExpectWinRtMove();
        InputHook.ExpectWinRtMove();
        Check(InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));
        Check(InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));

        InputHook.ExpectWinRtMove(4);
        for (int i = 0; i < 4; i++)
        {
            Check(InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));
        }

        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));

        InputHook.ExpectWinRtMove(3);
        InputHook.CancelWinRtMove(2);
        Check(InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));
        Check(!InputHook.IsOwnMouseInput(hook, WM.WM_MOUSEMOVE));
    }

    private static void PeerDeduplication()
    {
        PeerSession a = new(), b = new();
        MessagePacket key = new() { Id = 500, Type = PackageType.Keyboard };
        Check(a.Accept(key, 0) && b.Accept(key, 0));
        var move = new MessagePacket { Type = PackageType.Mouse, Md = new() { dwFlags = WM.WM_MOUSEMOVE } };
        for (int i = 0; i < 6000; i++)
        {
            move.Id = 1000 + i;
            Check(a.Accept(move, i));
        }

        Check(!a.Accept(key, 6001) && !a.Accept(move, 6001));
        Check(a.Accept(key, 10000));
        foreach (int id in new[] { int.MaxValue, int.MinValue, -1, 0 })
        {
            key.Id = id;
            Check(a.Accept(key, 10001) && !a.Accept(key, 10001));
        }

        Check(new PeerSession().Accept(key, 10001));
    }

    private static void ClipboardInterleaving()
    {
        var peer = new PeerSession();
        var a = new ClipboardAssembler();
        var b = new ClipboardAssembler();
        int id = 0;
        foreach (int count in new[] { 0, 100, 101, 1000 })
        {
            MessagePacket fragment = new() { Type = PackageType.ClipboardText, Id = ++id };
            fragment.SetFragment([1, 2, 3]);
            a.Append(fragment, 0, 1);
            b.Append(fragment, 0, 1);
            for (int i = 0; i < count; i++)
            {
                MessagePacket move = new() { Type = PackageType.Mouse, Md = new() { dwFlags = WM.WM_MOUSEMOVE }, Id = ++id };
                Check(peer.Accept(move, 1) && !peer.Accept(move, 1));
            }

            fragment.Id = ++id;
            fragment.SetFragment([7, 8, 9]);
            a.Append(fragment, 2, 1);
            b.Append(fragment, 2, 1);
            MessagePacket end = new() { Type = PackageType.ClipboardDataEnd, Id = ++id };
            using var first = a.Complete(3, 1, out bool image);
            using var other = b.Complete(3, 1, out _);
            Check(first.Length == 96 && !image && first.GetBuffer()[48] == 7 && first.GetBuffer()[51] == 0);
            Check(other.Length == 96 && peer.Accept(end, 3) && !peer.Accept(end, 3));
            Check(a.Complete(4, 1, out _) == null);
        }
    }

    private static void ClipboardBoundaries()
    {
        var assembler = new ClipboardAssembler();
        MessagePacket fragment = new() { Type = PackageType.ClipboardImage };
        int frames = ClipboardAssembler.MaxWireBytes / ClipboardAssembler.FragmentSize;
        Check(frames == 21846);
        for (int i = 0; i < frames; i++)
        {
            assembler.Append(fragment, i, 1);
        }

        using var full = assembler.Complete(frames, 1, out bool image);
        Check(full.Length == frames * 48 && image);
        for (int i = 0; i < frames + 2; i++)
        {
            assembler.Append(fragment, i, 1);
        }

        Check(assembler.Complete(frames + 3, 1, out _) == null);
        assembler.Append(fragment, 0, 1);
        Check(assembler.Complete(30000, 1, out _) == null);
        assembler.Append(fragment, 0, 1);
        Check(assembler.Complete(1, 2, out _) == null);
        assembler.Append(fragment, 0, 1);
        fragment.Type = PackageType.ClipboardText;
        assembler.Append(fragment, 1, 1);
        assembler.Append(fragment, 2, 1);
        Check(assembler.Complete(3, 1, out _) == null);
        assembler.Append(fragment, 4, 1);
        assembler.Reset();
        Check(assembler.Complete(5, 1, out _) == null);
    }

    private static void PendingClipboard()
    {
        var timeline = new ClipboardTimeline();
        timeline.Publish("A", 0);
        var pull = timeline.TakePending(29_999);
        Check(pull.Source == "A" && timeline.TakePending(29_999) == null);
        timeline.Publish("B", 30_000);
        Check(!timeline.TryCommit(pull.Revision));
        Check(timeline.TakePending(60_000) == null);

        using var lifetime = new CancellationTokenSource();
        timeline.Publish("A", 60_000, lifetime.Token);
        lifetime.Cancel();
        Check(timeline.TakePending(60_001) == null);
        timeline.Publish("B", 70_000);
        var old = timeline.Revision;
        timeline.Publish(); // Local copy supersedes a notification or incoming transfer.
        Check(timeline.TakePending(70_001) == null && !timeline.TryCommit(old));

        timeline.Publish("C", 80_000);
        var version = timeline.Revision;
        int winners = 0;
        Parallel.For(0, 32, _ =>
        {
            if (timeline.TakePending(80_001) is { Source: "C" })
            {
                Interlocked.Increment(ref winners);
            }
        });
        Check(winners == 1 && timeline.TryCommit(version) && !timeline.TryCommit(version));
        Check(timeline.Revision == version + 1);
    }

    private static void ClipboardText()
    {
        string text = "TXT" + new string('中', 512003) + "🙂 end";
        using var compressed = new MemoryStream();
        using (DeflateStream zip = new(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            zip.Write(Encoding.Unicode.GetBytes(text));
        }

        compressed.Write(new byte[47]);
        Check(Clipboard.DecodeText(compressed) == text);
    }

    private static void BlockedSettingsWriter()
    {
        var io = new MemorySettings();
        var model = new MouseWithoutBordersSettings();
        model.Properties.MachineID.Value = 123;
        var settings = new AppSettings(new SettingsUtils(io), model, new PassthroughPairingKeyCodec());
        var initial = settings.Input;
        settings.SaveSettings();
        try
        {
            Check(io.Entered.Wait(5000), "Writer did not start");
            var read = Task.Factory.StartNew(() =>
            {
                Check(settings.EasyMouse == initial.EasyMouse && settings.MoveMouseRelatively == initial.MoveMouseRelatively);
                Check(settings.DrawMouse == initial.DrawMouse && settings.HideMouse == initial.HideMouse);
                Check(settings.TransferFile == initial.TransferFile && settings.BlockMouseAtCorners == initial.BlockMouseAtCorners);
                Check(settings.MatrixOneRow == initial.MatrixOneRow && settings.MatrixCircle == initial.MatrixCircle);
                Check(settings.MachineId == 123);
                settings.DrawMouse = !initial.DrawMouse;
                Check(settings.Input.DrawMouse != initial.DrawMouse);
                settings.MachineId = 321;
                Check(settings.MachineId == 321);
            }, TaskCreationOptions.LongRunning);
            Check(read.Wait(1500), "Settings access waited on a blocked disk write");
        }
        finally
        {
            io.Release.Set();
        }

        settings.FlushPendingSaves(5000);
        Check(new SettingsUtils(io).DeserializeSettings<MouseWithoutBordersSettings>(io.Json).Properties.MachineID.Value == 321);
    }

    private static void FailedSettingsWriter()
    {
        var io = new MemorySettings { FailWrite = true };
        var original = new MouseWithoutBordersSettings();
        var replacement = new MouseWithoutBordersSettings();
        var key = Encryption.MyKey;
        try
        {
            original.Properties.SecurityKey.Value = replacement.Properties.SecurityKey.Value = Encryption.MyKey = "fixture";
            replacement.Properties.MoveMouseRelatively = !original.Properties.MoveMouseRelatively;
            var settings = new AppSettings(new SettingsUtils(io), original, new PassthroughPairingKeyCodec());
            try
            {
                settings.SaveSettings(synchronous: true);
                throw new InvalidOperationException("Expected fake settings write to fail");
            }
            catch (NotSupportedException)
            {
                // A terminal provider failure must not suppress future reloads.
            }

            io.Json = replacement.ToSnapshotJson();
            settings.UpdateSettingsFromJson();
            Check(settings.MoveMouseRelatively == replacement.Properties.MoveMouseRelatively);
            io.FailWrite = false;
            io.Release.Set();
            settings.SaveSettings(synchronous: true);
            Check(new SettingsUtils(io).DeserializeSettings<MouseWithoutBordersSettings>(io.Json)
                .Properties.MoveMouseRelatively == replacement.Properties.MoveMouseRelatively);
        }
        finally
        {
            Encryption.MyKey = key;
        }
    }

    private static void MatrixPublication()
    {
        using var capture = new Capture(pause: false);
        var settings = new AppSettings(new SettingsUtils(new MemorySettings()),
            new MouseWithoutBordersSettings(), new PassthroughPairingKeyCodec()) { PauseInstantSaving = true };
        string[] old = ["A", "B", "", ""];
        string[] next = ["B", "", "C", "A"];
        settings.SetMachineMatrix(old, oneRow: true, wrap: false);
        var initial = settings.Input;
        var type = PackageType.Matrix | PackageType.MatrixSwapFlag | PackageType.MatrixTwoRowFlag;
        var packets = next.Select((name, i) => new DATA
        {
            Id = i + 1, Src = (ID)(i + 1), Des = ID.ALL, MachineName = name, Type = type,
        }.Packet).ToArray();
        capture.Writer.EnqueueMatrix(packets);
        capture.Flush();
        Check(capture.Packets.Count == 4);
        var receiver = new MatrixAssembler();
        var second = new MatrixAssembler();
        for (int i = 0; i < 4; i++)
        {
            var data = new DATA { Packet = capture.Packets[i] };
            Check(data.Type == type && (uint)data.Src == i + 1 && data.MachineName == next[i]);
            if (i != 1)
            {
                Check(second.Append(data) == null, "Incomplete matrix accepted");
            }

            var names = receiver.Append(data);
            if (i != 3)
            {
                Check(names == null && settings.Input == initial);
            }
            else
            {
                Check(names.SequenceEqual(next));
                settings.SetMachineMatrix(names, oneRow: false, wrap: true);
                names[0] = "X";
            }
        }

        Check(initial.Matrix.SequenceEqual(old) && initial.MatrixOneRow && !initial.MatrixCircle);
        var published = settings.Input;
        Check(published.Matrix.SequenceEqual(next) && !published.MatrixOneRow && published.MatrixCircle);
        Check(published.Machines.Contains("c") && !published.Machines.Contains("X"));
    }

    private static void ReloadSettings()
    {
        var model = new MouseWithoutBordersSettings();
        var next = new MouseWithoutBordersSettings();
        var previousKey = Encryption.MyKey;
        try
        {
            model.Properties.SecurityKey.Value = next.Properties.SecurityKey.Value = Encryption.MyKey = "fixture";
            model.Properties.DrawMouseCursor = true;
            model.Properties.MachineID.Value = 123;
            model.Properties.ReplaceMachineMatrixString(["A", "B"]);
            var settings = new AppSettings(new SettingsUtils(new MemorySettings()), model, new PassthroughPairingKeyCodec());
            var before = settings.Input;
            next.Properties.DrawMouseCursor = false;
            next.Properties.MachineID.Value = 321;
            next.Properties.ReplaceMachineMatrixString(["B", "C"]);
            next.Properties.WrapMouse = !before.MatrixCircle;
            next.Properties.MoveMouseRelatively = !before.MoveMouseRelatively;
            next.Properties.TransferFile = !before.TransferFile;

            List<string> effects = [];
            void Reload(long seq, InputSettings expected) =>
                settings.ApplyLoadedSettings(next, () => effects.Add("hide"), () =>
                {
                    // A callback taking the settings lock on a different thread must not deadlock.
                    var read = Task.Factory.StartNew(() => settings.ThemeMode, TaskCreationOptions.LongRunning);
                    Check(read.Wait(1500), "Reload held the settings lock across UI effects");
                    Check(settings.Input.Machines.Contains("c") && !settings.DrawMouse);
                    effects.Add("invalidate");
                }, () => effects.Add("broadcast"), () => effects.Add("save"), "fixture", seq, expected);

            settings.PauseInstantSaving = true;
            settings.HideMouse = !before.HideMouse;
            settings.PauseInstantSaving = false;
            var edited = settings.Input;
            Reload(0, before);
            Reload(1, edited);
            Check(effects.Count == 0 && settings.MachineId == 123 && settings.Input == edited);

            Reload(0, edited);
            Check(effects.SequenceEqual(["hide", "invalidate", "broadcast", "save"]));
            // Reload can also carry a persisted desktop destination in the ID field.
            Check(settings.MachineId == 123 && settings.MatrixCircle != before.MatrixCircle);
            settings.PauseInstantSaving = true;
            settings.MachineId = 901;
            Check(settings.MachineId == 901);
            Check(settings.MoveMouseRelatively != before.MoveMouseRelatively && settings.TransferFile != before.TransferFile);
            Check(before.DrawMouse && before.Machines.Contains("a") && !before.Machines.Contains("C"));
            next.Properties.MachineMatrixString[1] = "A";
            Check(settings.Input.Machines.Contains("C"), "A published matrix retained a mutable list");
        }
        finally
        {
            Encryption.MyKey = previousKey;
        }
    }

    private static void StartupManagerTests()
    {
        // 0. Branded startup entry names.
        Check(StartupManager.RegistryValueName == "Desk without Borders");
        Check(StartupManager.ScheduledTaskName == @"DeskWithoutBorders\AutoStart");

        // 1. ResolveDesiredMode across all 8 combinations.
        Check(StartupManager.ResolveDesiredMode(false, false, false) == StartupMode.None);
        Check(StartupManager.ResolveDesiredMode(false, false, true) == StartupMode.None);
        Check(StartupManager.ResolveDesiredMode(false, true, false) == StartupMode.None);
        Check(StartupManager.ResolveDesiredMode(false, true, true) == StartupMode.None);
        Check(StartupManager.ResolveDesiredMode(true, false, false) == StartupMode.RegistryRun);
        Check(StartupManager.ResolveDesiredMode(true, false, true) == StartupMode.ScheduledTask);
        Check(StartupManager.ResolveDesiredMode(true, true, false) == StartupMode.WindowsService);
        Check(StartupManager.ResolveDesiredMode(true, true, true) == StartupMode.WindowsService);

        // 2. Registry command quoting & path extraction.
        Check(StartupManager.BuildRegistryCommand(null) == string.Empty);
        Check(StartupManager.BuildRegistryCommand("   ") == string.Empty);
        Check(StartupManager.BuildRegistryCommand(@"C:\Program Files\DWB\DWB.exe") == "\"C:\\Program Files\\DWB\\DWB.exe\"");
        Check(StartupManager.BuildRegistryCommand("\"C:\\DWB\\DWB.exe\"") == "\"C:\\DWB\\DWB.exe\"");
        Check(StartupManager.ExtractExecutablePathFromCommand("\"C:\\Program Files\\DWB\\DWB.exe\" --arg") == @"C:\Program Files\DWB\DWB.exe");
        Check(StartupManager.ExtractExecutablePathFromCommand(@"C:\Tools\DWB.exe /quiet") == @"C:\Tools\DWB.exe");
        Check(StartupManager.ExtractExecutablePathFromCommand("  ") == string.Empty);

        // 3. StartupApproved byte interpretation.
        Check(StartupManager.IsStartupApprovedByteEnabled(null));
        Check(StartupManager.IsStartupApprovedByteEnabled([]));
        Check(StartupManager.IsStartupApprovedByteEnabled([0x02, 0x00, 0x00]));
        Check(StartupManager.IsStartupApprovedByteEnabled([0x06, 0x00, 0x00]));
        Check(!StartupManager.IsStartupApprovedByteEnabled([0x03, 0x00, 0x00]));
        Check(!StartupManager.IsStartupApprovedByteEnabled([0x07, 0x00, 0x00]));

        // 4. Scheduled task XML validity, required settings, and XML escaping.
        string xml = StartupManager.BuildScheduledTaskXml(@"C:\Tools\A & B <Test>\DWB.exe", "S-1-5-21-1000-2000-3000-1001");
        var doc = System.Xml.Linq.XDocument.Parse(xml);
        System.Xml.Linq.XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        Check(doc.Root?.Element(ns + "Principals")?.Element(ns + "Principal")?.Element(ns + "RunLevel")?.Value == "HighestAvailable");
        Check(doc.Root?.Element(ns + "Principals")?.Element(ns + "Principal")?.Element(ns + "UserId")?.Value == "S-1-5-21-1000-2000-3000-1001");
        Check(doc.Root?.Element(ns + "Triggers")?.Element(ns + "LogonTrigger")?.Element(ns + "UserId")?.Value == "S-1-5-21-1000-2000-3000-1001");
        Check(doc.Root?.Element(ns + "Settings")?.Element(ns + "DisallowStartIfOnBatteries")?.Value == "false");
        Check(doc.Root?.Element(ns + "Settings")?.Element(ns + "StopIfGoingOnBatteries")?.Value == "false");
        Check(doc.Root?.Element(ns + "Settings")?.Element(ns + "ExecutionTimeLimit")?.Value == "PT0S");
        Check(doc.Root?.Element(ns + "Actions")?.Element(ns + "Exec")?.Element(ns + "Command")?.Value == @"C:\Tools\A & B <Test>\DWB.exe");
        Check(doc.Root?.Element(ns + "Actions")?.Element(ns + "Exec")?.Element(ns + "WorkingDirectory")?.Value == @"C:\Tools\A & B <Test>");

        // 5. CLI command parsing.
        Check(StartupManager.TryParseCliCommand(["DWB.exe", "SetStartup:Task", "\"C:\\DWB\\DWB.exe\"", "S-1-5-21-1"], out StartupMode m1, out string exe1, out string sid1)
            && m1 == StartupMode.ScheduledTask && exe1 == @"C:\DWB\DWB.exe" && sid1 == "S-1-5-21-1");
        Check(StartupManager.TryParseCliCommand(["DWB.exe", "SetStartup:Service"], out StartupMode m2, out _, out _)
            && m2 == StartupMode.WindowsService);
        Check(StartupManager.TryParseCliCommand(["DWB.exe", "SetStartup:Disable"], out StartupMode m3, out _, out _)
            && m3 == StartupMode.None);
        Check(!StartupManager.TryParseCliCommand(["DWB.exe", "SetStartup:Bogus"], out _, out _, out _));
        Check(!StartupManager.TryParseCliCommand(["DWB.exe"], out _, out _, out _));

        // 6. LaunchAtStartup persistence: legacy JSON defaults false, true/false round-trips.
        var mem = new MemorySettings();
        var utils = new SettingsUtils(mem);
        const string legacyJson = """
        {
          "name": "DWB",
          "version": "1.7",
          "properties": {
            "RunAsAdministrator": { "value": true }
          }
        }
        """;
        var legacy = utils.DeserializeSettings<MouseWithoutBordersSettings>(legacyJson);
        var legacyCtx = System.Text.Json.JsonSerializer.Deserialize(legacyJson, SettingsSerializationContext.Default.MouseWithoutBordersSettings);
        Check(legacy != null && !legacy.Properties.LaunchAtStartup && legacy.Properties.RunAsAdministrator);
        Check(legacyCtx != null && !legacyCtx.Properties.LaunchAtStartup && legacyCtx.Properties.RunAsAdministrator);

        foreach (bool flag in new[] { true, false })
        {
            var s = new MouseWithoutBordersSettings();
            s.Properties.LaunchAtStartup = flag;
            string json = s.ToSnapshotJson();
            var rt = utils.DeserializeSettings<MouseWithoutBordersSettings>(json);
            string ctxJson = System.Text.Json.JsonSerializer.Serialize(s, SettingsSerializationContext.Default.MouseWithoutBordersSettings);
            var rtCtx = System.Text.Json.JsonSerializer.Deserialize(ctxJson, SettingsSerializationContext.Default.MouseWithoutBordersSettings);
            Check(rt != null && rt.Properties.LaunchAtStartup == flag);
            Check(rtCtx != null && rtCtx.Properties.LaunchAtStartup == flag);
        }
    }

    private static void TcpFirewallRuleMatching()
    {
        Check(FirewallHelper.TryParseTcpCliCommand("SetTcpFirewall:1", out bool en1) && en1);
        Check(FirewallHelper.TryParseTcpCliCommand("settcpfirewall:0", out bool en2) && !en2);
        Check(!FirewallHelper.TryParseTcpCliCommand("SetIcmpFirewall:1", out _));
        Check(!FirewallHelper.TryParseTcpCliCommand("bogus", out _));

        Check(FirewallHelper.BuildTcpPortsSpec(15100) == "15100,15101");
        Check(FirewallHelper.BuildTcpPortsSpec(16000) == "16000,16001");
        Check(FirewallHelper.BuildTcpPortsSpec(0) == "15100,15101");
        Check(FirewallHelper.BuildTcpPortsSpec(65535) == "15100,15101");

        Check(FirewallHelper.PortSpecCoversPort("*", 15100));
        Check(FirewallHelper.PortSpecCoversPort("15100, 15101", 15101));
        Check(FirewallHelper.PortSpecCoversPort("15090-15110", 15100));
        Check(!FirewallHelper.PortSpecCoversPort("80,443", 15100));
        Check(!FirewallHelper.PortSpecCoversPort("", 15100));

        Check(FirewallHelper.IsTargetDwbTcpInRule(FirewallHelper.TcpRuleName, null, 6, 1, 1, "15100,15101", 15100));
        Check(FirewallHelper.IsTargetDwbTcpInRule("Custom", @"C:\Apps\DWB\DWB.exe", 6, 1, 1, "15100,15101", 15100));
        Check(!FirewallHelper.IsTargetDwbTcpInRule("Custom", @"C:\Apps\DWB\DWB.exe", 6, 1, 1, "15100", 15100));
        Check(!FirewallHelper.IsTargetDwbTcpInRule("Other App", @"C:\Other\app.exe", 6, 1, 1, "15100,15101", 15100));
        Check(!FirewallHelper.IsTargetDwbTcpInRule(FirewallHelper.TcpRuleName, null, 17, 1, 1, "15100,15101", 15100));
        Check(!FirewallHelper.IsTargetDwbTcpInRule(FirewallHelper.TcpRuleName, null, 6, 2, 1, "15100,15101", 15100));
    }

    private static void UpdateCheckerTests()
    {
        Check(UpdateChecker.TryParseVersion("v1.8.0", out Version v1) && v1 == new Version(1, 8, 0, 0));
        Check(UpdateChecker.TryParseVersion("1.8", out Version v2) && v2 == new Version(1, 8, 0, 0));
        Check(UpdateChecker.TryParseVersion("V1.8.0-beta.1+abc", out Version v3) && v3 == new Version(1, 8, 0, 0));
        Check(!UpdateChecker.TryParseVersion("not-a-version", out _));

        Check(UpdateChecker.IsNewerVersion("1.7.0", "v1.8.0"));
        Check(!UpdateChecker.IsNewerVersion("1.8.0", "v1.8.0.0"));
        Check(!UpdateChecker.IsNewerVersion("1.9.0", "v1.8.0"));

        const string newerJson = """
        {
          "tag_name": "v1.9.0",
          "html_url": "https://github.com/imsancn/desk-without-borders/releases/tag/v1.9.0",
          "body": "Performance improvements and bug fixes."
        }
        """;
        UpdateCheckResult r1 = UpdateChecker.ParseGitHubReleaseJson(newerJson, "1.8.0");
        Check(r1.Status == UpdateCheckStatus.UpdateAvailable);
        Check(r1.LatestVersion == "1.9.0");
        Check(r1.ReleaseUrl == "https://github.com/imsancn/desk-without-borders/releases/tag/v1.9.0");

        const string sameJson = """
        {
          "tag_name": "v1.8.0",
          "html_url": "https://evil.example.com/fake"
        }
        """;
        UpdateCheckResult r2 = UpdateChecker.ParseGitHubReleaseJson(sameJson, "1.8.0");
        Check(r2.Status == UpdateCheckStatus.UpToDate);
        Check(r2.ReleaseUrl == UpdateChecker.ReleasesPageUrl);

        Check(UpdateChecker.ParseGitHubReleaseJson("{broken", "1.8.0").Status == UpdateCheckStatus.Failed);
        Check(UpdateChecker.ParseGitHubReleaseJson("", "1.8.0").Status == UpdateCheckStatus.Failed);
    }

    private sealed class MemorySettings : IIOProvider
    {
        internal readonly ManualResetEventSlim Entered = new();
        internal readonly ManualResetEventSlim Release = new();
        internal string Json;
        internal bool FailWrite;

        public void WriteAllText(string path, string content)
        {
            if (FailWrite)
            {
                throw new NotSupportedException("Fake provider failure");
            }

            Entered.Set();
            Check(Release.Wait(10000));
            Json = content;
        }

        public string ReadAllText(string path) => Json;
        public bool FileExists(string path) => true;
        public bool DirectoryExists(string path) => true;
        public bool CreateDirectory(string path) => throw new NotSupportedException();
        public void DeleteDirectory(string path) => throw new NotSupportedException();
    }
}
