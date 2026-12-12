namespace Liberty.Rendering.Alchemy;

internal sealed class FxAirFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Approach = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp Magnitude = FxAnimatedSingleRamp.Constant(1.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.AirFieldApproach => Approach,
        FxPropertyKeys.AirFieldMagnitude => Magnitude,
        _ => null,
    };
}
