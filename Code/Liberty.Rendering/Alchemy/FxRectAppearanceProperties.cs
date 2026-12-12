namespace Liberty.Rendering.Alchemy;

internal sealed class FxRectAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0xCCCCCC), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Length = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    protected override FxAppearanceFlags FlagOf(uint key) => key switch
    {
        FxPropertyKeys.RectAppearanceCenterOnPosition => FxAppearanceFlags.CenterOnPosition,
        FxPropertyKeys.BasicAppearanceMotionBlur => FxAppearanceFlags.MotionBlur,
        FxPropertyKeys.RectAppearanceViewingAngleFade => FxAppearanceFlags.ViewingAngleFade,
        FxPropertyKeys.BasicAppearanceUseCommonTextureFrame => FxAppearanceFlags.UseCommonTextureFrame,
        FxPropertyKeys.BasicAppearanceFlipTextureU => FxAppearanceFlags.FlipTextureU,
        FxPropertyKeys.BasicAppearanceFlipTextureV => FxAppearanceFlags.FlipTextureV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.RectAppearanceScale => Scale,
        FxPropertyKeys.RectAppearanceLength => Length,
        FxPropertyKeys.RectAppearanceWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };
}
