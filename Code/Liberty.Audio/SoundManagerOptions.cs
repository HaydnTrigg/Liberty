using Liberty.Platform;

namespace Liberty.Audio;

public sealed record SoundManagerOptions
{
    public bool UseEax { get; init; }

    public bool RightHanded { get; init; }

    public bool ThreeDByDefault { get; init; } = true;

    public uint MaxChannels { get; init; }

    public bool NeverSetStartPosition { get; init; }

    public bool ExtraDebugInfo { get; init; }

    public float MaxPan { get; init; } = Positional.MaxPanDecibels;

    public ReverbSettings Reverb { get; init; } = new(EaxEnvironment.Generic, 0.0f, Audio.Reverb.MinDecayTime, 1.0f);
}
