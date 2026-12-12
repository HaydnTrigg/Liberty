namespace Liberty.Rendering.Alchemy;

internal sealed class FxPerpAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0xCCCCCC), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    protected override FxAppearanceFlags FlagOf(uint key) => key switch
    {
        FxPropertyKeys.RectAppearanceViewingAngleFade => FxAppearanceFlags.ViewingAngleFade,
        FxPropertyKeys.BasicAppearanceUseCommonTextureFrame => FxAppearanceFlags.UseCommonTextureFrame,
        FxPropertyKeys.BasicAppearanceFlipTextureU => FxAppearanceFlags.FlipTextureU,
        FxPropertyKeys.BasicAppearanceFlipTextureV => FxAppearanceFlags.FlipTextureV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key == FxPropertyKeys.BasicAppearanceSize ? Size : base.GetRampSingleRamp(key);
}
