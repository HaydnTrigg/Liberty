namespace Liberty.Rendering.Alchemy;

internal sealed class FxRampColorRamp : FxCurveRamp<FxRampColor>
{
    public static FxRampColorRamp Constant(float red, float green, float blue)
    {
        FxRampColor curve = new() { Easing = FxEasing.Smooth };
        curve.AddKey(0.0f, red, green, blue);
        FxRampColorRamp ramp = new();
        ramp.AddKey(0.0f, curve);
        return ramp;
    }

    public static FxRampColorRamp Constant(uint color) =>
        Constant(((color >> 16) & 0xFF) / 255.0f, ((color >> 8) & 0xFF) / 255.0f, (color & 0xFF) / 255.0f);

    public (float Red, float Green, float Blue) Sample(float parameter, float time)
    {
        if (Keys.Count == 0)
        {
            return (0.0f, 0.0f, 0.0f);
        }
        if (!Find(parameter, out int lower))
        {
            return Keys[lower].Curve.Sample(time);
        }
        (float upperRed, float upperGreen, float upperBlue) = Keys[lower + 1].Curve.Sample(time);
        (float lowerRed, float lowerGreen, float lowerBlue) = Keys[lower].Curve.Sample(time);
        float weight = Weight(lower, parameter, lowerBlue + lowerGreen + lowerRed, upperBlue + upperGreen + upperRed);
        float inverse = 1.0f - weight;
        return (upperRed * weight + lowerRed * inverse, upperGreen * weight + lowerGreen * inverse, upperBlue * weight + lowerBlue * inverse);
    }

    public uint SamplePacked(float parameter, float time)
    {
        if (Keys.Count == 0)
        {
            return 0;
        }
        if (!Find(parameter, out int lower))
        {
            return Keys[lower].Curve.SamplePacked(time);
        }
        uint upperColor = Keys[lower + 1].Curve.SamplePacked(time);
        uint lowerColor = Keys[lower].Curve.SamplePacked(time);
        float weight = Weight(lower, parameter, Sum(lowerColor), Sum(upperColor));
        return FxColors.Mix(lowerColor, upperColor, weight);
    }

    private static float Sum(uint color) => ((color >> 16) & 0xFF) + ((color >> 8) & 0xFF) + (color & 0xFF);
}
