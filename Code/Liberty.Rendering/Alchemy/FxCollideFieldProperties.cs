namespace Liberty.Rendering.Alchemy;

internal sealed class FxCollideFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Reflectivity = FxAnimatedSingleRamp.Constant(0.7f);

    public readonly FxAnimatedSingleRamp Width = FxAnimatedSingleRamp.Constant(10.0f);

    public readonly FxAnimatedSingleRamp Height = FxAnimatedSingleRamp.Constant(10.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.CollideFieldReflectivity or FxPropertyKeys.CollideFieldReflectivityAlias => Reflectivity,
        FxPropertyKeys.CollideFieldWidth or FxPropertyKeys.CollideFieldWidthAlias => Width,
        FxPropertyKeys.CollideFieldHeight or FxPropertyKeys.CollideFieldHeightAlias => Height,
        _ => null,
    };
}
