using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Audio;

public static class Streamer
{
    private const float DefaultBufferSeconds = 1.0f;
    private const int UpdateIntervalMs = 40;

    private static readonly Lock Sync = new();
    private static readonly Dictionary<int, AudioStream> Streams = [];
    private static AudioEngine? engine;
    private static Thread? thread;
    private static volatile bool stopRequested;
    private static float bufferSeconds;
    private static int nextHandle = 1;

    public static bool Init(float seconds)
    {
        lock (Sync)
        {
            bufferSeconds = seconds != 0.0f ? seconds : DefaultBufferSeconds;
            if (thread != null)
            {
                return true;
            }
            engine = AudioEngine.Acquire();
            if (engine == null)
            {
                Log.Error("SoundStreamer: failed to start the audio engine.");
                return false;
            }
            stopRequested = false;
            thread = new Thread(Run) { Name = "Liberty.Audio streamer", IsBackground = true, Priority = ThreadPriority.Highest };
            thread.Start();
            return true;
        }
    }

    public static void Shutdown()
    {
        Thread? running;
        lock (Sync)
        {
            running = thread;
            thread = null;
            stopRequested = true;
        }
        running?.Join(2000);
        lock (Sync)
        {
            foreach (AudioStream stream in Streams.Values)
            {
                stream.Dispose();
            }
            Streams.Clear();
            engine?.Release();
            engine = null;
        }
    }

    public static int Open(byte[] file, bool play, bool looping, string name)
    {
        lock (Sync)
        {
            AudioStream? stream = thread != null && engine != null ? AudioStream.Open(engine, file, looping, bufferSeconds, name) : null;
            if (stream == null)
            {
                AudioStats.StreamFailed();
                return 0;
            }
            if (play)
            {
                stream.RequestStart();
            }
            int handle = nextHandle;
            nextHandle = nextHandle == int.MaxValue ? 1 : nextHandle + 1;
            Streams.Add(handle, stream);
            AudioStats.StreamOpened();
            return handle;
        }
    }

    public static bool Close(int handle)
    {
        AudioStream? stream;
        lock (Sync)
        {
            if (!Streams.Remove(handle, out stream))
            {
                return false;
            }
        }
        stream.Dispose();
        return true;
    }

    public static bool Stop(int handle) => With(handle, stream => stream.Stop());

    public static bool Restart(int handle) => With(handle, stream => stream.Restart());

    public static bool SetVolume(int handle, int centibels) => With(handle, stream => stream.SetVolume(centibels));

    public static bool SetPan(int handle, int centibels) => With(handle, stream => stream.SetPan(centibels));

    public static StreamStatus GetStatus(int handle)
    {
        lock (Sync)
        {
            return Streams.TryGetValue(handle, out AudioStream? stream) ? stream.Status : StreamStatus.Invalid;
        }
    }

    private static bool With(int handle, Action<AudioStream> action)
    {
        lock (Sync)
        {
            if (!Streams.TryGetValue(handle, out AudioStream? stream))
            {
                return false;
            }
            action(stream);
            return true;
        }
    }

    private static void Run()
    {
        while (!stopRequested)
        {
            lock (Sync)
            {
                foreach (AudioStream stream in Streams.Values)
                {
                    stream.Update();
                }
            }
            Thread.Sleep(UpdateIntervalMs);
        }
    }
}
