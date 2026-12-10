using System;
using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxAnimatedSingle : IFxScalarCurve
{
    private const int ExtendConstant = 0;
    private const int ExtendRepeat = 1;
    private const int ExtendOffset = 2;
    private const int ExtendOscillate = 3;
    private const int ExtendLinear = 4;
    private const uint StepSlope = 0xFFFFFFFF;

    private readonly record struct HermiteKey(float Value, float Time, float In, float Out)
    {
        public bool IsStep => BitConverter.SingleToUInt32Bits(Out) == StepSlope;
    }

    private float defaultValue = 1.0f;
    private List<HermiteKey>? keys;
    private int extend = ExtendConstant;

    public int KeyCount => keys?.Count ?? 0;

    public float DefaultValue
    {
        get => defaultValue;
        set => defaultValue = value;
    }

    public void Clear() => keys?.Clear();

    public int AddKey(float time, in FxAnimatedKey key)
    {
        keys ??= [];
        HermiteKey hermite = new(key.Value, time, key.SlopeIn, key.SlopeOut);
        int index = 0;
        while (index < keys.Count && !(time <= keys[index].Time))
        {
            index++;
        }
        keys.Insert(index, hermite);
        return index;
    }

    public float GetKeyTime(int index) => keys != null ? keys[index].Time : 0.0f;

    public FxAnimatedKey GetKey(int index)
    {
        if (keys == null)
        {
            return default;
        }
        HermiteKey hermite = keys[index];
        return new FxAnimatedKey { Value = hermite.Value, SlopeIn = hermite.In, SlopeOut = hermite.Out };
    }

    public bool SetExtrapolation(uint flags)
    {
        if (keys == null)
        {
            return false;
        }
        extend = (int)flags;
        return true;
    }

    public float Sample(float time) => keys != null && keys.Count != 0 ? Evaluate(keys, time) : defaultValue;

    private static int TruncateToInt(float value) =>
        !(value > -9.2e18f && value < 9.2e18f) ? 0 : unchecked((int)(long)value);

    private float Evaluate(List<HermiteKey> keys, float t)
    {
        HermiteKey firstKey = keys[0];
        if (keys.Count == 1)
        {
            if (t == firstKey.Time || (t < firstKey.Time && (extend & ExtendLinear) == 0))
            {
                return firstKey.Value;
            }
            if (t > firstKey.Time && (extend & (ExtendLinear << 4)) == 0)
            {
                return firstKey.Value;
            }
        }

        int segments = keys.Count - 1;
        HermiteKey lastKey = keys[segments];
        float firstTime = firstKey.Time;
        float lastTime = lastKey.Time;
        float length = lastTime - firstTime;
        float offset = 0.0f;

        if (t < firstTime || t > lastTime)
        {
            bool before = t < firstTime;
            int mode = before ? extend & 0x0F : (extend & 0xF0) >> 4;
            if (mode == ExtendConstant)
            {
                return before ? firstKey.Value : lastKey.Value;
            }

            float rest = (t - firstTime) % length;
            float turns = (t - firstTime) / length;
            if (turns < 0.0f)
            {
                turns = turns - 1.0f;
            }
            float cycles = TruncateToInt(turns);

            switch (mode)
            {
                case ExtendRepeat:
                    t = before ? rest + lastTime : rest + firstTime;
                    break;
                case ExtendOffset:
                    t = before ? rest + lastTime : rest + firstTime;
                    offset = (lastKey.Value - firstKey.Value) * cycles;
                    break;
                case ExtendOscillate:
                    if (before)
                    {
                        t = (TruncateToInt(cycles) & 1) != 0 ? firstTime - rest : rest + lastTime;
                    }
                    else
                    {
                        t = (TruncateToInt(cycles) & 1) != 0 ? lastTime - rest : rest + firstTime;
                    }
                    break;
                case ExtendLinear:
                    return before ? firstKey.Value - (firstKey.Time - t) * firstKey.In : lastKey.Value - (lastKey.Time - t) * lastKey.Out;
            }
        }

        int key = Math.Clamp(TruncateToInt((t - firstTime) / length * segments), 0, segments);
        int p0;
        int p1;
        if (keys[key].Time > t)
        {
            while (key > 0)
            {
                if (keys[key].Time < t)
                {
                    break;
                }
                key--;
            }
            p0 = key;
            p1 = key + 1;
        }
        else
        {
            while (key <= segments)
            {
                if (keys[key].Time > t)
                {
                    break;
                }
                key++;
            }
            p1 = key;
            p0 = key - 1;

            if (p1 > segments && keys[p0].Time != t)
            {
                return keys[p0].Value + offset;
            }
        }
        return CalculateHermite(keys, p0, p1, t) + offset;
    }

    private static float CalculateHermite(List<HermiteKey> keys, int first, int second, float t)
    {
        HermiteKey p0 = keys[first];
        if (p0.Time == t)
        {
            return p0.Value;
        }
        HermiteKey p1 = keys[second];
        if (p1.Time == t)
        {
            return p1.Value;
        }
        float dt = p1.Time - p0.Time;
        t = (t - p0.Time) / dt;
        if (p0.IsStep)
        {
            return p0.Value;
        }
        float t2 = t * t;
        float t3 = t * t2;
        float h00 = 2.0f * t3 - 3.0f * t2 + 1.0f;
        float h01 = 3.0f * t2 - 2.0f * t3;
        float h10 = t3 - 2.0f * t2 + t;
        float h11 = t3 - t2;
        float result = h10 * p0.Out * dt;
        result += h11 * p1.In * dt;
        result += h00 * p0.Value;
        result += h01 * p1.Value;
        return result;
    }
}
