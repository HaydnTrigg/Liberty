using Liberty.Graphics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FLBeamAppearanceProperties() : FxTexturedProperties(
    FxRampColorRamp.Constant(0.8f, 0.8f, 0.8f), new FxBlendPair(D3D8Values.BlendSourceAlpha, D3D8Values.BlendOne), FxAppearanceFlags.QuadTexture)
{
    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Length = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    public readonly FxAnimatedTransform UnnamedTransform = new();

    protected override FxAppearanceFlags FlagOf(uint key) => key switch
    {
        FxPropertyKeys.BeamAppearanceDisablePlaceHolder => FxAppearanceFlags.DisablePlaceHolder,
        FxPropertyKeys.BeamAppearanceDuplicateFirstParticle => FxAppearanceFlags.DuplicateFirstParticle,
        FxPropertyKeys.BeamAppearanceLineAppearance => FxAppearanceFlags.LineAppearance,
        FxPropertyKeys.BasicAppearanceQuadTexture => FxAppearanceFlags.QuadTexture,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.RectAppearanceScale => Scale,
        FxPropertyKeys.RectAppearanceLength => Length,
        FxPropertyKeys.RectAppearanceWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.BeamAppearanceUnnamedTransform ? UnnamedTransform : base.GetTransform(key);
}
