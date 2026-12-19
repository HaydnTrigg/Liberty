using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Liberty.Client.Interface;
using Liberty.Platform.Interop;
using Liberty.Video;

namespace Liberty.Client.Test;

public static class MoviesRoute
{
    public static readonly TestRoute Route = new() { Name = "movies", Start = Start, Update = null, Prepare = Prepare, Movie = Movie };

    internal static readonly string[] s_shippedMovies = new string[] { "movies\\MGS_Logo_Final.wmv", "movies\\DA_Logo_Final.wmv", "movies\\FL_Intro.wmv" };

    internal static readonly VirtualKey[] s_skipKeys = new VirtualKey[] { VirtualKey.Escape, VirtualKey.Shift };

    internal const int MinFrames = 15;

    internal static readonly TimeSpan MinClock = TimeSpan.FromSeconds(0.5);

    internal const long MinAudioSampleFrames = 17640;

    internal const ulong CheckTime = 10000;

    internal const ulong SkipTime = 2000;

    internal const int GridColumns = 8;

    internal const int GridRows = 6;

    internal const int ChannelTolerance = 16;

    internal static int s_configuredMovies;

    internal static int s_startedMovies;

    internal static int s_skippedMovies;

    internal static MoviePlayer? s_movie;

    internal static bool s_reported;

    internal static bool s_skipPosted;

    internal static int s_lastCompared;

    internal static ulong s_stepStart;

    internal static string s_mismatch = "";

    public enum Match
    {
        MatchYes,

        MatchNo,

        MatchUntold,
    }

    internal static int Difference(uint firstPixel, uint secondPixel)
    {
        int most = 0;
        for (int shift = 0; shift < 24; shift += 8)
        {
            int difference = Math.Abs((int)((firstPixel >> shift) & 0xFF) - (int)((secondPixel >> shift) & 0xFF));
            most = difference > most ? difference : most;
        }
        return most;
    }

    internal static Match ComparePicture(MovieFrame frame, ref int largest)
    {
        int width = 0;
        int height = 0;
        if (!TestDriver.CapturePixels(out uint[] window, ref width, ref height))
        {
            s_mismatch = "the window could not be captured";
            return Match.MatchNo;
        }
        Rect place = MoviePicture.Place(frame.Width, frame.Height);
        if (place.Right > width || place.Bottom > height)
        {
            s_mismatch = $"the window ({width} x {height}) is smaller than the screen";
            return Match.MatchNo;
        }

        ReadOnlySpan<uint> pixels = MemoryMarshal.Cast<byte, uint>(frame.Pixels);
        int rowPixels = frame.Stride / 4;
        bool flipShows = false;
        bool mirrorShows = false;
        bool colorShows = false;
        largest = 0;
        for (int row = 0; row < GridRows; row++)
        {
            for (int column = 0; column < GridColumns; column++)
            {
                int frameX = frame.Width * (2 * column + 1) / (2 * GridColumns);
                int frameY = frame.Height * (2 * row + 1) / (2 * GridRows);
                int windowX = place.Left + frameX * (place.Right - place.Left) / frame.Width;
                int windowY = place.Top + frameY * (place.Bottom - place.Top) / frame.Height;
                uint movie = pixels[frameY * rowPixels + frameX];
                uint shown = window[windowY * width + windowX];
                int difference = Difference(movie, shown);
                largest = difference > largest ? difference : largest;
                if (difference > ChannelTolerance)
                {
                    s_mismatch = $"at {windowX}, {windowY} the window shows {(shown & 0xFFFFFF):X6}, the movie {(movie & 0xFFFFFF):X6}";
                    return Match.MatchNo;
                }
                flipShows = flipShows || Difference(movie, pixels[(frame.Height - 1 - frameY) * rowPixels + frameX]) > ChannelTolerance;
                mirrorShows = mirrorShows || Difference(movie, pixels[frameY * rowPixels + frame.Width - 1 - frameX]) > ChannelTolerance;
                colorShows = colorShows || Math.Abs((int)((movie >> 16) & 0xFF) - (int)(movie & 0xFF)) > ChannelTolerance;
            }
        }
        int middleX = (place.Left + place.Right) / 2;
        int middleY = (place.Top + place.Bottom) / 2;
        int[][] edges = new int[][]
        {
            new int[] { place.Left, middleY, place.Left - 1, middleY },
            new int[] { place.Right - 1, middleY, place.Right, middleY },
            new int[] { middleX, place.Top, middleX, place.Top - 1 },
            new int[] { middleX, place.Bottom - 1, middleX, place.Bottom },
        };
        foreach (int[] edge in edges)
        {
            int frameX = (edge[0] - place.Left) * frame.Width / (place.Right - place.Left);
            int frameY = (edge[1] - place.Top) * frame.Height / (place.Bottom - place.Top);
            uint movie = pixels[frameY * rowPixels + frameX];
            uint shown = window[edge[1] * width + edge[0]];
            if (Difference(movie, shown) > ChannelTolerance)
            {
                s_mismatch = $"at the edge {edge[0]}, {edge[1]} the window shows {(shown & 0xFFFFFF):X6}, the movie {(movie & 0xFFFFFF):X6}";
                return Match.MatchNo;
            }
            if (edge[2] >= 0 && edge[2] < width && edge[3] >= 0 && edge[3] < height &&
                Difference(window[edge[3] * width + edge[2]], 0) > ChannelTolerance)
            {
                s_mismatch = $"at {edge[2]}, {edge[3]}, beside the picture, the window shows {(window[edge[3] * width + edge[2]] & 0xFFFFFF):X6}";
                return Match.MatchNo;
            }
        }
        return flipShows && mirrorShows && colorShows ? Match.MatchYes : Match.MatchUntold;
    }

    internal static VirtualKey SkipKey() => s_skipKeys[(s_startedMovies - 1) % s_skipKeys.Length];

    internal static void Fail(string why) => TestDriver.Finish(false, why);

    internal static void Prepare()
    {
        foreach (string movie in ClientConfig.Current.MovieFiles)
        {
            s_configuredMovies += movie.Length != 0 ? 1 : 0;
        }
        if (s_configuredMovies == 0)
        {
            foreach (string movie in s_shippedMovies)
            {
                ClientConfig.Current.MovieFiles[s_configuredMovies++] = movie;
            }
            TestDriver.Report("no movie_file: the shipped movies");
        }
    }

    internal static void Movie(MoviePlayer movie)
    {
        ulong now = (ulong)Environment.TickCount64;
        MovieFrame frame = movie.Frame;

        if (movie != s_movie)
        {
            if (s_skipPosted && now - s_stepStart > SkipTime)
            {
                Fail($"movie {(s_startedMovies + 1)} started {(now - s_stepStart)} ms after the skip");
                return;
            }
            s_startedMovies++;
            s_movie = movie;
            s_reported = false;
            s_skipPosted = false;
            s_lastCompared = 0;
            s_mismatch = "";
            s_stepStart = now;
        }

        if (s_skipPosted)
        {
            if (now - s_stepStart > SkipTime)
            {
                Fail($"{SkipKey()} did not skip movie {s_startedMovies}");
            }
            return;
        }

        if (movie.FramesShown < MinFrames || movie.Clock < MinClock || movie.AudioPlayed < MinAudioSampleFrames)
        {
            if (now - s_stepStart > CheckTime)
            {
                Fail(string.Create(CultureInfo.InvariantCulture, $"movie {s_startedMovies} did not play: {movie.FramesShown} pictures, {movie.Clock.TotalSeconds:F2} s, {movie.AudioPlayed} sound frames"));
            }
            return;
        }
        if (!s_reported)
        {
            TestDriver.Report($"movie {s_startedMovies} playing ({frame.Width} x {frame.Height})");
            s_reported = true;
        }

        if (movie.FramesShown == s_lastCompared)
        {
            return;
        }
        s_lastCompared = movie.FramesShown;
        int largest = 0;
        Match match = ComparePicture(frame, ref largest);
        if (match != Match.MatchYes)
        {
            if (now - s_stepStart > CheckTime)
            {
                Fail($"movie {s_startedMovies}: {(s_mismatch.Length != 0 ? s_mismatch : "no picture could show a flip or a colour swap")}");
            }
            return;
        }
        TestDriver.Report($"movie {s_startedMovies} picture matches the window (largest difference {largest})");

        TestDriver.PostKey(SkipKey());
        TestDriver.Report($"movie {s_startedMovies} skipped with {SkipKey()}");
        s_skipPosted = true;
        s_skippedMovies++;
        s_stepStart = now;
    }

    internal static void Start()
    {
        if (s_startedMovies != s_configuredMovies || s_skippedMovies != s_configuredMovies)
        {
            Fail($"{s_startedMovies} of {s_configuredMovies} movies seen, {s_skippedMovies} skipped");
            return;
        }
        TestDriver.Finish(true, null);
    }
}
