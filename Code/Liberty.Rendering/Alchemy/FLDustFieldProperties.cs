namespace Liberty.Rendering.Alchemy;

internal sealed class FLDustFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Radius = FxAnimatedSingleRamp.Constant(60.1f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key == FxPropertyKey.SphereEmitterMaxRadius ? Radius : null;
}
