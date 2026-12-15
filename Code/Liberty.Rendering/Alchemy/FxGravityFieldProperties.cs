namespace Liberty.Rendering.Alchemy;

internal sealed class FxGravityFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Gravity = FxAnimatedSingleRamp.Constant(9.8f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key == FxPropertyKey.GravityFieldGravity ? Gravity : null;
}
