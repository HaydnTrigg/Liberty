using System;
using System.Runtime.InteropServices;
using Liberty.Audio.Decoding;

namespace Liberty.Audio;

public sealed class SoundArchetype
{
    public const float MaxPitch = 100.0f;
    internal const uint MinFrequency = 100;
    private const int MinBytes = 4;
    private const int MaxBytes = 0x0FFFFFFF;

    private SoundArchetype(int channels, int bitsPerSample, int samplesPerSecond, byte[] samples, int sampleCount, ArchetypeOptions options)
    {
        Channels = channels;
        BitsPerSample = bitsPerSample;
        SamplesPerSecond = samplesPerSecond;
        Samples = samples;
        SampleCount = sampleCount;
        Options = options;
        DurationMilliseconds = (uint)(1000ul * (uint)sampleCount / (uint)samplesPerSecond);
    }

    public int Channels { get; }

    public int BitsPerSample { get; }

    public int SamplesPerSecond { get; }

    public int FrameBytes => Channels * BitsPerSample / 8;

    internal byte[] Samples { get; }

    public int SampleCount { get; }

    public bool Destroyed { get; internal set; }

    public string Name { get; internal set; } = "";

    public uint DurationMilliseconds { get; }

    public ArchetypeOptions Options { get; }

    public bool Is3D { get; private init; }

    public bool IsPan { get; private init; }

    public bool HasFrequencyControl => Options.HasFrequencyControl;

    public bool MutesAtMaxDistance { get; private init; }

    public float BaseAttenuation { get; set => field = Math.Clamp(value, -100.0f, 0.0f); }

    public uint Duration(float pitch) => (uint)Platform.FloatConversion.DoubleToLong(DurationMilliseconds / PitchFactor(pitch));

    internal static double PitchFactor(float pitch) => Math.Pow(2.0, Math.Clamp(pitch, -MaxPitch, MaxPitch) * 0.01f);

    internal static SoundArchetype? Create(byte[] file, ArchetypeOptions options, bool threeDByDefault, string name)
    {
        if (WaveFile.Open(file, name) is not WaveFile wave)
        {
            return null;
        }
        int channels = wave.Channels;
        int bits = wave.BitsPerSample;
        int rate = wave.SamplesPerSecond;
        ReadOnlySpan<byte> pcm = wave.Data(file);
        if (wave.FormatTag == WaveFile.Mp3Format)
        {
            if (Mp3Decoder.DecodeAll(pcm, out channels, out rate) is not short[] samples)
            {
                WaveFile.Failed(name, "no MPEG Layer III frame");
                return null;
            }
            bits = SourcePcm.SampleBits;
            pcm = MemoryMarshal.AsBytes(Trim(samples, channels, wave));
        }
        int length = pcm.Length;
        if (channels is not (1 or SourcePcm.MaxChannels) || bits is not (8 or SourcePcm.SampleBits) || rate < MinFrequency || length < MinBytes || length > MaxBytes)
        {
            Platform.Log.Warning($"SoundMgr:Couldn't load wav file <{name}>.");
            return null;
        }
        int frameBytes = channels * bits / 8;
        int sampleCount = length / frameBytes;

        if (options.Is3D && options.IsPan)
        {
            Platform.Log.Warning("SoundMgr:Archetype requested 3D and Pan controls, disabling pan.");
        }
        bool is3D = options.Is3D || (threeDByDefault && !options.IsPan);

        byte[] pinned = GC.AllocateUninitializedArray<byte>(sampleCount * frameBytes, pinned: true);
        pcm[..pinned.Length].CopyTo(pinned);
        return new SoundArchetype(channels, bits, rate, pinned, sampleCount, options)
        {
            Name = name,
            Is3D = is3D,
            IsPan = !is3D,
            MutesAtMaxDistance = options.MutesAtMaxDistance && is3D,
        };
    }

    private static ReadOnlySpan<short> Trim(ReadOnlySpan<short> pcm, int channels, WaveFile wave)
    {
        int frames = pcm.Length / channels;
        int trim = wave.TrimSamples ?? -1;
        if (trim > 0 && trim < frames)
        {
            pcm = pcm[(trim * channels)..];
            frames -= trim;
        }
        int length = wave.FactSamples ?? -1;
        return length > 0 && frames > length ? pcm[..(length * channels)] : pcm;
    }
}
