namespace Liberty.Rendering.Alchemy;

internal sealed class FxAirFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Approach = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp Magnitude = FxAnimatedSingleRamp.Constant(1.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.AirFieldApproach => Approach,
        FxPropertyKey.AirFieldMagnitude => Magnitude,
        _ => null,
    };
}
