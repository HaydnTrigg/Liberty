namespace Liberty.Rendering.Alchemy;

internal sealed class FxBasicAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0.8f, 0.8f, 0.8f), AlphaBlend)
{
    public bool TriangleTexture;

    public bool QuadTexture;

    public bool MotionBlur;

    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Rotate = FxRampSingleRamp.Constant(0.0f);

    public readonly FxRampSingleRamp Aspect = FxRampSingleRamp.Constant(1.0f);

    public override void SetBool(FxPropertyKey key, bool value)
    {
        switch (key)
        {
            case FxPropertyKey.BasicAppearanceTriangleTexture:
                TriangleTexture = value;
                break;
            case FxPropertyKey.BasicAppearanceQuadTexture:
                QuadTexture = value;
                break;
            case FxPropertyKey.BasicAppearanceMotionBlur:
                MotionBlur = value;
                break;
            default:
                base.SetBool(key, value);
                break;
        }
    }

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.BasicAppearanceSize => Size,
        FxPropertyKey.BasicAppearanceRotate => Rotate,
        FxPropertyKey.BasicAppearanceHToVAspect => Aspect,
        _ => base.GetRampSingleRamp(key),
    };
}
