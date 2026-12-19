using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Liberty.Audio;
using Liberty.Platform;
using Liberty.Video.Interop;

namespace Liberty.Video;

public sealed class MoviePlayer : IDisposable
{
    private static readonly TimeSpan s_maxWait = TimeSpan.FromMilliseconds(10);

    private static readonly TimeSpan s_soundDecodedAhead = TimeSpan.FromSeconds(0.5);

    private readonly string _path;
    private readonly Stopwatch _stopwatch = new();
    private readonly bool _mediaFoundationStarted;
    private SourceReader? _reader;
    private PcmStream? _sound;
    private MovieFrame _next = MovieFrame.None;
    private MovieFrame _spare = MovieFrame.None;
    private int _width;
    private int _height;
    private int _sourceStride;
    private TimeSpan _audioStart;
    private TimeSpan _stopwatchBase;
    private bool _audioBegun;
    private bool _videoEnded;
    private bool _audioEnded;
    private bool _started;
    private bool _skipped;
    private bool _soundDrained;

    private MoviePlayer(string path)
    {
        _path = path;
        GameWindow.Main?.KeyDown += OnKeyDown;
        try
        {
            MediaFoundation.Startup();
            _mediaFoundationStarted = true;
            using Attributes attributes = MediaFoundation.CreateAttributes();
            attributes.SetUInt32(MediaFoundation.EnableVideoProcessing, 1);
            _reader = MediaFoundation.CreateSourceReader(path, attributes);
            _reader.Select(ReaderStream.All, false);
            if (!_reader.Select(ReaderStream.FirstVideo, true) ||
                !SetFormat(_reader, ReaderStream.FirstVideo, MediaFoundation.VideoMediaType, MediaFoundation.Rgb32Format) || !ReadVideoFormat(_reader))
            {
                throw new MovieException("it has no video that decodes to RGB32");
            }
            OpenSound(_reader);
            _audioEnded = _sound == null;
        }
        catch (MovieException exception)
        {
            Fail(exception);
        }
    }

    public MovieFrame Frame { get; private set; } = MovieFrame.None;

    public int FramesShown { get; private set; }

    public TimeSpan Clock { get; private set; }

    public long AudioPlayed => _sound?.Played ?? 0;

    public static MoviePlayer Open(string path) => new(Path.GetFullPath(path));

    public bool Update()
    {
        if (_skipped)
        {
            return false;
        }
        MovieFrame shown = Frame;
        try
        {
            DecodeSound();
            if (!_started)
            {
                _sound?.Start();
                _stopwatch.Start();
                _started = true;
            }
            Clock = PlayedTime();
            while (DecodeFrame() && _next.Time <= Clock)
            {
                _spare = Frame.Width == _width && Frame.Height == _height ? Frame : _spare;
                Frame = _next;
                _next = MovieFrame.None;
            }
        }
        catch (MovieException exception)
        {
            Fail(exception);
        }
        if (Frame != shown)
        {
            FramesShown++;
            return true;
        }
        if (_next == MovieFrame.None && _videoEnded && _audioEnded && (_sound?.Queued ?? TimeSpan.Zero) == TimeSpan.Zero)
        {
            return false;
        }
        Thread.Sleep(_next == MovieFrame.None ? s_maxWait : TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling((_next.Time - Clock).TotalMilliseconds), 1, s_maxWait.TotalMilliseconds)));
        return true;
    }

    public void Dispose()
    {
        GameWindow.Main?.KeyDown -= OnKeyDown;
        _reader?.Dispose();
        if (_mediaFoundationStarted)
        {
            MediaFoundation.MFShutdown();
        }
        _sound?.Dispose();
    }

    private void Fail(MovieException exception)
    {
        Log.Warning($"Video: {_path} cannot be played: {exception.Message}");
        _reader?.Dispose();
        _reader = null;
        _next = MovieFrame.None;
        _videoEnded = true;
        _audioEnded = true;
    }

    private TimeSpan PlayedTime()
    {
        if (_sound != null && !_soundDrained)
        {
            TimeSpan played = _audioStart + _sound.PlayedTime;
            if (!_audioEnded || _sound.Queued > TimeSpan.Zero)
            {
                return played;
            }
            _soundDrained = true;
            _stopwatchBase = played;
            _stopwatch.Restart();
        }
        return _stopwatchBase + _stopwatch.Elapsed;
    }

    private void OnKeyDown(VirtualKey key)
    {
        if (key is VirtualKey.Escape or VirtualKey.Shift)
        {
            _skipped = true;
        }
    }

    private static bool SetFormat(SourceReader reader, ReaderStream stream, Guid majorType, Guid subtype)
    {
        using Attributes type = MediaFoundation.CreateMediaType();
        type.SetGuid(MediaFoundation.MajorType, majorType);
        type.SetGuid(MediaFoundation.Subtype, subtype);
        if (majorType == MediaFoundation.AudioMediaType)
        {
            type.SetUInt32(MediaFoundation.AudioBitsPerSample, SourcePcm.SampleBits);
        }
        return reader.SetCurrentMediaType(stream, type);
    }

    private bool ReadVideoFormat(SourceReader reader)
    {
        using Attributes type = reader.GetCurrentMediaType(ReaderStream.FirstVideo);
        if (!type.TryGetUInt64(MediaFoundation.FrameSize, out ulong size))
        {
            return false;
        }
        _width = (int)(size >> 32);
        _height = (int)(uint)size;
        _sourceStride = type.TryGetUInt32(MediaFoundation.DefaultStride, out uint stride) ? (int)stride : _width * MovieFrame.BytesPerPixel;
        return _width > 0 && _height > 0 && Math.Abs(_sourceStride) >= _width * MovieFrame.BytesPerPixel;
    }

    private void OpenSound(SourceReader reader)
    {
        if (reader.Select(ReaderStream.FirstAudio, true) &&
            SetFormat(reader, ReaderStream.FirstAudio, MediaFoundation.AudioMediaType, MediaFoundation.PcmFormat))
        {
            using Attributes type = reader.GetCurrentMediaType(ReaderStream.FirstAudio);
            if (type.TryGetUInt32(MediaFoundation.AudioChannels, out uint channels) &&
                type.TryGetUInt32(MediaFoundation.AudioSamplesPerSecond, out uint rate) &&
                type.TryGetUInt32(MediaFoundation.AudioBitsPerSample, out uint bits) &&
                channels is 1 or SourcePcm.MaxChannels && bits == SourcePcm.SampleBits && rate > 0)
            {
                try
                {
                    _sound = new PcmStream((int)channels, (int)rate);
                }
                catch (InvalidOperationException exception)
                {
                    Log.Once(LogSeverity.Warning, "Video: no sound", $"Video: the movies play without sound: {exception.Message}");
                }
            }
        }
        if (_sound == null)
        {
            reader.Select(ReaderStream.FirstAudio, false);
        }
    }

    private void DecodeSound()
    {
        while (!_audioEnded && _sound!.Queued < s_soundDecodedAhead)
        {
            using Sample? sample = _reader!.ReadSample(ReaderStream.FirstAudio, out ReaderFlags flags, out TimeSpan time);
            if (sample != null)
            {
                if (!_audioBegun)
                {
                    _audioStart = time;
                    _audioBegun = true;
                }
                using MediaBuffer buffer = sample.ToContiguousBuffer();
                _sound.Write(buffer.Lock());
                buffer.Unlock();
            }
            _audioEnded = flags.HasFlag(ReaderFlags.EndOfStream);
        }
    }

    private bool DecodeFrame()
    {
        while (_next == MovieFrame.None && !_videoEnded)
        {
            using Sample? sample = _reader!.ReadSample(ReaderStream.FirstVideo, out ReaderFlags flags, out TimeSpan time);
            if (flags.HasFlag(ReaderFlags.CurrentMediaTypeChanged) && !ReadVideoFormat(_reader))
            {
                throw new MovieException("it changed to a picture format it cannot show");
            }
            _videoEnded = flags.HasFlag(ReaderFlags.EndOfStream);
            if (sample != null)
            {
                _next = CopyFrame(sample, time);
            }
        }
        return _next != MovieFrame.None;
    }

    private MovieFrame CopyFrame(Sample sample, TimeSpan time)
    {
        MovieFrame frame = _spare.Width == _width && _spare.Height == _height ? _spare : new MovieFrame(_width, _height);
        _spare = MovieFrame.None;
        using MediaBuffer buffer = sample.ToContiguousBuffer();
        ReadOnlySpan<byte> pixels = buffer.Lock();
        bool fits = (long)Math.Abs(_sourceStride) * (frame.Height - 1) + frame.Stride <= pixels.Length;
        for (int row = 0; fits && row < frame.Height; row++)
        {
            int source = _sourceStride >= 0 ? row * _sourceStride : (frame.Height - 1 - row) * -_sourceStride;
            pixels.Slice(source, frame.Stride).CopyTo(frame.Pixels.AsSpan(row * frame.Stride, frame.Stride));
        }
        buffer.Unlock();
        frame.Time = time;
        return fits ? frame : MovieFrame.None;
    }
}
