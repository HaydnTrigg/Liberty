namespace Liberty.Rendering.Alchemy;

internal sealed class FxCubeEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp Width = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp Height = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp Depth = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp MinSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxSpread = FxAnimatedSingleRamp.Constant(15.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.CubeEmitterWidth => Width,
        FxPropertyKeys.CubeEmitterHeight => Height,
        FxPropertyKeys.CubeEmitterDepth => Depth,
        FxPropertyKeys.CubeEmitterMinSpread => MinSpread,
        FxPropertyKeys.CubeEmitterMaxSpread => MaxSpread,
        _ => base.GetAnimatedSingleRamp(key),
    };
}
