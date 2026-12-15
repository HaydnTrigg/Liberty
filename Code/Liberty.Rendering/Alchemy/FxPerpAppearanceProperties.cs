namespace Liberty.Rendering.Alchemy;

internal sealed class FxPerpAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(DefaultColor), AlphaBlend)
{
    public bool ViewingAngleFade;

    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    public override void SetBool(FxPropertyKey key, bool value)
    {
        switch (key)
        {
            case FxPropertyKey.RectAppearanceViewingAngleFade:
                ViewingAngleFade = value;
                break;
            default:
                base.SetBool(key, value);
                break;
        }
    }

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key == FxPropertyKey.BasicAppearanceSize ? Size : base.GetRampSingleRamp(key);
}
