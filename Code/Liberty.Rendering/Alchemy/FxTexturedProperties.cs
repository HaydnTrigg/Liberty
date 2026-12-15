using Liberty.Engine.Components;
using Liberty.Graphics;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxTexturedProperties(FxRampColorRamp color, FxBlendPair blend) : FxAppearanceProperties
{
    protected const uint DefaultColor = 0xCCCCCC;

    public bool UseCommonTextureFrame;

    public bool FlipTextureU;

    public bool FlipTextureV;

    public uint TextureCrc;

    public FxBlendPair Blend = blend;

    public readonly FxRampColorRamp Color = color;

    public readonly FxRampSingleRamp Alpha = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp ParticleTextureFrame = FxRampSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp CommonTextureFrame = FxAnimatedSingleRamp.Constant(0.0f);

    public static FxBlendPair AlphaBlend => new(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);

    public override void SetBool(FxPropertyKey key, bool value)
    {
        switch (key)
        {
            case FxPropertyKey.BasicAppearanceUseCommonTextureFrame:
                UseCommonTextureFrame = value;
                break;
            case FxPropertyKey.BasicAppearanceFlipTextureU:
                FlipTextureU = value;
                break;
            case FxPropertyKey.BasicAppearanceFlipTextureV:
                FlipTextureV = value;
                break;
        }
    }

    public override void SetBlend(FxPropertyKey key, FxBlendPair value)
    {
        if (key != FxPropertyKey.BasicAppearanceBlendInfo)
        {
            return;
        }
        Blend = value;
    }

    public override bool SetString(FxPropertyKey key, string? value)
    {
        if (key != FxPropertyKey.BasicAppearanceTextureName)
        {
            return base.SetString(key, value);
        }
        TextureCrc = DacomCrc.Compute(value ?? "");
        return true;
    }

    public override FxRampColorRamp? GetRampColorRamp(FxPropertyKey key) => key == FxPropertyKey.BasicAppearanceColor ? Color : null;

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.BasicAppearanceAlpha => Alpha,
        FxPropertyKey.BasicAppearanceTextureFrame => ParticleTextureFrame,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key == FxPropertyKey.BasicAppearanceCommonTextureFrame ? CommonTextureFrame : null;
}
