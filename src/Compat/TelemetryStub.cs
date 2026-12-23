// Standalone no-op telemetry stubs replacing Microsoft.PowerToys.Telemetry.
using System;

namespace Microsoft.PowerToys.Telemetry
{
    public sealed class ETWTrace : IDisposable
    {
        public ETWTrace()
        {
        }

        public void Dispose()
        {
        }
    }

    public static class PowerToysTelemetry
    {
        public static readonly TelemetryLogger Log = new();
    }

    public sealed class TelemetryLogger
    {
        public void WriteEvent<T>(T eventData)
            where T : Events.IEvent
        {
            // No-op in standalone community build.
        }
    }
}

namespace Microsoft.PowerToys.Telemetry.Events
{
    public enum PartA_PrivTags
    {
        None = 0,
        ProductAndServiceUsage = 1,
    }

    public interface IEvent
    {
        PartA_PrivTags PartA_PrivTags { get; }
    }

    public abstract class EventBase
    {
    }
}
