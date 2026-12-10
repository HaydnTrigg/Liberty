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
        DurationMs = (uint)(1000ul * (uint)sampleCount / (uint)samplesPerSecond);
    }

    public int Channels { get; }
    public int BitsPerSample { get; }
    public int SamplesPerSecond { get; }

    public int FrameBytes => Channels * BitsPerSample / 8;

    internal byte[] Samples { get; }

    public int SampleCount { get; }
    public uint DurationMs { get; }

    public ArchetypeOptions Options { get; }

    public bool Is3D { get; private init; }

    public bool IsPan { get; private init; }

    public bool HasFrequencyControl => (Options & ArchetypeOptions.FrequencyControl) != 0;

    public bool MutesAtMaxDistance { get; private init; }

    public bool HasLoopRegion { get; private init; }

    public bool IsSoftware { get; private init; }

    public uint LoopStart { get; private init; }
    public uint LoopEnd { get; private init; }

    public float BaseAttenuation { get; set => field = Math.Clamp(value, -100.0f, 0.0f); }

    internal static SoundArchetype? Create(Decoding.DecodedSound sound, uint loopStart, uint loopEnd, ArchetypeOptions options,
        bool threeDByDefault, bool forceFrequencyControlToSoftware)
    {
        int channels = sound.Channels;
        int bits = sound.BitsPerSample;
        int length = sound.Samples.Length;
        if (channels is not (1 or 2) || bits is not (8 or 16) || sound.SamplesPerSecond < MinFrequency || length < MinBytes || length > MaxBytes)
        {
            return null;
        }
        int frameBytes = channels * bits / 8;
        int sampleCount = length / frameBytes;

        if ((options & ArchetypeOptions.ThreeD) != 0 && (options & ArchetypeOptions.Pan) != 0)
        {
            Platform.Log.Warning("SoundMgr:Archetype requested 3D and Pan controls, disabling pan.");
            options &= ~ArchetypeOptions.Pan;
        }
        bool is3D = threeDByDefault;
        if ((options & ArchetypeOptions.ThreeD) != 0)
        {
            is3D = true;
        }
        else if ((options & ArchetypeOptions.Pan) != 0)
        {
            is3D = false;
        }
        if ((options & ArchetypeOptions.FrequencyControl) != 0 && forceFrequencyControlToSoftware)
        {
            options |= ArchetypeOptions.Software;
        }

        byte[] samples = GC.AllocateUninitializedArray<byte>(sampleCount * frameBytes, pinned: true);
        sound.Samples.AsSpan(0, samples.Length).CopyTo(samples);
        return new SoundArchetype(channels, bits, sound.SamplesPerSecond, samples, sampleCount, options)
        {
            Is3D = is3D,
            IsPan = !is3D,
            MutesAtMaxDistance = (options & ArchetypeOptions.MuteAtMaxDistance) != 0 && is3D,
            HasLoopRegion = (options & ArchetypeOptions.LoopRegion) != 0 && (loopStart != 0 || loopEnd < sampleCount),
            IsSoftware = (options & ArchetypeOptions.Software) != 0,
            LoopStart = loopStart,
            LoopEnd = loopEnd,
        };
    }

    public (uint Start, uint End) LoopRegion
    {
        get
        {
            if (HasLoopRegion)
            {
                uint end = Math.Min(LoopEnd, (uint)SampleCount);
                if (LoopStart < end)
                {
                    return (LoopStart, end);
                }
            }
            return (0, (uint)SampleCount);
        }
    }
}
