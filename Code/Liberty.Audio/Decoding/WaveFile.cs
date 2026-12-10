using System;
using System.Buffers.Binary;

namespace Liberty.Audio.Decoding;

internal sealed class WaveFile
{
    public const int PcmFormat = 1;

    public const int Mp3Format = 0x55;

    private const int PcmFormatSize = 16;
    private const int FormatSize = 18;

    private WaveFile()
    {
    }

    public int FormatTag { get; private init; }

    public int Channels { get; private init; }
    public int SamplesPerSecond { get; private init; }
    public int BlockAlign { get; private init; }
    public int BitsPerSample { get; private init; }

    public byte[] Format { get; private init; } = [];

    public int DataOffset { get; private init; }

    public int DataLength { get; private init; }

    public int? FactSamples { get; private init; }

    public int? TrimSamples { get; private init; }

    public ReadOnlySpan<byte> Data(byte[] file) => file.AsSpan(DataOffset, DataLength);

    public static WaveFile? Parse(ReadOnlySpan<byte> file)
    {
        if (file.Length < 12 || !IsId(file, 0, "RIFF") || !IsId(file, 8, "WAVE"))
        {
            return null;
        }

        int format = -1;
        int data = -1;
        int fact = -1;
        int trim = -1;
        int offset = 12;
        while (file.Length - offset >= 8)
        {
            if (IsId(file, offset, "fmt "))
            {
                format = offset;
            }
            else if (IsId(file, offset, "data"))
            {
                data = offset;
            }
            else if (IsId(file, offset, "fact"))
            {
                fact = offset;
            }
            else if (IsId(file, offset, "trim"))
            {
                trim = offset;
            }

            uint size = BinaryPrimitives.ReadUInt32LittleEndian(file[(offset + 4)..]);
            if (size >= (uint)(file.Length - offset - 8))
            {
                break;
            }
            offset += 8 + (int)size + (int)(size & 1);
        }
        if (format < 0 || data < 0)
        {
            return null;
        }

        ReadOnlySpan<byte> formatChunk = Chunk(file, format);
        if (formatChunk.Length < PcmFormatSize)
        {
            return null;
        }
        int formatTag = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk);
        if (formatTag != PcmFormat &&
            (formatChunk.Length < FormatSize || formatChunk.Length < FormatSize + BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[16..])))
        {
            return null;
        }
        byte[] formatBytes = new byte[Math.Max(formatChunk.Length, FormatSize)];
        formatChunk.CopyTo(formatBytes);

        int? factSamples = null;
        if (fact >= 0 && Chunk(file, fact).Length >= 4)
        {
            factSamples = BinaryPrimitives.ReadInt32LittleEndian(Chunk(file, fact));
        }
        int? trimSamples = null;
        if (trim >= 0 && BinaryPrimitives.ReadUInt32LittleEndian(file[(trim + 4)..]) == 4 && Chunk(file, trim).Length == 4)
        {
            trimSamples = BinaryPrimitives.ReadInt32LittleEndian(Chunk(file, trim));
        }

        return new WaveFile
        {
            FormatTag = formatTag,
            Channels = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[2..]),
            SamplesPerSecond = BinaryPrimitives.ReadInt32LittleEndian(formatChunk[4..]),
            BlockAlign = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[12..]),
            BitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[14..]),
            Format = formatBytes,
            DataOffset = data + 8,
            DataLength = Chunk(file, data).Length,
            FactSamples = factSamples,
            TrimSamples = trimSamples,
        };
    }

    private static bool IsId(ReadOnlySpan<byte> file, int offset, string id) =>
        file[offset] == id[0] && file[offset + 1] == id[1] && file[offset + 2] == id[2] && file[offset + 3] == id[3];

    private static ReadOnlySpan<byte> Chunk(ReadOnlySpan<byte> file, int offset)
    {
        uint size = BinaryPrimitives.ReadUInt32LittleEndian(file[(offset + 4)..]);
        int available = file.Length - offset - 8;
        return file.Slice(offset + 8, size < (uint)available ? (int)size : available);
    }
}
