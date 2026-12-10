using System;
using System.Runtime.InteropServices;

namespace Liberty.Audio.Decoding;

internal sealed class StreamDecoder
{
    private readonly byte[] file;
    private readonly WaveFile wave;
    private readonly Mp3Decoder? mp3;
    private readonly short[] frame = new short[Mp3Decoder.MaxSamplesPerFrame];
    private int position;
    private readonly int dataEnd;
    private int pendingOffset;
    private int pendingBytes;
    private int skipRemaining;
    private long passBytes;

    private StreamDecoder(byte[] file, WaveFile wave)
    {
        this.file = file;
        this.wave = wave;
        if (wave.FormatTag == WaveFile.Mp3Format)
        {
            mp3 = new Mp3Decoder();
            BitsPerSample = 16;
            dataEnd = wave.DataOffset + Mp3Decoder.WithoutTag(wave.Data(file)).Length;
        }
        else
        {
            BitsPerSample = wave.BitsPerSample;
            dataEnd = wave.DataOffset + wave.DataLength;
        }
        SeekToStart();
    }

    public int Channels => wave.Channels;
    public int SamplesPerSecond => wave.SamplesPerSecond;
    public int BitsPerSample { get; }

    public int FrameBytes => Channels * BitsPerSample / 8;

    public static StreamDecoder? Open(byte[] file, out string? failure)
    {
        failure = null;
        WaveFile? wave = WaveFile.Parse(file);
        if (wave == null)
        {
            failure = "not a wave file";
            return null;
        }
        if (wave.FormatTag != WaveFile.PcmFormat && wave.FormatTag != WaveFile.Mp3Format)
        {
            failure = $"format 0x{wave.FormatTag:X} is not PCM or MPEG Layer III";
            return null;
        }
        if (wave.Channels is < 1 or > 2 || wave.SamplesPerSecond <= 0)
        {
            failure = $"{wave.Channels} channels at {wave.SamplesPerSecond} Hz";
            return null;
        }
        return new StreamDecoder(file, wave);
    }

    public int Read(Span<byte> destination, out bool endOfStream)
    {
        endOfStream = false;
        long limit = wave.FactSamples is int samples ? (long)(uint)samples * FrameBytes : long.MaxValue;
        int total = 0;
        while (total < destination.Length)
        {
            if (passBytes >= limit)
            {
                endOfStream = true;
                break;
            }

            int got = ReadDecoded(destination[total..], out bool end);
            if (skipRemaining > 0)
            {
                int skip = Math.Min(got, skipRemaining);
                destination.Slice(total + skip, got - skip).CopyTo(destination[total..]);
                got -= skip;
                skipRemaining -= skip;
            }
            if (got > limit - passBytes)
            {
                got = (int)(limit - passBytes);
            }
            passBytes += got;
            total += got;
            if (end || passBytes >= limit)
            {
                endOfStream = true;
                break;
            }
        }
        return total;
    }

    public void SeekToStart()
    {
        position = wave.DataOffset;
        pendingOffset = 0;
        pendingBytes = 0;
        passBytes = 0;
        skipRemaining = 0;
        if (mp3 != null)
        {
            mp3.Reset();
            skipRemaining = (wave.TrimSamples ?? 0) * FrameBytes;
        }
    }

    private int ReadDecoded(Span<byte> destination, out bool endOfStream)
    {
        endOfStream = false;
        if (mp3 == null)
        {
            int count = Math.Min(destination.Length, dataEnd - position);
            file.AsSpan(position, count).CopyTo(destination);
            position += count;
            endOfStream = position >= dataEnd;
            return count;
        }

        int produced = 0;
        while (produced < destination.Length)
        {
            if (pendingBytes > 0)
            {
                int count = Math.Min(destination.Length - produced, pendingBytes);
                MemoryMarshal.AsBytes(frame.AsSpan()).Slice(pendingOffset, count).CopyTo(destination[produced..]);
                pendingOffset += count;
                pendingBytes -= count;
                produced += count;
                continue;
            }
            if (position >= dataEnd)
            {
                endOfStream = true;
                break;
            }
            int samples = mp3.DecodeFrame(file.AsSpan(position, dataEnd - position), frame, out Mp3Decoder.FrameInfo info);
            if (info.FrameBytes == 0)
            {
                position = dataEnd;
                continue;
            }
            position += info.FrameBytes;
            if (samples != 0 && info.Channels == Channels)
            {
                pendingOffset = 0;
                pendingBytes = samples * Channels * sizeof(short);
            }
        }
        return produced;
    }
}
