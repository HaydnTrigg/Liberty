namespace Liberty.Rendering.Alchemy;

internal sealed class FxRampSingle : FxLeafRamp<float>, IFxScalarCurve
{
    public void AddKey(float time, float value) => AddValue(time, value);

    public float Sample(float time)
    {
        if (Keys.Count == 0)
        {
            return 0.0f;
        }
        if (!Find(time, out int lower, out float fraction, out float value))
        {
            return value;
        }
        return Ease(Keys[lower].Value, Keys[lower + 1].Value, fraction);
    }

    private float Ease(float start, float end, float fraction)
    {
        float eased;
        switch (Easing)
        {
            case FxEasing.Step:
                return start;
            case FxEasing.EaseIn:
                return (end - start) * (fraction * fraction) + start;
            case FxEasing.EaseOut:
                return (1.0f - (1.0f - fraction) * (1.0f - fraction)) * (end - start) + start;
            case FxEasing.Smooth:
                return (end - start) * ((fraction * -2.0f + 3.0f) * fraction * fraction) + start;
            case FxEasing.InRising:
                eased = start < end ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction);
                return eased * (end - start) + start;
            case FxEasing.InFalling:
                eased = end < start ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction);
                return eased * (end - start) + start;
        }
        return (end - start) * fraction + start;
    }
}
