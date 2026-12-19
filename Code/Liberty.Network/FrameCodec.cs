using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

namespace Liberty.Network;

internal readonly record struct Hello(ushort Version, Guid Application, string Password)
{
    public static Hello None { get; } = new(0, Guid.Empty, "");
}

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

    public static uint ReadNumber(ReadOnlySpan<byte> body) =>
        body.Length >= sizeof(uint) ? BinaryPrimitives.ReadUInt32LittleEndian(body) : 0;

    public static byte[] WriteHello(Hello hello) => Frame(FrameKind.Hello, Wire.Write(writer =>
    {
        writer.Write(hello.Version);
        writer.WriteGuid(hello.Application);
        writer.Write(hello.Password);
    }));

    public static Hello ReadHello(byte[] body) => Wire.Read(body, Hello.None, reader =>
    {
        ushort version = reader.ReadUInt16();
        Guid application = reader.ReadGuid();
        return new Hello(version, application, version == Protocol.Version ? reader.ReadString() : "");
    });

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

    public static List<Memory<byte>> ReadBatch(byte[] body)
    {
        if (body.Length < 1)
        {
            throw new InvalidDataException("an empty batch");
        }
        Memory<byte> content = (body[0] & Protocol.CompressedBatch) != 0 ? Inflate(body) : body.AsMemory(1);

        List<Memory<byte>> messages = [];
        while (!content.IsEmpty)
        {
            if (content.Length < sizeof(uint))
            {
                throw new InvalidDataException("a batch cut off in a message's size");
            }
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(content.Span);
            content = content[sizeof(uint)..];
            if (size > (uint)content.Length)
            {
                throw new InvalidDataException("a batch cut off in a message");
            }
            messages.Add(content[..(int)size]);
            content = content[(int)size..];
        }
        return messages;
    }

    private static Memory<byte> Inflate(byte[] body)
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
        return content.GetBuffer().AsMemory(0, (int)content.Length);
    }
}
