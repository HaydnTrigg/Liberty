namespace Liberty.Audio;

public sealed record SoundManagerOptions
{
    public DeviceOptions RequestedOptions { get; init; }

    public SoftwareAlgorithm Algorithm { get; init; }

    public uint MaxChannels { get; init; }

    public bool NeverSetStartPosition { get; init; }

    public bool ExtraDebugInfo { get; init; }

    public float MaxPan { get; init; } = 10000;

    public uint ReverbEnvironment { get; init; }

    public float ReverbVolume { get; init; }

    public float ReverbDecay { get; init; } = 0.1f;

    public float ReverbDamping { get; init; } = 1.0f;
}
