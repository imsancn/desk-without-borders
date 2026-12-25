using System;
using System.IO;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders.Core;

// A transport record can contain multiple messages, or only part of one.
// Preserve any partial message when returning from a non-blocking drain.
internal sealed class MessageFrameReader
{
    internal const int BatchLimit = 64;
    private readonly byte[] frame = new byte[Package.PACKAGE_SIZE_EX];
    private int used;
    private int required = Package.PACKAGE_SIZE;

    internal int BufferedBytes => used;

    internal DATA Read(AuthenticatedStream stream)
    {
        _ = ReadCore(stream, bufferedOnly: false, out DATA data);
        return data;
    }

    internal bool TryReadBufferedMessage(AuthenticatedStream stream, out DATA data) =>
        ReadCore(stream, bufferedOnly: true, out data);

    private bool ReadCore(AuthenticatedStream stream, bool bufferedOnly, out DATA data)
    {
        data = null;
        while (used < required)
        {
            Span<byte> remaining = frame.AsSpan(used, required - used);
            int count = bufferedOnly ? stream.ReadBuffered(remaining) : stream.Read(remaining);
            if (count == 0)
            {
                if (bufferedOnly)
                {
                    return false;
                }

                throw new EndOfStreamException("The connection ended before a complete message.");
            }

            used += count;
            if (used == Package.PACKAGE_SIZE)
            {
                SocketStuff.ProcessReceivedDataEx(frame);
                var type = (PackageType)frame[0];
                if (type is 0 or PackageType.Invalid or PackageType.Error)
                {
                    throw new InvalidDataException("The authenticated message frame is invalid.");
                }

                if (DATA.IsExtended(type))
                {
                    required = Package.PACKAGE_SIZE_EX;
                }
            }
        }

        data = new DATA();
        data.ReadFrom(frame.AsSpan(0, used));
        used = 0;
        required = Package.PACKAGE_SIZE;
        return true;
    }
}
