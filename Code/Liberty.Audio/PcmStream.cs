using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Audio;

public sealed class PcmStream : IDisposable
{
    private const int BufferBytes = 16384;

    private const int MaxQueuedBuffers = 64;

    private readonly Lock _sync = new();
    private readonly Voice _voice;
    private readonly int _frameBytes;
    private readonly int _rate;
    private readonly Stack<byte[]> _free = new();
    private readonly Queue<byte[]> _queued = new();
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
        AudioEngine engine = AudioEngine.Current ?? throw new InvalidOperationException("There is no audio engine");
        _voice = engine.CreateVoice(channels, rate, SourcePcm.SampleBits) ?? throw new InvalidOperationException($"No voice for {channels} channels at {rate} Hz");
        _frameBytes = channels * sizeof(short);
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
                long frames = _framesWritten - (long)_voice.SamplesPlayed;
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
                return (long)(_voice.SamplesPlayed - _playedAtStart);
            }
        }
    }

    public TimeSpan PlayedTime => TimeSpan.FromSeconds((double)Played / _rate);

    public void Write(ReadOnlySpan<byte> bytes)
    {
        bytes = bytes[..(bytes.Length - bytes.Length % _frameBytes)];
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }
            Reclaim();
            while (!bytes.IsEmpty)
            {
                if (_queued.Count >= MaxQueuedBuffers)
                {
                    Log.Once(LogSeverity.Warning, "PcmStream full", $"PcmStream: {MaxQueuedBuffers} buffers queued, samples dropped");
                    return;
                }
                byte[] buffer = _free.Count > 0 ? _free.Pop() : GC.AllocateArray<byte>(BufferBytes, pinned: true);
                int count = Math.Min(bytes.Length, BufferBytes);
                bytes[..count].CopyTo(buffer);
                if (!_voice.Submit(buffer, count))
                {
                    _free.Push(buffer);
                    return;
                }
                _queued.Enqueue(buffer);
                _framesWritten += count / _frameBytes;
                bytes = bytes[count..];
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
            _playedAtStart = _voice.SamplesPlayed;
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
