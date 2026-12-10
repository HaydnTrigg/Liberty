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

    private readonly MovieReader reader;
    private readonly PcmStream? sound;
    private readonly GameWindow? window;
    private readonly Stopwatch stopwatch = new();
    private MovieFrame? current;
    private bool started;
    private bool skipped;
    private bool soundDrained;
    private double stopwatchBase;

    private MoviePlayer(MovieReader reader, PcmStream? sound)
    {
        this.reader = reader;
        this.sound = sound;
        window = GameWindow.Main;
        if (window != null)
        {
            window.KeyDown += OnKeyDown;
        }
    }

    public int FramesShown { get; private set; }

    public int FramesDropped { get; private set; }

    public double Clock { get; private set; }

    public long AudioPlayed => sound?.Played ?? 0;

    public static MoviePlayer? Open(string path)
    {
        string fullPath = Path.GetFullPath(path);
        MovieReader? reader = MovieReader.Open(fullPath, out string why);
        if (reader == null)
        {
            Log.Warning($"Video: {fullPath} cannot be played: {why}");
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
        frame = current;
        number = FramesShown;
        if (skipped)
        {
            return false;
        }
        if (!started)
        {
            if (!reader.Prerolled)
            {
                reader.WaitForFrame(MaxWaitMilliseconds);
                return true;
            }
            sound?.Start();
            stopwatch.Start();
            started = true;
        }

        Clock = PlayedTime();
        MovieFrame? shown = current;
        MovieFrame? next = reader.Peek();
        while (next != null && next.Time <= Clock)
        {
            reader.Take();
            if (current != null)
            {
                reader.Recycle(current);
                if (current != shown)
                {
                    FramesDropped++;
                }
            }
            current = next;
            next = reader.Peek();
        }
        if (current != shown)
        {
            FramesShown++;
        }
        frame = current;
        number = FramesShown;

        if (next == null && reader.Finished && (sound == null || sound.Queued == TimeSpan.Zero))
        {
            return false;
        }
        if (current == shown)
        {
            if (next == null)
            {
                reader.WaitForFrame(MaxWaitMilliseconds);
            }
            else
            {
                Thread.Sleep(Math.Clamp((int)Math.Ceiling((next.Time - Clock) * 1000), 1, MaxWaitMilliseconds));
            }
        }
        return true;
    }

    public void Skip() => skipped = true;

    public void Dispose()
    {
        if (window != null)
        {
            window.KeyDown -= OnKeyDown;
        }
        reader.Dispose();
        sound?.Dispose();
    }

    private double PlayedTime()
    {
        if (sound != null && !soundDrained)
        {
            double played = reader.AudioStart + (double)sound.Played / reader.AudioRate;
            if (!reader.AudioEnded || sound.Queued > TimeSpan.Zero)
            {
                return played;
            }
            soundDrained = true;
            stopwatchBase = played;
            stopwatch.Restart();
        }
        return stopwatchBase + stopwatch.Elapsed.TotalSeconds;
    }

    private void OnKeyDown(int key)
    {
        if (key is EscapeKey or ShiftKey)
        {
            skipped = true;
        }
    }
}
