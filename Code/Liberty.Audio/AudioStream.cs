using System;
using Liberty.Audio.Decoding;

namespace Liberty.Audio;

internal sealed class AudioStream : IDisposable
{
    private const int BufferCount = 3;

    private const int MinVolume = -10000;
    private const int MaxVolume = 0;
    private const int MinPan = -10000;
    private const int MaxPan = 10000;

    private enum State
    {
        Open,
        Starting,
        Playing,
        Draining,
        Completed,
        Stopped,
    }

    private readonly StreamDecoder _decoder;
    private readonly Voice _voice;
    private readonly bool _looping;
    private readonly byte[][] _buffers = new byte[BufferCount][];
    private int _ringHead;
    private State _state = State.Open;
    private bool _decoderEnded;

    private AudioStream(StreamDecoder decoder, Voice voice, bool looping, int bufferBytes, string name)
    {
        _decoder = decoder;
        _voice = voice;
        _looping = looping;
        Name = name;
        for (int index = 0; index < BufferCount; index++)
        {
            _buffers[index] = GC.AllocateUninitializedArray<byte>(bufferBytes, pinned: true);
        }
        ApplyVolume();
        ApplyPan();
    }

    public string Name { get; }

    public int Volume { get; private set; }

    public int Pan { get; private set; }

    public static AudioStream? Open(AudioEngine engine, byte[] file, bool looping, float bufferSeconds, string name)
    {
        if (bufferSeconds <= 0.0f)
        {
            return null;
        }
        StreamDecoder? decoder = StreamDecoder.Open(file, out string? failure);
        if (decoder == null)
        {
            Platform.Log.Error($"StreamingSound: Error reading WAV file  '{name}' ({failure})");
            return null;
        }
        Voice? voice = engine.CreateVoice(decoder.Channels, decoder.SamplesPerSecond, decoder.BitsPerSample);
        if (voice == null)
        {
            Platform.Log.Error($"StreamingSound: '{name}': failed to create a voice");
            AudioStatistics.VoiceFailed();
            return null;
        }

        int frameBytes = decoder.FrameBytes;
        int bufferBytes = (int)((double)decoder.SamplesPerSecond * frameBytes * bufferSeconds / BufferCount);
        bufferBytes -= bufferBytes % frameBytes;
        if (bufferBytes == 0)
        {
            bufferBytes = frameBytes;
        }
        return new AudioStream(decoder, voice, looping, bufferBytes, name);
    }

    public void RequestStart()
    {
        if (_state is State.Open or State.Stopped or State.Completed)
        {
            _state = State.Starting;
        }
    }

    public void Stop()
    {
        switch (_state)
        {
            case State.Starting:
                _state = State.Stopped;
                break;
            case State.Playing:
            case State.Draining:
                _voice.Stop();
                _state = State.Stopped;
                break;
        }
    }

    public void Restart()
    {
        switch (_state)
        {
            case State.Completed:
                Rewind();
                Play();
                break;
            case State.Open:
            case State.Starting:
            case State.Stopped:
                Play();
                break;
        }
    }

    public void Update()
    {
        switch (_state)
        {
            case State.Starting:
                Play();
                break;
            case State.Playing:
                if (_voice.BuffersQueued == 0)
                {
                    Platform.Log.Once(Platform.LogSeverity.Warning, $"StreamingSound underrun {Name}", $"StreamingSound: '{Name}' ran out of queued audio");
                }
                Pump();
                break;
            case State.Draining:
                if (_voice.BuffersQueued == 0)
                {
                    _voice.Stop();
                    _state = State.Completed;
                }
                break;
        }
    }

    public void SetVolume(int centibels)
    {
        if (centibels is >= MinVolume and <= MaxVolume)
        {
            Volume = centibels;
            ApplyVolume();
        }
    }

    public void SetPan(int centibels)
    {
        if (centibels is >= MinPan and <= MaxPan)
        {
            Pan = centibels;
            ApplyPan();
        }
    }

    public StreamStatus Status => _state switch
    {
        State.Playing or State.Draining => StreamStatus.Playing,
        State.Completed => StreamStatus.Completed,
        _ => StreamStatus.Stopped,
    };

    public void Dispose() => _voice.Dispose();

    private void Play()
    {
        _state = _decoderEnded ? State.Draining : State.Playing;
        Pump();
        _voice.Start();
    }

    private void Rewind()
    {
        _voice.Stop();
        _voice.Flush();
        _decoder.SeekToStart();
        _decoderEnded = false;
        _ringHead = 0;
    }

    private void Pump()
    {
        if (_state != State.Playing)
        {
            return;
        }
        int queued = _voice.BuffersQueued;
        while (queued < BufferCount)
        {
            byte[] buffer = _buffers[_ringHead];
            int filled = Fill(buffer, out bool ended);
            if (filled > 0)
            {
                if (!_voice.Submit(buffer, filled, endOfStream: ended))
                {
                    break;
                }
                _ringHead = (_ringHead + 1) % BufferCount;
                queued++;
            }
            if (ended)
            {
                _decoderEnded = true;
                _state = State.Draining;
                break;
            }
            if (filled == 0)
            {
                break;
            }
        }
    }

    private int Fill(byte[] buffer, out bool ended)
    {
        ended = false;
        int total = 0;
        while (total < buffer.Length)
        {
            int bytesRead = _decoder.Read(buffer.AsSpan(total), out bool end);
            total += bytesRead;
            if (!end)
            {
                if (bytesRead == 0)
                {
                    break;
                }
                continue;
            }
            if (!_looping || (bytesRead == 0 && total == 0))
            {
                ended = true;
                break;
            }
            _decoder.SeekToStart();
        }
        return total;
    }

    private void ApplyVolume() => _voice.SetVolume(Volume);

    private void ApplyPan() => _voice.SetPan(Pan);
}
