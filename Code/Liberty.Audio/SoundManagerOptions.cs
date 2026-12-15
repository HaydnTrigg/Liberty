using Liberty.Platform;

namespace Liberty.Audio;

public sealed record SoundManagerOptions
{
    public bool Use2DHardware { get; init; }

    public bool Use3DHardware { get; init; }

    public bool UseEax { get; init; }

    public bool RightHanded { get; init; }

    public bool CreateAll2DInSoftware { get; init; }

    public SoftwareAlgorithm? Algorithm { get; init; }

    public uint MaxChannels { get; init; }

    public bool NeverSetStartPosition { get; init; }

    public bool ExtraDebugInfo { get; init; }

    public float MaxPan { get; init; } = Positional.MaxPanCentibels;

    public EaxEnvironment ReverbEnvironment { get; init; }

    public float ReverbVolume { get; init; }

    public float ReverbDecay { get; init; } = Reverb.MinDecayTime;

    public float ReverbDamping { get; init; } = 1.0f;
}
