using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Liberty.Audio;
using Liberty.Platform;

namespace Liberty.Video;

public sealed class MoviePlayer : IDisposable
{
    private const int EscapeKey = 0x1B;
    private const int ShiftKey = 0x10;

    private const int MaxWaitMilliseconds = 10;

    private readonly MovieReader _reader;
    private readonly PcmStream? _sound;
    private readonly GameWindow? _window;
    private readonly Stopwatch _stopwatch = new();
    private MovieFrame? _current;
    private bool _started;
    private bool _skipped;
    private bool _soundDrained;
    private double _stopwatchBase;

    private MoviePlayer(MovieReader reader, PcmStream? sound)
    {
        _reader = reader;
        _sound = sound;
        _window = GameWindow.Main;
        if (_window != null)
        {
            _window.KeyDown += OnKeyDown;
        }
    }

    public int FramesShown { get; private set; }

    public double Clock { get; private set; }

    public long AudioPlayed => _sound?.Played ?? 0;

    public static MoviePlayer? Open(string path)
    {
        string fullPath = Path.GetFullPath(path);
        MovieReader? reader = MovieReader.Open(fullPath, out string failure);
        if (reader == null)
        {
            Log.Warning($"Video: {fullPath} cannot be played: {failure}");
            return null;
        }

        PcmStream? sound = null;
        if (reader.AudioChannels != 0)
        {
            try
            {
                sound = new PcmStream(reader.AudioChannels, reader.AudioRate);
            }
            catch (InvalidOperationException exception)
            {
                Log.Once(LogSeverity.Warning, "Video: no sound", $"Video: the movies play without sound: {exception.Message}");
            }
        }
        reader.Play(sound);
        return new MoviePlayer(reader, sound);
    }

    public bool Update(ref VideoFrame frame)
    {
        bool playing = Update(out MovieFrame? picture, out int number);
        if (picture != null)
        {
            frame.Pixels = picture.Pixels;
            frame.Width = picture.Width;
            frame.Height = picture.Height;
            frame.Stride = picture.Stride;
        }
        frame.Number = number;
        return playing;
    }

    public bool Update(out MovieFrame? frame, out int number)
    {
        frame = _current;
        number = FramesShown;
        if (_skipped)
        {
            return false;
        }
        if (!_started)
        {
            if (!_reader.Prerolled)
            {
                _reader.WaitForFrame(MaxWaitMilliseconds);
                return true;
            }
            _sound?.Start();
            _stopwatch.Start();
            _started = true;
        }

        Clock = PlayedTime();
        MovieFrame? shown = _current;
        MovieFrame? next = _reader.Peek();
        while (next != null && next.Time <= Clock)
        {
            _reader.Take();
            if (_current != null)
            {
                _reader.Recycle(_current);
            }
            _current = next;
            next = _reader.Peek();
        }
        if (_current != shown)
        {
            FramesShown++;
        }
        frame = _current;
        number = FramesShown;

        if (next == null && _reader.Finished && (_sound == null || _sound.Queued == TimeSpan.Zero))
        {
            return false;
        }
        if (_current == shown)
        {
            if (next == null)
            {
                _reader.WaitForFrame(MaxWaitMilliseconds);
            }
            else
            {
                Thread.Sleep(Math.Clamp((int)Math.Ceiling((next.Time - Clock) * 1000), 1, MaxWaitMilliseconds));
            }
        }
        return true;
    }

    public void Dispose()
    {
        if (_window != null)
        {
            _window.KeyDown -= OnKeyDown;
        }
        _reader.Dispose();
        _sound?.Dispose();
    }

    private double PlayedTime()
    {
        if (_sound != null && !_soundDrained)
        {
            double played = _reader.AudioStart + (double)_sound.Played / _reader.AudioRate;
            if (!_reader.AudioEnded || _sound.Queued > TimeSpan.Zero)
            {
                return played;
            }
            _soundDrained = true;
            _stopwatchBase = played;
            _stopwatch.Restart();
        }
        return _stopwatchBase + _stopwatch.Elapsed.TotalSeconds;
    }

    private void OnKeyDown(int key)
    {
        if (key is EscapeKey or ShiftKey)
        {
            _skipped = true;
        }
    }
}
