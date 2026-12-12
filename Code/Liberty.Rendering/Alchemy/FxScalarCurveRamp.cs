namespace Liberty.Rendering.Alchemy;

internal class FxScalarCurveRamp<TCurve> : FxCurveRamp<TCurve> where TCurve : class, IFxScalarCurve
{
    public float Sample(float parameter, float time)
    {
        if (Keys.Count == 0)
        {
            return 0.0f;
        }
        if (!Find(parameter, out int lower))
        {
            return Keys[lower].Curve.Sample(time);
        }
        float upperSample = Keys[lower + 1].Curve.Sample(time);
        float lowerSample = Keys[lower].Curve.Sample(time);
        float weight = Weight(lower, parameter, lowerSample, upperSample);
        return upperSample * weight + lowerSample * (1.0f - weight);
    }
}
