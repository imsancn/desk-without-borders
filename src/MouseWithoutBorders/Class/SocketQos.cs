using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.InteropServices;

using Microsoft.Win32.SafeHandles;
using MouseWithoutBorders.Core;

namespace MouseWithoutBorders.Class;

// Opt-in qWAVE tagging. Each connected message socket owns one handle and
// exactly one flow. No service configuration or changes to the TCP protocol.
internal sealed class SocketQos : SafeHandleZeroOrMinusOneIsInvalid
{
    private const int ControlTraffic = 5;
    private const uint NonAdaptiveFlow = 2;
    private static readonly ConcurrentDictionary<int, byte> Reported = new();
    private uint flow;

    private SocketQos()
        : base(ownsHandle: true)
    {
    }

    internal static SocketQos TryAttach(Socket socket)
    {
        if (!LatencyOptions.Qos || !OperatingSystem.IsWindows())
        {
            return null;
        }

        SocketQos qos = null;
        try
        {
            var version = new QosVersion { Major = 1, Minor = 0 };
            if (!QOSCreateHandle(ref version, out qos))
            {
                Report(Marshal.GetLastPInvokeError());
                return null;
            }

            // Connected TCP permits a null destination, including DualMode
            // sockets. Never reconstruct an address in another address family.
            uint id = 0;
            if (!QOSAddSocketToFlow(qos, socket.SafeHandle, IntPtr.Zero, ControlTraffic, NonAdaptiveFlow, ref id))
            {
                Report(Marshal.GetLastPInvokeError());
                return null;
            }

            if (id == 0)
            {
                return null;
            }

            qos.flow = id;
            return qos;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or ObjectDisposedException)
        {
            Report(e.HResult);
            return null;
        }
        finally
        {
            if (qos?.flow == 0)
            {
                qos.Dispose();
            }
        }
    }

    private static void Report(int error)
    {
        if (Reported.TryAdd(error, 0))
        {
            Logger.Log($"qWAVE unavailable ({error}); continuing with regular TCP.");
        }
    }

    internal void Detach()
    {
        // NULL removes the entire single-socket flow without reusing a raw
        // SOCKET number that cancellation might already have closed.
        try
        {
            if (flow != 0 && !QOSRemoveSocketFromFlow(this, IntPtr.Zero, flow, 0))
            {
                Report(Marshal.GetLastPInvokeError());
            }
        }
        catch (EntryPointNotFoundException e)
        {
            Report(e.HResult);
        }
    }

    protected override bool ReleaseHandle() => QOSCloseHandle(handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct QosVersion
    {
        internal ushort Major;
        internal ushort Minor;
    }

    [DllImport("qwave.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool QOSCreateHandle(ref QosVersion version, out SocketQos handle);

    [DllImport("qwave.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool QOSAddSocketToFlow(SocketQos handle, SafeSocketHandle socket, IntPtr destination, int trafficType, uint flags, ref uint flow);

    [DllImport("qwave.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool QOSRemoveSocketFromFlow(SocketQos handle, IntPtr socket, uint flow, uint flags);

    [DllImport("qwave.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool QOSCloseHandle(IntPtr handle);
}
