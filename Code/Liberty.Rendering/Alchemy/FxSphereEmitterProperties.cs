namespace Liberty.Rendering.Alchemy;

internal sealed class FxSphereEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp MinRadius = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxRadius = FxAnimatedSingleRamp.Constant(1.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.SphereEmitterMinRadius => MinRadius,
        FxPropertyKey.SphereEmitterMaxRadius => MaxRadius,
        _ => base.GetAnimatedSingleRamp(key),
    };
}
