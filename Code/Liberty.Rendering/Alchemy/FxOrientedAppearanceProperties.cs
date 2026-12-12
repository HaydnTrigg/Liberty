namespace Liberty.Rendering.Alchemy;

internal sealed class FxOrientedAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0xCCCCCC), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Height = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    public readonly FxAnimatedTransform ParticleTransform = new();

    protected override FxAppearanceFlags FlagOf(uint key) => key switch
    {
        FxPropertyKeys.RectAppearanceViewingAngleFade => FxAppearanceFlags.ViewingAngleFade,
        FxPropertyKeys.BasicAppearanceUseCommonTextureFrame => FxAppearanceFlags.UseCommonTextureFrame,
        FxPropertyKeys.BasicAppearanceFlipTextureU => FxAppearanceFlags.FlipTextureU,
        FxPropertyKeys.BasicAppearanceFlipTextureV => FxAppearanceFlags.FlipTextureV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.RectAppearanceScale => Scale,
        FxPropertyKeys.OrientedAppearanceHeight => Height,
        FxPropertyKeys.OrientedAppearanceWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.MeshAppearanceParticleTransform ? ParticleTransform : base.GetTransform(key);
}
