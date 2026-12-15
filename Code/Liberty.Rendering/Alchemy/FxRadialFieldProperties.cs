namespace Liberty.Rendering.Alchemy;

internal sealed class FxRadialFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Magnitude = FxAnimatedSingleRamp.Constant(10.0f);

    public readonly FxAnimatedSingleRamp Approach = FxAnimatedSingleRamp.Constant(0.3f);

    public readonly FxAnimatedSingleRamp Radius = FxAnimatedSingleRamp.Constant(50.0f);

    public readonly FxRampSingleRamp Attenuation = FxRampSingleRamp.Constant(1.0f);

    public FxRadialFieldProperties()
    {
        FxRampSingle curve = Attenuation.GetKeyCurve(0);
        curve.AddKey(1.0f, 0.001f);
        curve.Easing = FxEasing.EaseOut;
    }

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key == FxPropertyKey.RadialFieldAttenuation ? Attenuation : null;

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.RadialFieldRadius => Radius,
        FxPropertyKey.RadialFieldMagnitude => Magnitude,
        FxPropertyKey.RadialFieldApproach => Approach,
        _ => null,
    };
}
