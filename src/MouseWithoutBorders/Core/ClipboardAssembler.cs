using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MouseWithoutBorders.Core;

// One reader per socket. There is no "start" flag or byte length in the old
// protocol. After an invalid group discard up to End, never decode a suffix.
internal sealed class ClipboardAssembler
{
    internal const int FragmentSize = Package.PACKAGE_SIZE_EX - 16;
    internal const int MaxBytes = 1024 * 1024;
    internal const int MaxWireBytes = ((MaxBytes + FragmentSize - 1) / FragmentSize) * FragmentSize;
    private const int IdleTimeoutMs = 30_000;
    private MemoryStream content;
    private PackageType type;
    private long lastFragment;
    private long generation;
    private bool discarding;

    internal void Append(in MessagePacket packet, long now, long revision)
    {
        if (discarding)
        {
            return;
        }

        if (content == null)
        {
            content = new MemoryStream();
            type = packet.Type;
            generation = revision;
        }
        else if (type != packet.Type || IsStale(now, revision) || content.Length >= MaxWireBytes)
        {
            Reset();
            discarding = true;
            return;
        }

        // The last padded fragment can exceed 1 MiB by 32 bytes. Avoid
        // doubling an otherwise full 1 MiB buffer just for that padding.
        if (content.Length + FragmentSize > MaxBytes)
        {
            content.Capacity = MaxWireBytes;
        }

        lastFragment = now;
        content.Write(MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in packet, 1))[16..]);
    }

    internal MemoryStream Complete(long now, long revision, out bool image)
    {
        image = type == PackageType.ClipboardImage;
        MemoryStream result = content;
        if (result == null || IsStale(now, revision))
        {
            Reset();
            return null;
        }

        content = null;
        result.Position = 0;
        return result;
    }

    internal void Reset()
    {
        content?.Dispose();
        content = null;
        discarding = false;
    }

    private bool IsStale(long now, long revision) => now - lastFragment >= IdleTimeoutMs || generation != revision;
}
