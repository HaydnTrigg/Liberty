namespace Liberty.Rendering.Alchemy;

internal sealed class FxAnimatedSingleRamp : FxScalarCurveRamp<FxAnimatedSingle>
{
    public static FxAnimatedSingleRamp Constant(float value)
    {
        FxAnimatedSingleRamp ramp = new();
        ramp.AddKey(0.0f, new FxAnimatedSingle { DefaultValue = value });
        return ramp;
    }
}
