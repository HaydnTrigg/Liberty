namespace Liberty.Engine.Scene.Animation;

public readonly record struct AnimationOptions
{
    public bool Backwards { get; init; }

    public bool Loop { get; init; }

    public bool Oscillate { get; init; }

    public bool TranslationBlendX { get; init; }

    public bool TranslationBlendY { get; init; }

    public bool TranslationBlendZ { get; init; }

    public bool NoTranslationOffset { get; init; }

    public bool Overlay { get; init; }

    public static AnimationOptions FromEventFlags(uint flags) => new()
    {
        Backwards = (flags & 0x01) != 0,
        Loop = (flags & 0x02) != 0,
        Oscillate = (flags & 0x04) != 0,
        TranslationBlendX = (flags & 0x08) != 0,
        TranslationBlendY = (flags & 0x10) != 0,
        TranslationBlendZ = (flags & 0x20) != 0,
        NoTranslationOffset = (flags & 0x40) != 0,
        Overlay = (flags & 0x80) != 0,
    };
}
