using System;

namespace Liberty.Audio;

public sealed class SoundArchetype
{
    private const int MinFrequency = 100;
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

    public uint DurationMilliseconds { get; }

    public ArchetypeOptions Options { get; }

    public bool Is3D { get; private init; }

    public bool IsPan { get; private init; }

    public bool HasFrequencyControl => Options.HasFrequencyControl;

    public bool MutesAtMaxDistance { get; private init; }

    public float BaseAttenuation { get; set => field = Math.Clamp(value, -100.0f, 0.0f); }

    internal static SoundArchetype? Create(Decoding.DecodedSound sound, ArchetypeOptions options, bool threeDByDefault)
    {
        int channels = sound.Channels;
        int bits = sound.BitsPerSample;
        int length = sound.Samples.Length;
        if (channels is not (1 or SourcePcm.MaxChannels) || bits is not (8 or SourcePcm.SampleBits) || sound.SamplesPerSecond < MinFrequency || length < MinBytes || length > MaxBytes)
        {
            return null;
        }
        int frameBytes = channels * bits / 8;
        int sampleCount = length / frameBytes;

        if (options.Is3D && options.IsPan)
        {
            Platform.Log.Warning("SoundMgr:Archetype requested 3D and Pan controls, disabling pan.");
        }
        bool is3D = options.Is3D || (threeDByDefault && !options.IsPan);

        byte[] samples = GC.AllocateUninitializedArray<byte>(sampleCount * frameBytes, pinned: true);
        sound.Samples.AsSpan(0, samples.Length).CopyTo(samples);
        return new SoundArchetype(channels, bits, sound.SamplesPerSecond, samples, sampleCount, options)
        {
            Is3D = is3D,
            IsPan = !is3D,
            MutesAtMaxDistance = options.MutesAtMaxDistance && is3D,
        };
    }
}
