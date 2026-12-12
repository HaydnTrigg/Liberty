using Liberty.Engine.Components;
using Liberty.Graphics;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxTexturedProperties(FxRampColorRamp color, FxBlendPair blend, FxAppearanceFlags flags) : FxAppearanceProperties
{
    public FxAppearanceFlags Flags = flags;

    public uint TextureCrc;

    public FxBlendPair Blend = blend;

    public readonly FxRampColorRamp Color = color;

    public readonly FxRampSingleRamp Alpha = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp ParticleTextureFrame = FxRampSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp CommonTextureFrame = FxAnimatedSingleRamp.Constant(0.0f);

    public static FxBlendPair AlphaBlend => new(D3D8Values.BlendSourceAlpha, D3D8Values.BlendInverseSourceAlpha);

    protected abstract FxAppearanceFlags FlagOf(uint key);

    public override void SetBool(uint key, bool value)
    {
        FxAppearanceFlags bit = FlagOf(key);
        if (bit == 0)
        {
            return;
        }
        Flags = value ? Flags | bit : Flags & ~bit;
    }

    public override void SetBlend(uint key, FxBlendPair value)
    {
        if (key != FxPropertyKeys.BasicAppearanceBlendInfo)
        {
            return;
        }
        Blend = value;
    }

    public override bool SetString(uint key, string? value)
    {
        if (key != FxPropertyKeys.BasicAppearanceTextureName)
        {
            return base.SetString(key, value);
        }
        TextureCrc = DacomCrc.Compute(value ?? "");
        return true;
    }

    public override FxRampColorRamp? GetRampColorRamp(uint key) => key == FxPropertyKeys.BasicAppearanceColor ? Color : null;

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.BasicAppearanceAlpha => Alpha,
        FxPropertyKeys.BasicAppearanceTextureFrame => ParticleTextureFrame,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key == FxPropertyKeys.BasicAppearanceCommonTextureFrame ? CommonTextureFrame : null;
}
