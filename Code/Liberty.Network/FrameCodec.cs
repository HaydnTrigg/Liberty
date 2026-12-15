using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Liberty.Network;

internal static class FrameCodec
{
    private const int InflateBufferSize = 16 << 10;

    public static byte[] Frame(FrameKind kind, ReadOnlySpan<byte> body)
    {
        byte[] frame = new byte[Protocol.FrameHeaderSize + body.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, (uint)(body.Length + 1));
        frame[Protocol.FrameKindOffset] = (byte)kind;
        body.CopyTo(frame.AsSpan(Protocol.FrameHeaderSize));
        return frame;
    }

    public static byte[] Frame(FrameKind kind) => Frame(kind, ReadOnlySpan<byte>.Empty);

    public static byte[] Frame(FrameKind kind, byte value) => Frame(kind, [value]);

    public static byte[] Frame(FrameKind kind, uint value)
    {
        Span<byte> body = stackalloc byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(body, value);
        return Frame(kind, body);
    }

    public static async ValueTask<(FrameKind Kind, byte[] Body)> ReadAsync(Stream stream, CancellationToken cancellation)
    {
        byte[] header = new byte[Protocol.FrameHeaderSize];
        await stream.ReadExactlyAsync(header, cancellation).ConfigureAwait(false);
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length < 1 || length > Protocol.MaxFrameSize)
        {
            throw new InvalidDataException($"a frame of {length} bytes");
        }
        byte[] body = new byte[length - 1];
        await stream.ReadExactlyAsync(body, cancellation).ConfigureAwait(false);
        return ((FrameKind)header[Protocol.FrameKindOffset], body);
    }

    public static uint ReadNumber(byte[] body) =>
        body.Length >= sizeof(uint) ? BinaryPrimitives.ReadUInt32LittleEndian(body) : 0;

    public static byte[] Hello(byte[] application, string password)
    {
        byte[] body = new byte[sizeof(ushort) + Protocol.ApplicationSize + sizeof(ushort) + password.Length * sizeof(char)];
        BinaryPrimitives.WriteUInt16LittleEndian(body, Protocol.Version);
        application.CopyTo(body, sizeof(ushort));
        int offset = sizeof(ushort) + Protocol.ApplicationSize;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(offset), (ushort)password.Length);
        Encoding.Unicode.GetBytes(password, body.AsSpan(offset + sizeof(ushort)));
        return Frame(FrameKind.Hello, body);
    }

    public static bool TryReadHello(byte[] body, out ushort version, out byte[] application, out string password)
    {
        version = 0;
        application = [];
        password = "";
        int offset = sizeof(ushort) + Protocol.ApplicationSize;
        if (body.Length < offset + sizeof(ushort))
        {
            return false;
        }
        version = BinaryPrimitives.ReadUInt16LittleEndian(body);
        application = body[sizeof(ushort)..offset];
        int length = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(offset));
        offset += sizeof(ushort);
        if (body.Length != offset + length * sizeof(char))
        {
            return false;
        }
        password = Encoding.Unicode.GetString(body, offset, length * sizeof(char));
        return true;
    }

    public static byte[] Batch(List<byte[]> messages)
    {
        int contentSize = 0;
        foreach (byte[] message in messages)
        {
            contentSize += sizeof(uint) + message.Length;
        }
        byte[] content = new byte[contentSize];
        int offset = 0;
        foreach (byte[] message in messages)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(content.AsSpan(offset), (uint)message.Length);
            message.CopyTo(content, offset + sizeof(uint));
            offset += sizeof(uint) + message.Length;
        }

        if (contentSize >= Protocol.CompressMinimum)
        {
            using MemoryStream packed = new();
            packed.WriteByte(Protocol.CompressedBatch);
            using (ZLibStream compressor = new(packed, CompressionLevel.Optimal, leaveOpen: true))
            {
                compressor.Write(content);
            }
            if (packed.Length - 1 < contentSize)
            {
                return Frame(FrameKind.Batch, packed.GetBuffer().AsSpan(0, (int)packed.Length));
            }
        }

        byte[] body = new byte[1 + contentSize];
        content.CopyTo(body, 1);
        return Frame(FrameKind.Batch, body);
    }

    public static List<byte[]> ReadBatch(byte[] body)
    {
        if (body.Length < 1)
        {
            throw new InvalidDataException("an empty batch");
        }
        ReadOnlySpan<byte> content = (body[0] & Protocol.CompressedBatch) != 0 ? Inflate(body) : body.AsSpan(1);

        List<byte[]> messages = [];
        while (!content.IsEmpty)
        {
            if (content.Length < sizeof(uint))
            {
                throw new InvalidDataException("a batch cut off in a message's size");
            }
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(content);
            content = content[sizeof(uint)..];
            if (size > (uint)content.Length)
            {
                throw new InvalidDataException("a batch cut off in a message");
            }
            messages.Add(content[..(int)size].ToArray());
            content = content[(int)size..];
        }
        return messages;
    }

    private static byte[] Inflate(byte[] body)
    {
        using MemoryStream source = new(body, 1, body.Length - 1);
        using ZLibStream decompressor = new(source, CompressionMode.Decompress);
        using MemoryStream content = new();
        byte[] buffer = new byte[InflateBufferSize];
        int read;
        while ((read = decompressor.Read(buffer)) > 0)
        {
            if (content.Length + read > Protocol.MaxBatchContent)
            {
                throw new InvalidDataException("a batch inflating past its limit");
            }
            content.Write(buffer, 0, read);
        }
        return content.ToArray();
    }
}
