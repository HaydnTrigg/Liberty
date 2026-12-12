namespace Liberty.Rendering.Alchemy;

internal sealed class FxBasicAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0.8f, 0.8f, 0.8f), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Rotate = FxRampSingleRamp.Constant(0.0f);

    public readonly FxRampSingleRamp Aspect = FxRampSingleRamp.Constant(1.0f);

    protected override FxAppearanceFlags FlagOf(uint key) => key switch
    {
        FxPropertyKeys.BasicAppearanceTriangleTexture => FxAppearanceFlags.TriangleTexture,
        FxPropertyKeys.BasicAppearanceQuadTexture => FxAppearanceFlags.QuadTexture,
        FxPropertyKeys.BasicAppearanceMotionBlur => FxAppearanceFlags.MotionBlur,
        FxPropertyKeys.BasicAppearanceUseCommonTextureFrame => FxAppearanceFlags.UseCommonTextureFrame,
        FxPropertyKeys.BasicAppearanceFlipTextureU => FxAppearanceFlags.FlipTextureU,
        FxPropertyKeys.BasicAppearanceFlipTextureV => FxAppearanceFlags.FlipTextureV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.BasicAppearanceSize => Size,
        FxPropertyKeys.BasicAppearanceRotate => Rotate,
        FxPropertyKeys.BasicAppearanceHToVAspect => Aspect,
        _ => base.GetRampSingleRamp(key),
    };
}
