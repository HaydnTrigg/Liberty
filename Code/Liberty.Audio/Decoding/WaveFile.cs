using System;
using System.Buffers.Binary;

namespace Liberty.Audio.Decoding;

internal sealed class WaveFile
{
    public const int PcmFormat = Interop.WaveFormatEx.Pcm;

    public const int Mp3Format = 0x55;

    private const int PcmWaveFormatSize = 16;
    private const int WaveFormatExSize = 18;
    private const int FormTypeOffset = 8;
    private const int RiffHeaderSize = 12;
    private const int ChunkSizeOffset = 4;
    private const int ChunkHeaderSize = 8;
    private const int ChannelsOffset = 2;
    private const int SamplesPerSecondOffset = 4;
    private const int BitsPerSampleOffset = 14;
    private const int ExtraSizeOffset = 16;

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

    public static WaveFile? Open(ReadOnlySpan<byte> file, string name)
    {
        WaveFile? wave = Parse(file);
        if (wave == null)
        {
            return Failed(name, "not a wave file");
        }
        if (wave.FormatTag != PcmFormat && wave.FormatTag != Mp3Format)
        {
            return Failed(name, $"format 0x{wave.FormatTag:X} is not PCM or MPEG Layer III");
        }
        if (wave.Channels is < 1 or > SourcePcm.MaxChannels || wave.SamplesPerSecond <= 0)
        {
            return Failed(name, $"{wave.Channels} channels at {wave.SamplesPerSecond} Hz");
        }
        return wave;
    }

    public static WaveFile? Failed(string name, string reason)
    {
        Platform.Log.Warning($"Couldn't read wave file <{name}>: {reason}.");
        AudioStatistics.DecodeFailures++;
        return null;
    }

    private static WaveFile? Parse(ReadOnlySpan<byte> file)
    {
        if (file.Length < RiffHeaderSize || !IsId(file, 0, "RIFF") || !IsId(file, FormTypeOffset, "WAVE"))
        {
            return null;
        }

        int formatOffset = -1;
        int dataOffset = -1;
        int factOffset = -1;
        int trimOffset = -1;
        int offset = RiffHeaderSize;
        while (file.Length - offset >= ChunkHeaderSize)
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

            uint size = BinaryPrimitives.ReadUInt32LittleEndian(file[(offset + ChunkSizeOffset)..]);
            if (size >= (uint)(file.Length - offset - ChunkHeaderSize))
            {
                break;
            }
            offset += ChunkHeaderSize + (int)size + (int)(size & 1);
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
            (formatChunk.Length < WaveFormatExSize || formatChunk.Length < WaveFormatExSize + BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[ExtraSizeOffset..])))
        {
            return null;
        }
        int? factSamples = null;
        if (factOffset >= 0 && Chunk(file, factOffset).Length >= sizeof(int))
        {
            factSamples = BinaryPrimitives.ReadInt32LittleEndian(Chunk(file, factOffset));
        }
        int? trimSamples = null;
        if (trimOffset >= 0 && BinaryPrimitives.ReadUInt32LittleEndian(file[(trimOffset + ChunkSizeOffset)..]) == sizeof(int) && Chunk(file, trimOffset).Length == sizeof(int))
        {
            trimSamples = BinaryPrimitives.ReadInt32LittleEndian(Chunk(file, trimOffset));
        }

        return new WaveFile
        {
            FormatTag = formatTag,
            Channels = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[ChannelsOffset..]),
            SamplesPerSecond = BinaryPrimitives.ReadInt32LittleEndian(formatChunk[SamplesPerSecondOffset..]),
            BitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(formatChunk[BitsPerSampleOffset..]),
            DataOffset = dataOffset + ChunkHeaderSize,
            DataLength = Chunk(file, dataOffset).Length,
            FactSamples = factSamples,
            TrimSamples = trimSamples,
        };
    }

    private static bool IsId(ReadOnlySpan<byte> file, int offset, string id) =>
        file[offset] == id[0] && file[offset + 1] == id[1] && file[offset + 2] == id[2] && file[offset + 3] == id[3];

    private static ReadOnlySpan<byte> Chunk(ReadOnlySpan<byte> file, int offset)
    {
        uint size = BinaryPrimitives.ReadUInt32LittleEndian(file[(offset + ChunkSizeOffset)..]);
        int available = file.Length - offset - ChunkHeaderSize;
        return file.Slice(offset + ChunkHeaderSize, size < (uint)available ? (int)size : available);
    }
}
