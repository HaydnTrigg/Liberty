using System;
using System.Runtime.InteropServices;

namespace Liberty.Audio.Decoding;

internal sealed class StreamDecoder
{
    private readonly byte[] _file;
    private readonly WaveFile _wave;
    private readonly Mp3Decoder? _mp3Decoder;
    private readonly short[] _frame = new short[Mp3Decoder.MaxSamplesPerFrame];
    private int _position;
    private readonly int _dataEnd;
    private int _pendingOffset;
    private int _pendingBytes;
    private int _skipRemaining;
    private long _passBytes;

    private StreamDecoder(byte[] file, WaveFile wave)
    {
        _file = file;
        _wave = wave;
        if (wave.FormatTag == WaveFile.Mp3Format)
        {
            _mp3Decoder = new Mp3Decoder();
            BitsPerSample = SourcePcm.SampleBits;
            _dataEnd = wave.DataOffset + Mp3Decoder.WithoutTag(wave.Data(file)).Length;
        }
        else
        {
            BitsPerSample = wave.BitsPerSample;
            _dataEnd = wave.DataOffset + wave.DataLength;
        }
        SeekToStart();
    }

    public int Channels => _wave.Channels;

    public int SamplesPerSecond => _wave.SamplesPerSecond;

    public int BitsPerSample { get; }

    public int FrameBytes => Channels * BitsPerSample / 8;

    public bool Ended { get; private set; }

    public static StreamDecoder? Open(byte[] file, string name) => WaveFile.Open(file, name) is WaveFile wave ? new StreamDecoder(file, wave) : null;

    public int Read(Span<byte> destination)
    {
        Ended = false;
        long limit = _wave.FactSamples is int samples ? (long)(uint)samples * FrameBytes : long.MaxValue;
        int total = 0;
        while (total < destination.Length)
        {
            if (_passBytes >= limit)
            {
                Ended = true;
                break;
            }

            int bytesRead = ReadDecoded(destination[total..]);
            if (_skipRemaining > 0)
            {
                int skip = Math.Min(bytesRead, _skipRemaining);
                destination.Slice(total + skip, bytesRead - skip).CopyTo(destination[total..]);
                bytesRead -= skip;
                _skipRemaining -= skip;
            }
            if (bytesRead > limit - _passBytes)
            {
                bytesRead = (int)(limit - _passBytes);
            }
            _passBytes += bytesRead;
            total += bytesRead;
            if (Ended || _passBytes >= limit)
            {
                Ended = true;
                break;
            }
        }
        return total;
    }

    public void SeekToStart()
    {
        _position = _wave.DataOffset;
        _pendingOffset = 0;
        _pendingBytes = 0;
        _passBytes = 0;
        _skipRemaining = 0;
        if (_mp3Decoder != null)
        {
            _mp3Decoder.Reset();
            _skipRemaining = (_wave.TrimSamples ?? 0) * FrameBytes;
        }
    }

    private int ReadDecoded(Span<byte> destination)
    {
        if (_mp3Decoder == null)
        {
            int count = Math.Min(destination.Length, _dataEnd - _position);
            _file.AsSpan(_position, count).CopyTo(destination);
            _position += count;
            Ended = _position >= _dataEnd;
            return count;
        }

        int produced = 0;
        while (produced < destination.Length)
        {
            if (_pendingBytes > 0)
            {
                int count = Math.Min(destination.Length - produced, _pendingBytes);
                MemoryMarshal.AsBytes(_frame.AsSpan()).Slice(_pendingOffset, count).CopyTo(destination[produced..]);
                _pendingOffset += count;
                _pendingBytes -= count;
                produced += count;
                continue;
            }
            if (_position >= _dataEnd)
            {
                Ended = true;
                break;
            }
            int samples = _mp3Decoder.DecodeFrame(_file.AsSpan(_position, _dataEnd - _position), _frame, out Mp3Decoder.FrameInfo info);
            if (info.FrameBytes == 0)
            {
                _position = _dataEnd;
                continue;
            }
            _position += info.FrameBytes;
            if (samples != 0 && info.Channels == Channels)
            {
                _pendingOffset = 0;
                _pendingBytes = samples * Channels * sizeof(short);
            }
        }
        return produced;
    }
}
