namespace Liberty.Rendering.Alchemy;

internal sealed class FxRampSingleRamp : FxScalarCurveRamp<FxRampSingle>
{
    public static FxRampSingleRamp Constant(float value)
    {
        FxRampSingle curve = new() { Easing = FxEasing.Smooth };
        curve.AddKey(0.0f, value);
        FxRampSingleRamp ramp = new();
        ramp.AddKey(0.0f, curve);
        return ramp;
    }
}
