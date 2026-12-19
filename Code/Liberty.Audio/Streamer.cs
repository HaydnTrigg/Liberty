using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Audio;

public static class Streamer
{
    private const float DefaultBufferSeconds = 1.0f;

    private const int UpdateIntervalMilliseconds = 40;
    private const int ShutdownWaitMilliseconds = 2000;

    internal static readonly Lock Sync = new();
    private static readonly List<AudioStream> s_streams = [];
    private static AudioEngine? s_engine;
    private static Thread? s_thread;
    private static volatile bool s_stopRequested;
    private static float s_bufferSeconds;

    public static bool Initialize(float seconds)
    {
        lock (Sync)
        {
            s_bufferSeconds = seconds != 0.0f ? seconds : DefaultBufferSeconds;
            if (s_thread != null)
            {
                return true;
            }
            s_engine = AudioEngine.Current;
            if (s_engine == null)
            {
                Log.Error("SoundStreamer: there is no audio engine.");
                return false;
            }
            s_stopRequested = false;
            s_thread = new Thread(Run) { Name = "Liberty.Audio streamer", IsBackground = true, Priority = ThreadPriority.Highest };
            s_thread.Start();
            return true;
        }
    }

    public static void Shutdown()
    {
        Thread? running;
        lock (Sync)
        {
            running = s_thread;
            s_thread = null;
            s_stopRequested = true;
        }
        running?.Join(ShutdownWaitMilliseconds);
        lock (Sync)
        {
            foreach (AudioStream stream in s_streams)
            {
                stream.Close();
            }
            s_streams.Clear();
            s_engine = null;
        }
    }

    public static AudioStream? Open(byte[] file, bool play, bool looping, string name)
    {
        lock (Sync)
        {
            AudioStream? stream = s_thread != null && s_engine != null ? AudioStream.Open(s_engine, file, play, looping, s_bufferSeconds, name) : null;
            if (stream == null)
            {
                AudioStatistics.StreamFailures++;
                return null;
            }
            s_streams.Add(stream);
            AudioStatistics.StreamsOpened++;
            return stream;
        }
    }

    internal static void Remove(AudioStream stream) => s_streams.Remove(stream);

    private static void Run()
    {
        while (!s_stopRequested)
        {
            lock (Sync)
            {
                foreach (AudioStream stream in s_streams)
                {
                    stream.Update();
                }
            }
            Thread.Sleep(UpdateIntervalMilliseconds);
        }
    }
}
