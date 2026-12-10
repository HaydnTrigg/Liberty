using System;
using Liberty.Audio.Decoding;

namespace Liberty.Audio;

public enum StreamStatus
{
    Invalid = 0,
    Playing = 1,
    Stopped = 2,
    Completed = 4,
}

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

    private readonly StreamDecoder decoder;
    private readonly Voice voice;
    private readonly bool looping;
    private readonly byte[][] buffers = new byte[BufferCount][];
    private int ringHead;
    private State state = State.Open;
    private bool decoderEnded;

    private AudioStream(StreamDecoder decoder, Voice voice, bool looping, int bufferBytes, string name)
    {
        this.decoder = decoder;
        this.voice = voice;
        this.looping = looping;
        Name = name;
        for (int index = 0; index < BufferCount; index++)
        {
            buffers[index] = GC.AllocateUninitializedArray<byte>(bufferBytes, pinned: true);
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
            AudioStats.VoiceFailed();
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
        if (state is State.Open or State.Stopped or State.Completed)
        {
            state = State.Starting;
        }
    }

    public void Stop()
    {
        switch (state)
        {
            case State.Starting:
                state = State.Stopped;
                break;
            case State.Playing:
            case State.Draining:
                voice.Stop();
                state = State.Stopped;
                break;
        }
    }

    public void Restart()
    {
        switch (state)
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
        switch (state)
        {
            case State.Starting:
                Play();
                break;
            case State.Playing:
                if (voice.BuffersQueued == 0)
                {
                    AudioStats.StreamUnderrun();
                    Platform.Log.Once(Platform.LogSeverity.Warning, $"StreamingSound underrun {Name}", $"StreamingSound: '{Name}' ran out of queued audio");
                }
                Pump();
                break;
            case State.Draining:
                if (voice.BuffersQueued == 0)
                {
                    voice.Stop();
                    state = State.Completed;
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

    public StreamStatus Status => state switch
    {
        State.Playing or State.Draining => StreamStatus.Playing,
        State.Completed => StreamStatus.Completed,
        _ => StreamStatus.Stopped,
    };

    public void Dispose() => voice.Dispose();

    private void Play()
    {
        state = decoderEnded ? State.Draining : State.Playing;
        Pump();
        voice.Start();
    }

    private void Rewind()
    {
        voice.Stop();
        voice.Flush();
        decoder.SeekToStart();
        decoderEnded = false;
        ringHead = 0;
    }

    private void Pump()
    {
        if (state != State.Playing)
        {
            return;
        }
        int queued = voice.BuffersQueued;
        while (queued < BufferCount)
        {
            byte[] buffer = buffers[ringHead];
            int filled = Fill(buffer, out bool ended);
            if (filled > 0)
            {
                if (!voice.Submit(buffer, 0, filled, endOfStream: ended))
                {
                    break;
                }
                ringHead = (ringHead + 1) % BufferCount;
                queued++;
            }
            if (ended)
            {
                decoderEnded = true;
                state = State.Draining;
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
            int got = decoder.Read(buffer.AsSpan(total), out bool end);
            total += got;
            if (!end)
            {
                if (got == 0)
                {
                    break;
                }
                continue;
            }
            if (!looping || (got == 0 && total == 0))
            {
                ended = true;
                break;
            }
            decoder.SeekToStart();
        }
        return total;
    }

    private void ApplyVolume() => voice.SetVolume(Volume);

    private void ApplyPan() => voice.SetPan(Pan, 0.0f);
}
