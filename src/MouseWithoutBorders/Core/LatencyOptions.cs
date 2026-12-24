using System;

namespace MouseWithoutBorders.Core;

// Process-scoped switches for A/B testing; no settings migration or service changes.
internal static class LatencyOptions
{
    internal static readonly bool MergeMoves = Environment.GetEnvironmentVariable("DWB_MERGE_MOVES") == "1";
    internal static readonly bool Qos = Environment.GetEnvironmentVariable("DWB_QWAVE") == "1";
    internal static readonly bool TuneBuffers = Environment.GetEnvironmentVariable("DWB_TUNE_BUFFERS") != "0";
    internal static readonly bool PaceTransfers = Environment.GetEnvironmentVariable("DWB_PACE_TRANSFERS") != "0";
    internal static readonly bool PrioritizeInput = Environment.GetEnvironmentVariable("DWB_INPUT_PRIORITY") != "0";
}
