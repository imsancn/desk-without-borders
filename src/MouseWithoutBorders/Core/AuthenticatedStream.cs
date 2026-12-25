// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Buffers.Binary;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;

namespace MouseWithoutBorders.Core;

internal sealed class UnsupportedProtocolVersionException() : IOException("The peer uses an unsupported Mouse Without Borders protocol version.")
{
}

// One instance owns one TCP connection. Neither direction can be moved to another socket.
internal sealed class AuthenticatedStream : Stream
{
    private const int ChallengeSize = 32;
    private const int KeyDerivationIterations = 100000;
    private const int KeySize = 32;
    private const int TagSize = 16;
    private const int HeaderSize = sizeof(ushort);
    private const int MaxPayload = 16 * 1024;
    private const int MaxRecord = HeaderSize + MaxPayload + TagSize;
    private readonly Stream transport;
    private readonly AesGcm writer;
    private readonly AesGcm reader;
    private readonly object sendLock = new();
    private readonly object receiveLock = new();
    private readonly byte[] sendBuffer = new byte[MaxRecord];
    // A read can return several whole records and part of the next. Keep the
    // encrypted suffix until a complete record can be authenticated in order.
    private readonly byte[] receiveBuffer = new byte[32 * 1024];
    private int bufferedStart;
    private int bufferedEnd;
    private readonly byte[] plaintext = new byte[MaxPayload];
    private uint sendSequence;
    private uint receiveSequence;
    private int offset;
    private int available;
    private bool writeComplete;
    private bool readComplete;
    private int aborted;
    private int disposed;

    private AuthenticatedStream(Stream transport, ReadOnlySpan<byte> sendKey, ReadOnlySpan<byte> receiveKey)
    {
        this.transport = transport;
        writer = new AesGcm(sendKey, TagSize);
        reader = new AesGcm(receiveKey, TagSize);
    }

    public override bool CanRead => Volatile.Read(ref disposed) == 0 && Volatile.Read(ref aborted) == 0;

    public override bool CanWrite => CanRead && !writeComplete;

    public override bool CanSeek => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    internal static AuthenticatedStream Open(Socket socket, bool isClient, bool isClipboard)
    {
        return Open(socket, isClient, isClipboard, ReadOnlyMemory<byte>.Empty);
    }

    internal static AuthenticatedStream Open(Socket socket, bool isClient, bool isClipboard, ReadOnlyMemory<byte> initialPeerBytes)
    {
        ArgumentNullException.ThrowIfNull(socket);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var registration = deadline.Token.Register(static state => ((Socket)state).Dispose(), socket);
        try
        {
            Stream transport = new NetworkStream(socket, ownsSocket: true);
            if (!initialPeerBytes.IsEmpty)
            {
                transport = new PrefixedStream(transport, initialPeerBytes);
            }

            var channel = Open(transport, isClient, isClipboard, Encryption.MyKey);
            if (!registration.Unregister() || deadline.IsCancellationRequested)
            {
                channel.Dispose();
                throw new IOException("Connection setup timed out.");
            }

            return channel;
        }
        catch (Exception error) when (deadline.IsCancellationRequested && error is IOException or ObjectDisposedException or SocketException)
        {
            socket.Dispose();
            throw new IOException("Connection setup timed out after 10 seconds.", error);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    internal static AuthenticatedStream Open(Stream transport, bool isClient, bool isClipboard, string pairingKey)
    {
        ArgumentNullException.ThrowIfNull(transport);
        AuthenticatedStream channel = null;
        Span<byte> keys = stackalloc byte[KeySize * 2];
        try
        {
            if (string.IsNullOrWhiteSpace(pairingKey))
            {
                throw new CryptographicException("Pairing setup is required.");
            }

            // Two fresh contributions identify the session. The ordered transcript
            // also separates the wire version, channel purpose and endpoint roles.
            ReadOnlySpan<byte> protocol = "MWB\x01"u8;
            int helloSize = protocol.Length + 2 + ChallengeSize;
            Span<byte> transcript = stackalloc byte[helloSize * 2];
            Span<byte> local = isClient ? transcript[..helloSize] : transcript[helloSize..];
            Span<byte> remote = isClient ? transcript[helloSize..] : transcript[..helloSize];
            protocol.CopyTo(local);
            local[protocol.Length] = isClipboard ? (byte)1 : (byte)0;
            local[protocol.Length + 1] = isClient ? (byte)1 : (byte)0;
            RandomNumberGenerator.Fill(local[^ChallengeSize..]);
            transport.Write(local);
            transport.Flush();
            transport.ReadExactly(remote);
            if (!remote.StartsWith(protocol))
            {
                throw new UnsupportedProtocolVersionException();
            }

            if (remote[protocol.Length] != local[protocol.Length] ||
                remote[protocol.Length + 1] != (isClient ? 0 : 1))
            {
                throw new InvalidDataException("The connection channel or role does not match.");
            }

            Rfc2898DeriveBytes.Pbkdf2(pairingKey, transcript, keys, KeyDerivationIterations, HashAlgorithmName.SHA512);
            channel = isClient
                ? new AuthenticatedStream(transport, keys[..KeySize], keys[KeySize..])
                : new AuthenticatedStream(transport, keys[KeySize..], keys[..KeySize]);

            // Record zero confirms possession of each directional key. No
            // application stream is published until the peer's tag verifies.
            channel.WriteRecord(ReadOnlySpan<byte>.Empty);
            if (channel.ReadRecord() != 0)
            {
                throw new InvalidDataException("Expected connection confirmation.");
            }

            return channel;
        }
        catch
        {
            (channel ?? transport).Dispose();
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keys);
        }
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        lock (sendLock)
        {
            ObjectDisposedException.ThrowIf(!CanWrite, this);
            while (!buffer.IsEmpty)
            {
                int length = Math.Min(MaxPayload, buffer.Length);
                WriteRecord(buffer[..length]);
                buffer = buffer[length..];
            }
        }
    }

    internal void CompleteWriting()
    {
        lock (sendLock)
        {
            ObjectDisposedException.ThrowIf(!CanWrite, this);
            WriteRecord(ReadOnlySpan<byte>.Empty);
            writeComplete = true;
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer) => ReadCore(buffer, bufferedOnly: false);

    // Used only by the single owning receive loop. A zero result also covers
    // an incomplete record; only ordinary Read may refill from the transport.
    internal int ReadBuffered(Span<byte> buffer) => ReadCore(buffer, bufferedOnly: true);

    internal int BufferedBytes => bufferedEnd - bufferedStart + available;

    private int ReadCore(Span<byte> buffer, bool bufferedOnly)
    {
        lock (receiveLock)
        {
            ObjectDisposedException.ThrowIf(!CanRead, this);
            if (readComplete || buffer.IsEmpty)
            {
                return 0;
            }

            if (available == 0)
            {
                int size = ReadRecord(bufferedOnly);
                if (size < 0)
                {
                    return 0;
                }

                if (size == 0)
                {
                    readComplete = true;
                    return 0;
                }

                available = size;
                offset = 0;
            }

            int count = Math.Min(available, buffer.Length);
            plaintext.AsSpan(offset, count).CopyTo(buffer);
            offset += count;
            available -= count;
            return count;
        }
    }

    // TCP preserves ordering. Each endpoint authenticates its next expected
    // sequence implicitly; a gap, repeat or reorder is terminal for this stream.
    private static void NextNonce(Span<byte> nonce, ref uint sequence)
    {
        if (sequence == uint.MaxValue)
        {
            throw new IOException("The connection has reached its record limit.");
        }

        nonce.Clear();
        BinaryPrimitives.WriteUInt32BigEndian(nonce[^sizeof(uint)..], sequence++);
    }

    private void WriteRecord(ReadOnlySpan<byte> data)
    {
        try
        {
            Span<byte> nonce = stackalloc byte[12];
            NextNonce(nonce, ref sendSequence);
            Span<byte> header = sendBuffer.AsSpan(0, HeaderSize);
            BinaryPrimitives.WriteUInt16BigEndian(header, (ushort)data.Length);
            writer.Encrypt(nonce, data, sendBuffer.AsSpan(HeaderSize, data.Length), sendBuffer.AsSpan(HeaderSize + data.Length, TagSize), header);
            transport.Write(sendBuffer, 0, HeaderSize + data.Length + TagSize);
            if (data.IsEmpty)
            {
                transport.Flush();
            }
        }
        catch
        {
            Abort();
            throw;
        }
    }

    private bool EnsureBuffered(int required, bool bufferedOnly)
    {
        if (bufferedEnd - bufferedStart >= required)
        {
            return true;
        }

        if (bufferedOnly)
        {
            return false;
        }

        if (bufferedStart != 0)
        {
            receiveBuffer.AsSpan(bufferedStart, bufferedEnd - bufferedStart).CopyTo(receiveBuffer);
            bufferedEnd -= bufferedStart;
            bufferedStart = 0;
        }

        while (bufferedEnd < required)
        {
            int read = transport.Read(receiveBuffer.AsSpan(bufferedEnd));
            if (read == 0)
            {
                throw new EndOfStreamException("The transport ended before an authenticated record was complete.");
            }

            bufferedEnd += read;
        }

        return true;
    }

    private int ReadRecord(bool bufferedOnly = false)
    {
        try
        {
            if (!EnsureBuffered(HeaderSize, bufferedOnly))
            {
                return -1;
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(receiveBuffer.AsSpan(bufferedStart));
            if (length > MaxPayload)
            {
                throw new IOException("Unexpected record length.");
            }

            int size = HeaderSize + length + TagSize;
            if (!EnsureBuffered(size, bufferedOnly))
            {
                return -1;
            }

            // EnsureBuffered may compact the buffer. Take slices only after it
            // succeeds; a partial record must not advance the sequence.
            ReadOnlySpan<byte> record = receiveBuffer.AsSpan(bufferedStart, size);
            Span<byte> nonce = stackalloc byte[12];
            NextNonce(nonce, ref receiveSequence);
            reader.Decrypt(nonce, record.Slice(HeaderSize, length), record[^TagSize..], plaintext.AsSpan(0, length), record[..HeaderSize]);
            bufferedStart += size;
            return length;
        }
        catch (AuthenticationTagMismatchException error)
        {
            Abort();
            throw new IOException("The peer record could not be verified.", error);
        }
        catch
        {
            Abort();
            throw;
        }
    }

    private void Abort()
    {
        // Do not acquire the opposite direction's lock from a failing read/write.
        // The connection owner disposes both ciphers after pending IO unwinds.
        Volatile.Write(ref aborted, 1);
        transport.Dispose();
    }

    public override void Flush()
    {
        lock (sendLock)
        {
            ObjectDisposedException.ThrowIf(!CanRead, this);
            transport.Flush();
        }
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref disposed, 1) == 0)
        {
            transport.Dispose();
            lock (sendLock)
            {
                writer.Dispose();
            }

            lock (receiveLock)
            {
                reader.Dispose();
                CryptographicOperations.ZeroMemory(plaintext);
            }
        }

        base.Dispose(disposing);
    }
}

internal sealed class PrefixedStream : Stream
{
    private readonly Stream inner;
    private ReadOnlyMemory<byte> prefix;

    internal PrefixedStream(Stream inner, ReadOnlyMemory<byte> prefix)
    {
        ArgumentNullException.ThrowIfNull(inner);
        this.inner = inner;
        this.prefix = prefix;
    }

    public override bool CanRead => inner.CanRead;

    public override bool CanSeek => false;

    public override bool CanWrite => inner.CanWrite;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        if (!prefix.IsEmpty)
        {
            int copyCount = Math.Min(prefix.Length, buffer.Length);
            prefix.Span[..copyCount].CopyTo(buffer);
            prefix = prefix[copyCount..];
            return copyCount;
        }

        return inner.Read(buffer);
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        inner.Write(buffer, offset, count);
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        inner.Write(buffer);
    }

    public override void Flush()
    {
        inner.Flush();
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
