using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Liberty.Audio;
using Liberty.Platform;
using Liberty.Video.Interop;

namespace Liberty.Video;

internal sealed class MovieReader : IDisposable
{
    private const int FramePoolSize = 10;

    private static readonly TimeSpan s_soundDecodedAhead = TimeSpan.FromSeconds(0.5);

    private const int RoomWaitMilliseconds = 5;

    private readonly object _sync = new();
    private readonly string _path;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _opened = new();
    private readonly ManualResetEventSlim _playing = new();
    private readonly Queue<MovieFrame> _ready = new();
    private readonly Stack<MovieFrame> _free = new();
    private int _framesMade;
    private int _sourceStride;
    private PcmStream? _sound;
    private bool _stopping;
    private string? _failure;

    private MovieReader(string path)
    {
        _path = path;
        _thread = new Thread(Run) { Name = "Liberty.Video reader", IsBackground = true };
        _thread.SetApartmentState(ApartmentState.MTA);
    }

    private PcmStream Sound => _sound ?? throw new InvalidOperationException("The movie's sound is not decoded.");

    public int Width { get; private set; }

    public int Height { get; private set; }

    public int AudioChannels { get; private set; }

    public int AudioRate { get; private set; }

    public double AudioStart { get; private set; }

    public bool AudioEnded { get; private set; }

    public bool Finished { get; private set; }

    public bool Prerolled { get; private set; }

    public static MovieReader? Open(string path, out string failure)
    {
        MovieReader reader = new(path);
        reader._thread.Start();
        reader._opened.Wait();
        if (reader._failure != null)
        {
            failure = reader._failure;
            reader.Dispose();
            return null;
        }
        failure = "";
        return reader;
    }

    public void Play(PcmStream? stream)
    {
        _sound = stream;
        if (stream == null)
        {
            AudioEnded = true;
        }
        _playing.Set();
    }

    public MovieFrame? Peek()
    {
        lock (_sync)
        {
            return _ready.Count > 0 ? _ready.Peek() : null;
        }
    }

    public void Take()
    {
        lock (_sync)
        {
            _ready.Dequeue();
        }
    }

    public void Recycle(MovieFrame frame)
    {
        lock (_sync)
        {
            if (frame.Width == Width && frame.Height == Height)
            {
                _free.Push(frame);
            }
            else
            {
                _framesMade--;
            }
            Monitor.PulseAll(_sync);
        }
    }

    public void WaitForFrame(int milliseconds)
    {
        lock (_sync)
        {
            Monitor.Wait(_sync, milliseconds);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _stopping = true;
            Monitor.PulseAll(_sync);
        }
        _playing.Set();
        if (_thread.IsAlive)
        {
            _thread.Join();
        }
        _opened.Dispose();
        _playing.Dispose();
    }

    private void Run()
    {
        int started = MediaFoundation.MFStartup(MediaFoundation.Version, MediaFoundation.StartupFull);
        if (started < 0)
        {
            _failure = $"Media Foundation did not start (0x{started:X8})";
            Finish();
            return;
        }
        try
        {
            using SourceReader? reader = OpenReader();
            _opened.Set();
            if (reader != null)
            {
                _playing.Wait();
                if (!_stopping)
                {
                    if (AudioChannels != 0 && _sound == null)
                    {
                        reader.SetStreamSelection(MediaFoundation.FirstAudioStream, false);
                    }
                    Decode(reader);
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
        lock (_sync)
        {
            Finished = true;
            Prerolled = true;
            AudioEnded = true;
            Monitor.PulseAll(_sync);
        }
        _opened.Set();
    }

    private SourceReader? OpenReader()
    {
        int result = MediaFoundation.CreateAttributes(1, out Attributes? created);
        using Attributes? attributes = created;
        if (result < 0 || attributes == null)
        {
            _failure = $"no attributes (0x{result:X8})";
            return null;
        }
        attributes.SetUInt32(MediaFoundation.EnableVideoProcessing, 1);

        result = MediaFoundation.CreateSourceReaderFromUrl(_path, attributes, out SourceReader? reader);
        if (result < 0 || reader == null)
        {
            reader?.Dispose();
            _failure = $"it cannot be opened (0x{result:X8})";
            return null;
        }

        reader.SetStreamSelection(MediaFoundation.AllStreams, false);
        result = reader.SetStreamSelection(MediaFoundation.FirstVideoStream, true);
        if (result >= 0)
        {
            result = SetFormat(reader, MediaFoundation.FirstVideoStream, MediaFoundation.VideoMediaType, MediaFoundation.Rgb32Format);
        }
        if (result < 0 || !ReadVideoFormat(reader))
        {
            _failure = $"it has no video that decodes to RGB32 (0x{result:X8})";
            reader.Dispose();
            return null;
        }

        if (reader.SetStreamSelection(MediaFoundation.FirstAudioStream, true) >= 0 &&
            SetFormat(reader, MediaFoundation.FirstAudioStream, MediaFoundation.AudioMediaType, MediaFoundation.PcmFormat) >= 0)
        {
            ReadAudioFormat(reader);
        }
        if (AudioChannels == 0)
        {
            reader.SetStreamSelection(MediaFoundation.FirstAudioStream, false);
        }
        return reader;
    }

    private static int SetFormat(SourceReader reader, uint stream, in Guid majorType, in Guid subtype)
    {
        int result = MediaFoundation.CreateMediaType(out Attributes? created);
        using Attributes? type = created;
        if (result < 0 || type == null)
        {
            return result;
        }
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
        int result = reader.GetCurrentMediaType(MediaFoundation.FirstVideoStream, out Attributes? current);
        using Attributes? type = current;
        if (result < 0 || type == null)
        {
            return false;
        }
        if (type.GetUInt64(MediaFoundation.FrameSize, out ulong size) < 0)
        {
            return false;
        }
        int width = (int)(size >> 32);
        int height = (int)(uint)size;
        if (type.GetUInt32(MediaFoundation.DefaultStride, out uint stride) < 0)
        {
            stride = (uint)width * MovieFrame.BytesPerPixel;
        }
        if (width <= 0 || height <= 0 || Math.Abs((int)stride) < width * MovieFrame.BytesPerPixel)
        {
            return false;
        }
        lock (_sync)
        {
            if (width != Width || height != Height)
            {
                _framesMade -= _free.Count;
                _free.Clear();
            }
            Width = width;
            Height = height;
            _sourceStride = (int)stride;
        }
        return true;
    }

    private void ReadAudioFormat(SourceReader reader)
    {
        int result = reader.GetCurrentMediaType(MediaFoundation.FirstAudioStream, out Attributes? current);
        using Attributes? type = current;
        if (result < 0 || type == null)
        {
            return;
        }
        if (type.GetUInt32(MediaFoundation.AudioChannels, out uint channels) >= 0 &&
            type.GetUInt32(MediaFoundation.AudioSamplesPerSecond, out uint rate) >= 0 &&
            type.GetUInt32(MediaFoundation.AudioBitsPerSample, out uint bits) >= 0 &&
            channels is 1 or SourcePcm.MaxChannels && bits == SourcePcm.SampleBits && rate > 0)
        {
            AudioChannels = (int)channels;
            AudioRate = (int)rate;
        }
    }

    private void Decode(SourceReader reader)
    {
        bool videoEnded = false;
        bool audioEnded = _sound == null || AudioChannels == 0;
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
            int result = reader.ReadSample(stream, out _, out uint flags, out long time, out Sample? read);
            using Sample? sample = read;
            if (result < 0 || (flags & MediaFoundation.ReaderError) != 0)
            {
                Log.Error($"Video: reading {_path} failed (0x{result:X8})");
                return;
            }
            if (video && (flags & MediaFoundation.ReaderCurrentMediaTypeChanged) != 0 && !ReadVideoFormat(reader))
            {
                Log.Error($"Video: {_path} changed to a picture format it cannot show");
                return;
            }

            double seconds = time / (double)TimeSpan.TicksPerSecond;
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
        lock (_sync)
        {
            while (!_stopping)
            {
                if (video ? _free.Count > 0 || _framesMade < FramePoolSize : Sound.Queued < s_soundDecodedAhead)
                {
                    return true;
                }
                Prerolled = true;
                Monitor.Wait(_sync, RoomWaitMilliseconds);
            }
            return false;
        }
    }

    private void AddFrame(Sample sample, double time)
    {
        if (sample.ConvertToContiguousBuffer(out MediaBuffer? converted) < 0 || converted == null)
        {
            converted?.Dispose();
            return;
        }
        using MediaBuffer buffer = converted;
        buffer.Read(pixels => CopyFrame(pixels, time));
    }

    private void CopyFrame(ReadOnlySpan<byte> pixels, double time)
    {
        MovieFrame frame;
        int rowBytes;
        int stride;
        lock (_sync)
        {
            if (_free.Count > 0)
            {
                frame = _free.Pop();
            }
            else
            {
                frame = new MovieFrame(Width, Height);
                _framesMade++;
            }
            rowBytes = frame.Stride;
            stride = _sourceStride;
        }
        if ((long)Math.Abs(stride) * (frame.Height - 1) + rowBytes > pixels.Length)
        {
            Recycle(frame);
            return;
        }
        for (int row = 0; row < frame.Height; row++)
        {
            int source = stride >= 0 ? row * stride : (frame.Height - 1 - row) * -stride;
            pixels.Slice(source, rowBytes).CopyTo(frame.Pixels.AsSpan(row * rowBytes, rowBytes));
        }
        frame.Time = time;
        lock (_sync)
        {
            _ready.Enqueue(frame);
            Monitor.PulseAll(_sync);
        }
    }

    private void AddSound(Sample sample)
    {
        if (sample.ConvertToContiguousBuffer(out MediaBuffer? converted) < 0 || converted == null)
        {
            converted?.Dispose();
            return;
        }
        using MediaBuffer buffer = converted;
        int frameBytes = AudioChannels * sizeof(short);
        buffer.Read(bytes => Sound.Write(MemoryMarshal.Cast<byte, short>(bytes[..(bytes.Length - bytes.Length % frameBytes)])));
    }
}
