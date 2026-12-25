using System;

namespace MouseWithoutBorders.Core;

// Process-scoped switches for A/B testing; no settings migration or service changes.
internal static class LatencyOptions
{
    internal static readonly bool MergeMoves = Environment.GetEnvironmentVariable("DWB_MERGE_MOVES") == "1";
    internal static readonly bool BatchReceivedMoves = Environment.GetEnvironmentVariable("DWB_RX_BATCH") != "0";
    internal static readonly bool BatchQueuedMoves = Environment.GetEnvironmentVariable("DWB_TX_BATCH") != "0";
    internal static readonly bool Qos = Environment.GetEnvironmentVariable("DWB_QWAVE") == "1";
    private static readonly string Buffers = Environment.GetEnvironmentVariable("DWB_TUNE_BUFFERS");
    internal static readonly bool TuneSendBuffer = Buffers != "0";
    internal static readonly bool TuneBuffers = TuneSendBuffer && !string.Equals(Buffers, "send", StringComparison.OrdinalIgnoreCase);
    internal static readonly int BulkBufferBytes = TuneBuffers ? 128 * 1024 : 1024000;
    internal static readonly bool PaceTransfers = Environment.GetEnvironmentVariable("DWB_PACE_TRANSFERS") != "0";
    internal static readonly bool PrioritizeInput = Environment.GetEnvironmentVariable("DWB_INPUT_PRIORITY") != "0";
}
