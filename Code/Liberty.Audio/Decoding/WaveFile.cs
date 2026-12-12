using System;
using System.Buffers.Binary;

namespace Liberty.Audio.Decoding;

internal sealed class WaveFile
{
    public const int PcmFormat = 1;

    public const int Mp3Format = 0x55;

    private const int PcmWaveFormatSize = 16;
    private const int WaveFormatExSize = 18;

    private WaveFile()
    {
    }

    public int FormatTag { get; private init; }

    public int Channels { get; private init; }

    public int SamplesPerSecond { get; private init; }

    public int BitsPerSample { get; private init; }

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

        int formatOffset = -1;
        int dataOffset = -1;
        int factOffset = -1;
        int trimOffset = -1;
        int offset = 12;
        while (file.Length - offset >= 8)
        {
            if (IsId(file, offset, "fmt "))
            {
                formatOffset = offset;
            }
            else if (IsId(file, offset, "data"))
            {
                dataOffset = offset;
            }
            else if (IsId(file, offset, "fact"))
            {
                factOffset = offset;
            }
            else if (IsId(file, offset, "trim"))
            {
                trimOffset = offset;
            }

            uint size = BinaryPrimitives.ReadUInt32LittleEndian(file[(offset + 4)..]);
            if (size >= (uint)(file.Length - offset - 8))
            {
                break;
            }
            offset += 8 + (int)size + (int)(size & 1);
        }
        if (formatOffset < 0 || dataOffset < 0)
        {
            return null;
        }

        ReadOnlySpan<byte> formatChunk = Chunk(file, formatOffset);
        if (formatChunk.Length < PcmWaveFormatSize)
        {
            return null;
        }
        int formatTag = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk);
        if (formatTag != PcmFormat &&
            (formatChunk.Length < WaveFormatExSize || formatChunk.Length < WaveFormatExSize + BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[16..])))
        {
            return null;
        }
        int? factSamples = null;
        if (factOffset >= 0 && Chunk(file, factOffset).Length >= 4)
        {
            factSamples = BinaryPrimitives.ReadInt32LittleEndian(Chunk(file, factOffset));
        }
        int? trimSamples = null;
        if (trimOffset >= 0 && BinaryPrimitives.ReadUInt32LittleEndian(file[(trimOffset + 4)..]) == 4 && Chunk(file, trimOffset).Length == 4)
        {
            trimSamples = BinaryPrimitives.ReadInt32LittleEndian(Chunk(file, trimOffset));
        }

        return new WaveFile
        {
            FormatTag = formatTag,
            Channels = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[2..]),
            SamplesPerSecond = BinaryPrimitives.ReadInt32LittleEndian(formatChunk[4..]),
            BitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[14..]),
            DataOffset = dataOffset + 8,
            DataLength = Chunk(file, dataOffset).Length,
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
