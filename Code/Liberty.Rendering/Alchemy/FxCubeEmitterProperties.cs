namespace Liberty.Rendering.Alchemy;

internal sealed class FxCubeEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp Width = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp Height = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp Depth = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp MinSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxSpread = FxAnimatedSingleRamp.Constant(15.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.CubeEmitterWidth => Width,
        FxPropertyKey.CubeEmitterHeight => Height,
        FxPropertyKey.CubeEmitterDepth => Depth,
        FxPropertyKey.CubeEmitterMinSpread => MinSpread,
        FxPropertyKey.CubeEmitterMaxSpread => MaxSpread,
        _ => base.GetAnimatedSingleRamp(key),
    };
}
