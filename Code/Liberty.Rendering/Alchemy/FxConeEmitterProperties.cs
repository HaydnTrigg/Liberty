namespace Liberty.Rendering.Alchemy;

internal sealed class FxConeEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp MinRadius = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxRadius = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp MinSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.ConeEmitterMinRadius => MinRadius,
        FxPropertyKey.ConeEmitterMaxRadius => MaxRadius,
        FxPropertyKey.ConeEmitterMinSpread => MinSpread,
        FxPropertyKey.ConeEmitterMaxSpread => MaxSpread,
        _ => base.GetAnimatedSingleRamp(key),
    };
}
