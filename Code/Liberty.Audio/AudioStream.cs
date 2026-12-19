using System;
using Liberty.Audio.Decoding;

namespace Liberty.Audio;

public sealed class AudioStream : IDisposable
{
    private const int BufferCount = 3;

    private enum State
    {
        Open,
        Starting,
        Playing,
        Draining,
        Completed,
        Stopped,
        Closed,
    }

    private readonly StreamDecoder _decoder;
    private readonly Voice _voice;
    private readonly bool _looping;
    private readonly byte[][] _buffers = new byte[BufferCount][];
    private int _ringHead;
    private State _state;
    private bool _decoderEnded;

    private AudioStream(StreamDecoder decoder, Voice voice, bool looping, int bufferBytes, string name, bool play)
    {
        _decoder = decoder;
        _voice = voice;
        _looping = looping;
        _state = play ? State.Starting : State.Open;
        Name = name;
        for (int index = 0; index < BufferCount; index++)
        {
            _buffers[index] = GC.AllocateUninitializedArray<byte>(bufferBytes, pinned: true);
        }
        _voice.SetPan(0.0f);
    }

    internal string Name { get; }

    public StreamStatus Status
    {
        get
        {
            lock (Streamer.Sync)
            {
                return _state switch
                {
                    State.Playing or State.Draining => StreamStatus.Playing,
                    State.Completed => StreamStatus.Completed,
                    State.Closed => StreamStatus.Invalid,
                    _ => StreamStatus.Stopped,
                };
            }
        }
    }

    internal static AudioStream? Open(AudioEngine engine, byte[] file, bool play, bool looping, float bufferSeconds, string name)
    {
        if (bufferSeconds <= 0.0f)
        {
            return null;
        }
        StreamDecoder? decoder = StreamDecoder.Open(file, name);
        if (decoder == null)
        {
            return null;
        }
        Voice? voice = engine.CreateVoice(decoder.Channels, decoder.SamplesPerSecond, decoder.BitsPerSample);
        if (voice == null)
        {
            Platform.Log.Error($"StreamingSound: '{name}': failed to create a voice");
            AudioStatistics.VoiceFailures++;
            return null;
        }

        int frameBytes = decoder.FrameBytes;
        int bufferBytes = (int)((double)decoder.SamplesPerSecond * frameBytes * bufferSeconds / BufferCount);
        bufferBytes -= bufferBytes % frameBytes;
        if (bufferBytes == 0)
        {
            bufferBytes = frameBytes;
        }
        return new AudioStream(decoder, voice, looping, bufferBytes, name, play);
    }

    public void Stop()
    {
        lock (Streamer.Sync)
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
    }

    public void Restart()
    {
        lock (Streamer.Sync)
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
    }

    public void SetVolume(float decibels)
    {
        lock (Streamer.Sync)
        {
            if (_state != State.Closed)
            {
                _voice.SetVolume(decibels);
            }
        }
    }

    public void SetPan(float decibels)
    {
        lock (Streamer.Sync)
        {
            if (_state != State.Closed)
            {
                _voice.SetPan(decibels);
            }
        }
    }

    public void Dispose()
    {
        lock (Streamer.Sync)
        {
            if (_state != State.Closed)
            {
                Streamer.Remove(this);
                Close();
            }
        }
    }

    internal void Close()
    {
        _state = State.Closed;
        _voice.Dispose();
    }

    internal void Update()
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
            int filled = Fill(buffer);
            if (filled > 0)
            {
                if (!_voice.Submit(buffer, filled, endOfStream: _decoderEnded))
                {
                    break;
                }
                _ringHead = (_ringHead + 1) % BufferCount;
                queued++;
            }
            if (_decoderEnded)
            {
                _state = State.Draining;
                break;
            }
            if (filled == 0)
            {
                break;
            }
        }
    }

    private int Fill(byte[] buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int bytesRead = _decoder.Read(buffer.AsSpan(total));
            total += bytesRead;
            if (!_decoder.Ended)
            {
                if (bytesRead == 0)
                {
                    break;
                }
                continue;
            }
            if (!_looping || (bytesRead == 0 && total == 0))
            {
                _decoderEnded = true;
                break;
            }
            _decoder.SeekToStart();
        }
        return total;
    }
}
