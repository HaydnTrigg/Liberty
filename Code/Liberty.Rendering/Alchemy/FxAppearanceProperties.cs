namespace Liberty.Rendering.Alchemy;

internal class FxAppearanceProperties : FxNodeProperties
{
    public readonly FxRampSingleRamp LodCurve = FxRampSingleRamp.Constant(1.0f);

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key == FxPropertyKey.BasicAppearanceLodCurve ? LodCurve : null;
}
