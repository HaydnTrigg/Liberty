using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxCurveRamp<TCurve> where TCurve : class
{
    protected readonly record struct Key(float Time, TCurve Curve) : IFxTimedKey;

    protected readonly List<Key> Keys = [];

    public FxEasing Easing { get; set; } = FxEasing.Smooth;

    public int KeyCount => Keys.Count;

    public void Clear() => Keys.Clear();

    public void AddKey(float parameter, TCurve curve) => FxKeys.Insert(Keys, new Key(parameter, curve));

    public TCurve GetKeyCurve(int index) => Keys[index].Curve;

    protected bool Find(float parameter, out int lower)
    {
        int last = Keys.Count - 1;
        if (parameter <= Keys[0].Time || last == 0)
        {
            lower = 0;
            return false;
        }
        if (parameter >= Keys[last].Time)
        {
            lower = last;
            return false;
        }
        int index = 0;
        for (; index < last; index++)
        {
            if (parameter < Keys[index + 1].Time)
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
            case FxEasing.EaseIn:
                return fraction * fraction;
            case FxEasing.EaseOut:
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
        Ease((parameter - Keys[lower].Time) / (Keys[lower + 1].Time - Keys[lower].Time), lowerSample, upperSample);
}
