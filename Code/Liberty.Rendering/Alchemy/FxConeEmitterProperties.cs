namespace Liberty.Rendering.Alchemy;

internal sealed class FxConeEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp MinRadius = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxRadius = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp MinSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.ConeEmitterMinRadius => MinRadius,
        FxPropertyKeys.ConeEmitterMaxRadius => MaxRadius,
        FxPropertyKeys.ConeEmitterMinSpread => MinSpread,
        FxPropertyKeys.ConeEmitterMaxSpread => MaxSpread,
        _ => base.GetAnimatedSingleRamp(key),
    };
}
