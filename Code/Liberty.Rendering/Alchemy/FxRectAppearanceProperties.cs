namespace Liberty.Rendering.Alchemy;

internal sealed class FxRectAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(DefaultColor), AlphaBlend)
{
    public bool CenterOnPosition;

    public bool MotionBlur;

    public bool ViewingAngleFade;

    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Length = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    public override void SetBool(FxPropertyKey key, bool value)
    {
        switch (key)
        {
            case FxPropertyKey.RectAppearanceCenterOnPosition:
                CenterOnPosition = value;
                break;
            case FxPropertyKey.BasicAppearanceMotionBlur:
                MotionBlur = value;
                break;
            case FxPropertyKey.RectAppearanceViewingAngleFade:
                ViewingAngleFade = value;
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
}
