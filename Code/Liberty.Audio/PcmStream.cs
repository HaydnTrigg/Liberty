using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Audio;

public sealed class PcmStream : IDisposable
{
    private const int BufferSamples = 8192;

    private const int MaxQueuedBuffers = 64;

    private readonly Lock _sync = new();
    private readonly AudioEngine _engine;
    private readonly Voice _voice;
    private readonly int _channels;
    private readonly int _rate;
    private readonly Stack<short[]> _free = new();
    private readonly Queue<short[]> _queued = new();
    private long _framesWritten;
    private ulong _playedAtStart;
    private bool _started;
    private bool _disposed;

    public PcmStream(int channels, int rate)
    {
        if (channels is < 1 or > SourcePcm.MaxChannels)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), channels, "1 or 2 channels");
        }
        _engine = AudioEngine.Acquire() ?? throw new InvalidOperationException("There is no audio engine");
        Voice? created = _engine.CreateVoice(channels, rate, SourcePcm.SampleBits);
        if (created == null)
        {
            _engine.Release();
            throw new InvalidOperationException($"No voice for {channels} channels at {rate} Hz");
        }
        _voice = created;
        _channels = channels;
        _rate = rate;
    }

    public TimeSpan Queued
    {
        get
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return TimeSpan.Zero;
                }
                long frames = _framesWritten - (long)_voice.State.SamplesPlayed;
                return TimeSpan.FromSeconds((double)Math.Max(frames, 0) / _rate);
            }
        }
    }

    public long Played
    {
        get
        {
            lock (_sync)
            {
                if (!_started || _disposed)
                {
                    return 0;
                }
                return (long)(_voice.State.SamplesPlayed - _playedAtStart);
            }
        }
    }

    public void Write(ReadOnlySpan<short> samples)
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }
            Reclaim();
            while (!samples.IsEmpty)
            {
                if (_queued.Count >= MaxQueuedBuffers)
                {
                    Log.Once(LogSeverity.Warning, "PcmStream full", $"PcmStream: {MaxQueuedBuffers} buffers queued, samples dropped");
                    return;
                }
                short[] buffer = _free.Count > 0 ? _free.Pop() : GC.AllocateArray<short>(BufferSamples, pinned: true);
                int count = Math.Min(samples.Length, BufferSamples);
                samples[..count].CopyTo(buffer);
                if (!_voice.Submit(buffer, count * sizeof(short)))
                {
                    _free.Push(buffer);
                    return;
                }
                _queued.Enqueue(buffer);
                _framesWritten += count / _channels;
                samples = samples[count..];
            }
        }
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_started || _disposed)
            {
                return;
            }
            _playedAtStart = _voice.State.SamplesPlayed;
            _voice.Start();
            _started = true;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _voice.Dispose();
            _engine.Release();
            _queued.Clear();
            _free.Clear();
        }
    }

    private void Reclaim()
    {
        int stillQueued = _voice.BuffersQueued;
        while (_queued.Count > stillQueued)
        {
            _free.Push(_queued.Dequeue());
        }
    }
}
