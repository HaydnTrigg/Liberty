namespace Liberty.Rendering.Alchemy;

internal sealed class FxCollideFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Reflectivity = FxAnimatedSingleRamp.Constant(0.7f);

    public readonly FxAnimatedSingleRamp Width = FxAnimatedSingleRamp.Constant(10.0f);

    public readonly FxAnimatedSingleRamp Height = FxAnimatedSingleRamp.Constant(10.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.CollideFieldReflectivity or FxPropertyKey.CollideFieldReflectivityAlias => Reflectivity,
        FxPropertyKey.CollideFieldWidth or FxPropertyKey.CollideFieldWidthAlias => Width,
        FxPropertyKey.CollideFieldHeight or FxPropertyKey.CollideFieldHeightAlias => Height,
        _ => null,
    };
}
