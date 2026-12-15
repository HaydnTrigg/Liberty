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

    private static readonly Lock s_sync = new();
    private static readonly Dictionary<int, AudioStream> s_streams = [];
    private static AudioEngine? s_engine;
    private static Thread? s_thread;
    private static volatile bool s_stopRequested;
    private static float s_bufferSeconds;
    private static int s_nextHandle = 1;

    public static bool Initialize(float seconds)
    {
        lock (s_sync)
        {
            s_bufferSeconds = seconds != 0.0f ? seconds : DefaultBufferSeconds;
            if (s_thread != null)
            {
                return true;
            }
            s_engine = AudioEngine.Acquire();
            if (s_engine == null)
            {
                Log.Error("SoundStreamer: failed to start the audio engine.");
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
        lock (s_sync)
        {
            running = s_thread;
            s_thread = null;
            s_stopRequested = true;
        }
        running?.Join(ShutdownWaitMilliseconds);
        lock (s_sync)
        {
            foreach (AudioStream stream in s_streams.Values)
            {
                stream.Dispose();
            }
            s_streams.Clear();
            s_engine?.Release();
            s_engine = null;
        }
    }

    public static int Open(byte[] file, bool play, bool looping, string name)
    {
        lock (s_sync)
        {
            AudioStream? stream = s_thread != null && s_engine != null ? AudioStream.Open(s_engine, file, looping, s_bufferSeconds, name) : null;
            if (stream == null)
            {
                AudioStatistics.StreamFailed();
                return 0;
            }
            if (play)
            {
                stream.RequestStart();
            }
            int handle = s_nextHandle;
            s_nextHandle = s_nextHandle == int.MaxValue ? 1 : s_nextHandle + 1;
            s_streams.Add(handle, stream);
            AudioStatistics.StreamOpened();
            return handle;
        }
    }

    public static bool Close(int handle)
    {
        AudioStream? stream;
        lock (s_sync)
        {
            if (!s_streams.Remove(handle, out stream))
            {
                return false;
            }
        }
        stream.Dispose();
        return true;
    }

    public static void Stop(int handle) => With(handle, stream => stream.Stop());

    public static void Restart(int handle) => With(handle, stream => stream.Restart());

    public static void SetVolume(int handle, int centibels) => With(handle, stream => stream.SetVolume(centibels));

    public static void SetPan(int handle, int centibels) => With(handle, stream => stream.SetPan(centibels));

    public static StreamStatus GetStatus(int handle)
    {
        lock (s_sync)
        {
            return s_streams.TryGetValue(handle, out AudioStream? stream) ? stream.Status : StreamStatus.Invalid;
        }
    }

    private static void With(int handle, Action<AudioStream> action)
    {
        lock (s_sync)
        {
            if (!s_streams.TryGetValue(handle, out AudioStream? stream))
            {
                return;
            }
            action(stream);
        }
    }

    private static void Run()
    {
        while (!s_stopRequested)
        {
            lock (s_sync)
            {
                foreach (AudioStream stream in s_streams.Values)
                {
                    stream.Update();
                }
            }
            Thread.Sleep(UpdateIntervalMilliseconds);
        }
    }
}
