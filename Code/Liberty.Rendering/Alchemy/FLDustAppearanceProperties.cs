namespace Liberty.Rendering.Alchemy;

internal sealed class FLDustAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(DefaultColor), AlphaBlend)
{
    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key == FxPropertyKey.BasicAppearanceSize ? Size : base.GetRampSingleRamp(key);
}
