namespace Liberty.Rendering.Alchemy;

internal sealed class FxGravityFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Gravity = FxAnimatedSingleRamp.Constant(9.8f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key == FxPropertyKeys.GravityFieldGravity ? Gravity : null;
}
