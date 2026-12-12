using System;
using System.Collections.Generic;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public sealed class FreeFormCurve : ParameterCurve
{
    private const int HoldValueBits = -1;

    private readonly List<HermiteKey> _curve = [];

    public FreeFormCurve()
    {
        Update();
    }

    public override float Evaluate(float time)
    {
        if (_curve.Count == 0)
        {
            return 0;
        }

        int last = _curve.Count - 1;
        if (last == 0)
        {
            return _curve[0].Value;
        }

        float firstTime = _curve[0].Time;
        float lastTime = _curve[last].Time;

        if (time < firstTime)
        {
            return _curve[0].Value;
        }
        if (time > lastTime)
        {
            return _curve[last].Value;
        }

        int key = Math.Clamp(FloatConversion.DoubleToInt(((double)time - firstTime) / ((double)lastTime - firstTime) * last), 0, last);
        int segmentStart;

        if (_curve[key].Time > time)
        {
            while (key > 0)
            {
                if (_curve[key].Time < time)
                {
                    break;
                }
                key--;
            }
            segmentStart = key;
        }
        else
        {
            while (key <= last)
            {
                if (_curve[key].Time > time)
                {
                    break;
                }
                key++;
            }
            segmentStart = key - 1;
        }

        if (_curve[segmentStart].Time == time || segmentStart >= last)
        {
            return _curve[segmentStart].Value;
        }

        return Hermite(_curve[segmentStart], _curve[segmentStart + 1], time);
    }

    protected override void Update()
    {
        base.Update();

        _curve.Clear();
        foreach (Key key in Keys.Values)
        {
            int index = 0;
            while (index < _curve.Count && !(key.Time <= _curve[index].Time))
            {
                index++;
            }
            _curve.Insert(index, new HermiteKey(key.Value, key.Time, key.InTangent, key.OutTangent));
        }
    }

    private static float Hermite(in HermiteKey start, in HermiteKey end, float time)
    {
        if (end.Time == time)
        {
            return end.Value;
        }

        if (BitConverter.SingleToInt32Bits(start.OutTangent) == HoldValueBits)
        {
            return start.Value;
        }

        double duration = (double)end.Time - start.Time;
        double fraction = ((double)time - start.Time) / duration;
        double fractionSquared = fraction * fraction;
        double fractionCubed = fraction * fractionSquared;

        double h00 = 2 * fractionCubed - 3 * fractionSquared + 1;
        double h01 = 3 * fractionSquared - 2 * fractionCubed;
        double h10 = fractionCubed - 2 * fractionSquared + fraction;
        double h11 = fractionCubed - fractionSquared;

        double result = h10 * start.OutTangent * duration;
        result += h11 * end.InTangent * duration;
        result += h00 * start.Value;
        result += h01 * end.Value;

        return (float)result;
    }

    private readonly record struct HermiteKey(float Value, float Time, float InTangent, float OutTangent);
}
