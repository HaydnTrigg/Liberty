using Liberty.Graphics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FLBeamAppearanceProperties() : FxTexturedProperties(
    FxRampColorRamp.Constant(0.8f, 0.8f, 0.8f), new FxBlendPair(BlendFactor.SourceAlpha, BlendFactor.One))
{
    public bool DisablePlaceHolder;

    public bool DuplicateFirstParticle;

    public bool LineAppearance;

    public bool QuadTexture = true;

    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Length = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    public readonly FxAnimatedTransform UnnamedTransform = new();

    public override void SetBool(FxPropertyKey key, bool value)
    {
        switch (key)
        {
            case FxPropertyKey.BeamAppearanceDisablePlaceHolder:
                DisablePlaceHolder = value;
                break;
            case FxPropertyKey.BeamAppearanceDuplicateFirstParticle:
                DuplicateFirstParticle = value;
                break;
            case FxPropertyKey.BeamAppearanceLineAppearance:
                LineAppearance = value;
                break;
            case FxPropertyKey.BasicAppearanceQuadTexture:
                QuadTexture = value;
                break;
            default:
                base.SetBool(key, value);
                break;
        }
    }

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.RectAppearanceScale => Scale,
        FxPropertyKey.RectAppearanceLength => Length,
        FxPropertyKey.RectAppearanceWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedTransform? GetTransform(FxPropertyKey key) => key == FxPropertyKey.BeamAppearanceUnnamedTransform ? UnnamedTransform : base.GetTransform(key);
}
