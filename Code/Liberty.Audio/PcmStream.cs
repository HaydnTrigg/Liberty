using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Audio;

public sealed class PcmStream : IDisposable
{
    private const int BufferSamples = 8192;

    private const int MaxQueuedBuffers = 64;

    private readonly Lock sync = new();
    private readonly AudioEngine engine;
    private readonly Voice voice;
    private readonly int channels;
    private readonly int rate;
    private readonly Stack<short[]> free = new();
    private readonly Queue<short[]> queued = new();
    private long framesWritten;
    private ulong playedAtStart;
    private bool started;
    private bool disposed;

    public PcmStream(int channels, int rate)
    {
        if (channels is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), channels, "1 or 2 channels");
        }
        engine = AudioEngine.Acquire() ?? throw new InvalidOperationException("There is no audio engine");
        Voice? created = engine.CreateVoice(channels, rate, 16);
        if (created == null)
        {
            engine.Release();
            throw new InvalidOperationException($"No voice for {channels} channels at {rate} Hz");
        }
        voice = created;
        this.channels = channels;
        this.rate = rate;
    }

    public TimeSpan Queued
    {
        get
        {
            lock (sync)
            {
                if (disposed)
                {
                    return TimeSpan.Zero;
                }
                long frames = framesWritten - (long)voice.State.SamplesPlayed;
                return TimeSpan.FromSeconds((double)Math.Max(frames, 0) / rate);
            }
        }
    }

    public long Played
    {
        get
        {
            lock (sync)
            {
                if (!started || disposed)
                {
                    return 0;
                }
                return (long)(voice.State.SamplesPlayed - playedAtStart);
            }
        }
    }

    public void Write(ReadOnlySpan<short> samples)
    {
        lock (sync)
        {
            if (disposed)
            {
                return;
            }
            Reclaim();
            while (!samples.IsEmpty)
            {
                if (queued.Count >= MaxQueuedBuffers)
                {
                    Log.Once(LogSeverity.Warning, "PcmStream full", $"PcmStream: {MaxQueuedBuffers} buffers queued, samples dropped");
                    return;
                }
                short[] buffer = free.Count > 0 ? free.Pop() : GC.AllocateArray<short>(BufferSamples, pinned: true);
                int count = Math.Min(samples.Length, BufferSamples);
                samples[..count].CopyTo(buffer);
                if (!voice.Submit(buffer, 0, count * sizeof(short)))
                {
                    free.Push(buffer);
                    return;
                }
                queued.Enqueue(buffer);
                framesWritten += count / channels;
                samples = samples[count..];
            }
        }
    }

    public void Start()
    {
        lock (sync)
        {
            if (started || disposed)
            {
                return;
            }
            playedAtStart = voice.State.SamplesPlayed;
            voice.Start();
            started = true;
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            voice.Dispose();
            engine.Release();
            queued.Clear();
            free.Clear();
        }
    }

    private void Reclaim()
    {
        int stillQueued = voice.BuffersQueued;
        while (queued.Count > stillQueued)
        {
            free.Push(queued.Dequeue());
        }
    }
}
