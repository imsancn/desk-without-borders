using System;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace MouseWithoutBorders.Core;

// Windows SDK mstcpip.h, TCP_INFO_v0. Read only our connected message
// sockets on the diagnostics sampler, without sending probes or touching
// the receive stream. Counters are per socket and restart on reconnect.
[StructLayout(LayoutKind.Explicit, Size = 88)]
internal readonly struct TcpConnectionStats
{
    private const int SioTcpInfo = unchecked((int)0xD8000027); // _WSAIORW(IOC_VENDOR, 39)
    private static readonly byte[] VersionZero = new byte[sizeof(uint)];

    [FieldOffset(20)] private readonly uint rttUs;
    [FieldOffset(28)] internal readonly uint BytesInFlight;
    [FieldOffset(48)] internal readonly ulong BytesOut;
    [FieldOffset(56)] internal readonly ulong BytesIn;
    [FieldOffset(68)] internal readonly uint BytesRetrans;
    [FieldOffset(80)] internal readonly uint TimeoutEpisodes;

    internal double? RttMs => rttUs is 0 or uint.MaxValue ? null : rttUs / 1000.0;

    internal static TcpConnectionStats? Read(Socket socket)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            var buffer = new byte[Marshal.SizeOf<TcpConnectionStats>()];
            return socket.IOControl(SioTcpInfo, VersionZero, buffer) == buffer.Length
                ? MemoryMarshal.Read<TcpConnectionStats>(buffer)
                : null;
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException or NotSupportedException)
        {
            return null;
        }
    }
}
