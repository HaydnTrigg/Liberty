using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

internal interface IFxScalarCurve
{
    float Sample(float time);
}

internal abstract class FxCurveRamp<TCurve> where TCurve : class
{
    protected readonly record struct Key(float Time, TCurve Curve) : IFxTimedKey;

    protected readonly List<Key> keys = [];

    public uint Easing { get; set; } = FxEasing.Smooth;

    public int KeyCount => keys.Count;

    public void Clear() => keys.Clear();

    public void AddKey(float parameter, TCurve curve) => FxKeys.Insert(keys, new Key(parameter, curve));

    public TCurve GetKeyCurve(int index) => keys[index].Curve;

    protected bool Find(float parameter, out int lower)
    {
        int last = keys.Count - 1;
        if (parameter <= keys[0].Time || last == 0)
        {
            lower = 0;
            return false;
        }
        if (parameter >= keys[last].Time)
        {
            lower = last;
            return false;
        }
        int index = 0;
        for (; index < last; index++)
        {
            if (parameter < keys[index + 1].Time)
            {
                break;
            }
        }
        lower = index;
        return Easing != FxEasing.Step;
    }

    protected float Ease(float fraction, float lowerSample, float upperSample)
    {
        switch (Easing)
        {
            case FxEasing.In:
                return fraction * fraction;
            case FxEasing.Out:
                return 1.0f - (1.0f - fraction) * (1.0f - fraction);
            case FxEasing.Smooth:
                return fraction * ((3.0f - (fraction + fraction)) * fraction);
            case FxEasing.InRising:
                return upperSample < lowerSample ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction);
            case FxEasing.InFalling:
                return lowerSample < upperSample ? fraction * fraction : 1.0f - (1.0f - fraction) * (1.0f - fraction);
        }
        return fraction;
    }

    protected float Weight(int lower, float parameter, float lowerSample, float upperSample) =>
        Ease((parameter - keys[lower].Time) / (keys[lower + 1].Time - keys[lower].Time), lowerSample, upperSample);
}

internal class FxScalarCurveRamp<TCurve> : FxCurveRamp<TCurve> where TCurve : class, IFxScalarCurve
{
    public float Sample(float parameter, float time)
    {
        if (keys.Count == 0)
        {
            return 0.0f;
        }
        if (!Find(parameter, out int lower))
        {
            return keys[lower].Curve.Sample(time);
        }
        float upperSample = keys[lower + 1].Curve.Sample(time);
        float lowerSample = keys[lower].Curve.Sample(time);
        float weight = Weight(lower, parameter, lowerSample, upperSample);
        return upperSample * weight + lowerSample * (1.0f - weight);
    }
}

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

internal sealed class FxAnimatedSingleRamp : FxScalarCurveRamp<FxAnimatedSingle>
{
    public static FxAnimatedSingleRamp Constant(float value)
    {
        FxAnimatedSingleRamp ramp = new();
        ramp.AddKey(0.0f, new FxAnimatedSingle { DefaultValue = value });
        return ramp;
    }
}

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
        if (keys.Count == 0)
        {
            return (0.0f, 0.0f, 0.0f);
        }
        if (!Find(parameter, out int lower))
        {
            return keys[lower].Curve.Sample(time);
        }
        (float upperRed, float upperGreen, float upperBlue) = keys[lower + 1].Curve.Sample(time);
        (float lowerRed, float lowerGreen, float lowerBlue) = keys[lower].Curve.Sample(time);
        float weight = Weight(lower, parameter, lowerBlue + lowerGreen + lowerRed, upperBlue + upperGreen + upperRed);
        float inverse = 1.0f - weight;
        return (upperRed * weight + lowerRed * inverse, upperGreen * weight + lowerGreen * inverse, upperBlue * weight + lowerBlue * inverse);
    }

    public uint SamplePacked(float parameter, float time)
    {
        if (keys.Count == 0)
        {
            return 0;
        }
        if (!Find(parameter, out int lower))
        {
            return keys[lower].Curve.SamplePacked(time);
        }
        uint upperColor = keys[lower + 1].Curve.SamplePacked(time);
        uint lowerColor = keys[lower].Curve.SamplePacked(time);
        float weight = Weight(lower, parameter, Sum(lowerColor), Sum(upperColor));
        return FxColors.Mix(lowerColor, upperColor, weight);
    }

    private static float Sum(uint color) => ((color >> 16) & 0xFF) + ((color >> 8) & 0xFF) + (color & 0xFF);
}
