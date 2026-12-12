namespace Liberty.Rendering.Alchemy;

internal sealed class FxTurbulenceFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Approach = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp Magnitude = FxAnimatedSingleRamp.Constant(10.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.TurbulenceFieldApproach => Approach,
        FxPropertyKeys.TurbulenceFieldMagnitude => Magnitude,
        _ => null,
    };
}
