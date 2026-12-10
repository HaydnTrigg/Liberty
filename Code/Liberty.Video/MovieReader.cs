using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Audio;
using Liberty.Platform;
using Liberty.Platform.Interop;
using Liberty.Video.Interop;

namespace Liberty.Video;

internal sealed unsafe class MovieReader : IDisposable
{
    private const int FrameCount = 10;

    private static readonly TimeSpan SoundAhead = TimeSpan.FromSeconds(0.5);

    private const int RoomWaitMilliseconds = 5;

    private readonly object sync = new();
    private readonly string path;
    private readonly Thread thread;
    private readonly ManualResetEventSlim opened = new();
    private readonly ManualResetEventSlim playing = new();
    private readonly Queue<MovieFrame> ready = new();
    private readonly Stack<MovieFrame> free = new();
    private int framesMade;
    private int sourceStride;
    private PcmStream? sound;
    private bool stopping;
    private string? failure;

    private MovieReader(string path)
    {
        this.path = path;
        thread = new Thread(Run) { Name = "Liberty.Video reader", IsBackground = true };
        thread.SetApartmentState(ApartmentState.MTA);
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public int AudioChannels { get; private set; }

    public int AudioRate { get; private set; }

    public double AudioStart { get; private set; }

    public bool AudioEnded { get; private set; }

    public bool Finished { get; private set; }

    public bool Prerolled { get; private set; }

    public static MovieReader? Open(string path, out string why)
    {
        MovieReader reader = new(path);
        reader.thread.Start();
        reader.opened.Wait();
        if (reader.failure != null)
        {
            why = reader.failure;
            reader.Dispose();
            return null;
        }
        why = "";
        return reader;
    }

    public void Play(PcmStream? stream)
    {
        sound = stream;
        if (stream == null)
        {
            AudioEnded = true;
        }
        playing.Set();
    }

    public MovieFrame? Peek()
    {
        lock (sync)
        {
            return ready.Count > 0 ? ready.Peek() : null;
        }
    }

    public MovieFrame Take()
    {
        lock (sync)
        {
            return ready.Dequeue();
        }
    }

    public void Recycle(MovieFrame frame)
    {
        lock (sync)
        {
            if (frame.Width == Width && frame.Height == Height)
            {
                free.Push(frame);
            }
            else
            {
                framesMade--;
            }
            Monitor.PulseAll(sync);
        }
    }

    public void WaitForFrame(int milliseconds)
    {
        lock (sync)
        {
            Monitor.Wait(sync, milliseconds);
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            stopping = true;
            Monitor.PulseAll(sync);
        }
        playing.Set();
        if (thread.IsAlive)
        {
            thread.Join();
        }
        opened.Dispose();
        playing.Dispose();
    }

    private void Run()
    {
        int started = MediaFoundation.MFStartup(MediaFoundation.Version, MediaFoundation.StartupFull);
        if (started < 0)
        {
            failure = $"Media Foundation did not start (0x{started:X8})";
            Finish();
            return;
        }
        try
        {
            using ComPtr<SourceReader> reader = OpenReader();
            opened.Set();
            if (!reader.IsNull)
            {
                playing.Wait();
                if (!stopping)
                {
                    if (AudioChannels != 0 && sound == null)
                    {
                        reader.Pointer->SetStreamSelection(MediaFoundation.FirstAudioStream, false);
                    }
                    Decode(reader.Pointer);
                }
            }
        }
        finally
        {
            MediaFoundation.MFShutdown();
            Finish();
        }
    }

    private void Finish()
    {
        lock (sync)
        {
            Finished = true;
            Prerolled = true;
            AudioEnded = true;
            Monitor.PulseAll(sync);
        }
        opened.Set();
    }

    private ComPtr<SourceReader> OpenReader()
    {
        Attributes* attributes = null;
        int result = MediaFoundation.MFCreateAttributes(&attributes, 1);
        if (result < 0)
        {
            failure = $"no attributes (0x{result:X8})";
            return default;
        }
        using ComPtr<Attributes> ownedAttributes = new(attributes);
        attributes->SetUInt32(MediaFoundation.EnableVideoProcessing, 1);

        SourceReader* created = null;
        fixed (char* url = path)
        {
            result = MediaFoundation.MFCreateSourceReaderFromURL(url, attributes, &created);
        }
        if (result < 0)
        {
            failure = $"it cannot be opened (0x{result:X8})";
            return default;
        }
        ComPtr<SourceReader> reader = new(created);

        created->SetStreamSelection(MediaFoundation.AllStreams, false);
        result = created->SetStreamSelection(MediaFoundation.FirstVideoStream, true);
        if (result >= 0)
        {
            result = SetFormat(created, MediaFoundation.FirstVideoStream, MediaFoundation.VideoMediaType, MediaFoundation.Rgb32Format);
        }
        if (result < 0 || !ReadVideoFormat(created))
        {
            failure = $"it has no video that decodes to RGB32 (0x{result:X8})";
            reader.Dispose();
            return default;
        }

        if (created->SetStreamSelection(MediaFoundation.FirstAudioStream, true) >= 0 &&
            SetFormat(created, MediaFoundation.FirstAudioStream, MediaFoundation.AudioMediaType, MediaFoundation.PcmFormat) >= 0)
        {
            ReadAudioFormat(created);
        }
        if (AudioChannels == 0)
        {
            created->SetStreamSelection(MediaFoundation.FirstAudioStream, false);
        }
        return reader;
    }

    private static int SetFormat(SourceReader* reader, uint stream, in Guid majorType, in Guid subtype)
    {
        Attributes* type = null;
        int result = MediaFoundation.MFCreateMediaType(&type);
        if (result < 0)
        {
            return result;
        }
        using ComPtr<Attributes> ownedType = new(type);
        type->SetGuid(MediaFoundation.MajorType, majorType);
        type->SetGuid(MediaFoundation.Subtype, subtype);
        if (majorType == MediaFoundation.AudioMediaType)
        {
            type->SetUInt32(MediaFoundation.AudioBitsPerSample, 16);
        }
        return reader->SetCurrentMediaType(stream, type);
    }

    private bool ReadVideoFormat(SourceReader* reader)
    {
        Attributes* type = null;
        if (reader->GetCurrentMediaType(MediaFoundation.FirstVideoStream, &type) < 0)
        {
            return false;
        }
        using ComPtr<Attributes> ownedType = new(type);
        ulong size = 0;
        if (type->GetUInt64(MediaFoundation.FrameSize, &size) < 0)
        {
            return false;
        }
        int width = (int)(size >> 32);
        int height = (int)(uint)size;
        uint stride = 0;
        if (type->GetUInt32(MediaFoundation.DefaultStride, &stride) < 0)
        {
            stride = (uint)width * 4;
        }
        if (width <= 0 || height <= 0 || Math.Abs((int)stride) < width * 4)
        {
            return false;
        }
        lock (sync)
        {
            if (width != Width || height != Height)
            {
                framesMade -= free.Count;
                free.Clear();
            }
            Width = width;
            Height = height;
            sourceStride = (int)stride;
        }
        return true;
    }

    private void ReadAudioFormat(SourceReader* reader)
    {
        Attributes* type = null;
        if (reader->GetCurrentMediaType(MediaFoundation.FirstAudioStream, &type) < 0)
        {
            return;
        }
        using ComPtr<Attributes> ownedType = new(type);
        uint channels = 0;
        uint rate = 0;
        uint bits = 0;
        if (type->GetUInt32(MediaFoundation.AudioChannels, &channels) >= 0 &&
            type->GetUInt32(MediaFoundation.AudioSamplesPerSecond, &rate) >= 0 &&
            type->GetUInt32(MediaFoundation.AudioBitsPerSample, &bits) >= 0 &&
            channels is 1 or 2 && bits == 16 && rate > 0)
        {
            AudioChannels = (int)channels;
            AudioRate = (int)rate;
        }
    }

    private void Decode(SourceReader* reader)
    {
        bool videoEnded = false;
        bool audioEnded = sound == null || AudioChannels == 0;
        double videoTime = 0;
        double audioTime = 0;
        bool audioBegun = false;
        while (!videoEnded || !audioEnded)
        {
            bool video = !videoEnded && (audioEnded || videoTime <= audioTime);
            if (!WaitForRoom(video))
            {
                return;
            }

            uint stream = video ? MediaFoundation.FirstVideoStream : MediaFoundation.FirstAudioStream;
            uint actualStream = 0;
            uint flags = 0;
            long time = 0;
            Sample* sample = null;
            int result = reader->ReadSample(stream, &actualStream, &flags, &time, &sample);
            using ComPtr<Sample> ownedSample = new(sample);
            if (result < 0 || (flags & MediaFoundation.ReaderError) != 0)
            {
                Log.Error($"Video: reading {path} failed (0x{result:X8})");
                return;
            }
            if (video && (flags & MediaFoundation.ReaderCurrentMediaTypeChanged) != 0 && !ReadVideoFormat(reader))
            {
                Log.Error($"Video: {path} changed to a picture format it cannot show");
                return;
            }

            double seconds = time / 1e7;
            if (video)
            {
                videoTime = seconds;
                if (sample != null)
                {
                    AddFrame(sample, seconds);
                }
                videoEnded = (flags & MediaFoundation.ReaderEndOfStream) != 0;
            }
            else
            {
                audioTime = seconds;
                if (sample != null)
                {
                    if (!audioBegun)
                    {
                        AudioStart = seconds;
                        audioBegun = true;
                    }
                    AddSound(sample);
                }
                audioEnded = (flags & MediaFoundation.ReaderEndOfStream) != 0;
                AudioEnded = audioEnded;
            }
        }
    }

    private bool WaitForRoom(bool video)
    {
        lock (sync)
        {
            while (!stopping)
            {
                if (video ? free.Count > 0 || framesMade < FrameCount : sound!.Queued < SoundAhead)
                {
                    return true;
                }
                Prerolled = true;
                Monitor.Wait(sync, RoomWaitMilliseconds);
            }
            return false;
        }
    }

    private void AddFrame(Sample* sample, double time)
    {
        MediaBuffer* buffer = null;
        if (sample->ConvertToContiguousBuffer(&buffer) < 0)
        {
            return;
        }
        using ComPtr<MediaBuffer> ownedBuffer = new(buffer);
        byte* data = null;
        uint maxLength = 0;
        uint length = 0;
        if (buffer->Lock(&data, &maxLength, &length) < 0)
        {
            return;
        }
        try
        {
            MovieFrame frame;
            int rowBytes;
            int stride;
            lock (sync)
            {
                if (free.Count > 0)
                {
                    frame = free.Pop();
                }
                else
                {
                    frame = new MovieFrame(Width, Height);
                    framesMade++;
                }
                rowBytes = frame.Stride;
                stride = sourceStride;
            }
            if ((long)Math.Abs(stride) * (frame.Height - 1) + rowBytes > length)
            {
                Recycle(frame);
                return;
            }
            for (int row = 0; row < frame.Height; row++)
            {
                byte* source = stride >= 0 ? data + (long)row * stride : data + (long)(frame.Height - 1 - row) * -stride;
                new ReadOnlySpan<byte>(source, rowBytes).CopyTo(frame.Pixels.AsSpan(row * rowBytes, rowBytes));
            }
            frame.Time = time;
            lock (sync)
            {
                ready.Enqueue(frame);
                Monitor.PulseAll(sync);
            }
        }
        finally
        {
            buffer->Unlock();
        }
    }

    private void AddSound(Sample* sample)
    {
        MediaBuffer* buffer = null;
        if (sample->ConvertToContiguousBuffer(&buffer) < 0)
        {
            return;
        }
        using ComPtr<MediaBuffer> ownedBuffer = new(buffer);
        byte* data = null;
        uint maxLength = 0;
        uint length = 0;
        if (buffer->Lock(&data, &maxLength, &length) < 0)
        {
            return;
        }
        try
        {
            int frameBytes = AudioChannels * sizeof(short);
            sound!.Write(new ReadOnlySpan<short>(data, (int)(length - length % frameBytes) / sizeof(short)));
        }
        finally
        {
            buffer->Unlock();
        }
    }
}
