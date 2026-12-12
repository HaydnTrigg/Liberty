namespace Liberty.Rendering.Alchemy;

internal sealed class FLDustFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Radius = FxAnimatedSingleRamp.Constant(60.1f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key == FxPropertyKeys.SphereEmitterMaxRadius ? Radius : null;
}
