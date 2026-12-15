using System;
using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxAnimatedSingle : IFxScalarCurve
{
    private const uint StepSlope = 0xFFFFFFFF;

    private readonly record struct HermiteKey(float Value, float Time, float SlopeIn, float SlopeOut)
    {
        public bool IsStep => BitConverter.SingleToUInt32Bits(SlopeOut) == StepSlope;
    }

    private float _defaultValue = 1.0f;
    private List<HermiteKey>? _keys;
    private FxExtendMode _extendBefore = FxExtendMode.Constant;
    private FxExtendMode _extendAfter = FxExtendMode.Constant;

    public int KeyCount => _keys?.Count ?? 0;

    public float DefaultValue
    {
        get => _defaultValue;
        set => _defaultValue = value;
    }

    public void Clear() => _keys?.Clear();

    public void AddKey(float time, in FxAnimatedKey key)
    {
        _keys ??= [];
        HermiteKey hermite = new(key.Value, time, key.SlopeIn, key.SlopeOut);
        int index = 0;
        while (index < _keys.Count && !(time <= _keys[index].Time))
        {
            index++;
        }
        _keys.Insert(index, hermite);
    }

    public float GetKeyTime(int index) => _keys != null ? _keys[index].Time : 0.0f;

    public FxAnimatedKey GetKey(int index)
    {
        if (_keys == null)
        {
            return default;
        }
        HermiteKey hermite = _keys[index];
        return new FxAnimatedKey { Value = hermite.Value, SlopeIn = hermite.SlopeIn, SlopeOut = hermite.SlopeOut };
    }

    public bool SetExtrapolation(uint flags)
    {
        if (_keys == null)
        {
            return false;
        }
        _extendBefore = (FxExtendMode)(flags & 0x0F);
        _extendAfter = (FxExtendMode)((flags & 0xF0) >> 4);
        return true;
    }

    private static bool HasLinearBit(FxExtendMode mode) => (mode & FxExtendMode.Linear) != 0;

    public float Sample(float time) => _keys != null && _keys.Count != 0 ? Evaluate(_keys, time) : _defaultValue;

    private static int TruncateToInt(float value) =>
        !(value > -9.2e18f && value < 9.2e18f) ? 0 : unchecked((int)(long)value);

    private float Evaluate(List<HermiteKey> keys, float time)
    {
        HermiteKey firstKey = keys[0];
        if (keys.Count == 1)
        {
            if (time == firstKey.Time || (time < firstKey.Time && !HasLinearBit(_extendBefore)))
            {
                return firstKey.Value;
            }
            if (time > firstKey.Time && !HasLinearBit(_extendAfter))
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

        if (time < firstTime || time > lastTime)
        {
            bool before = time < firstTime;
            FxExtendMode mode = before ? _extendBefore : _extendAfter;
            if (mode == FxExtendMode.Constant)
            {
                return before ? firstKey.Value : lastKey.Value;
            }

            float timeIntoCycle = (time - firstTime) % length;
            float curveLengths = (time - firstTime) / length;
            if (curveLengths < 0.0f)
            {
                curveLengths = curveLengths - 1.0f;
            }
            float wholeCycles = TruncateToInt(curveLengths);

            switch (mode)
            {
                case FxExtendMode.Repeat:
                    time = before ? timeIntoCycle + lastTime : timeIntoCycle + firstTime;
                    break;
                case FxExtendMode.Offset:
                    time = before ? timeIntoCycle + lastTime : timeIntoCycle + firstTime;
                    offset = (lastKey.Value - firstKey.Value) * wholeCycles;
                    break;
                case FxExtendMode.Oscillate:
                    if (before)
                    {
                        time = (TruncateToInt(wholeCycles) & 1) != 0 ? firstTime - timeIntoCycle : timeIntoCycle + lastTime;
                    }
                    else
                    {
                        time = (TruncateToInt(wholeCycles) & 1) != 0 ? lastTime - timeIntoCycle : timeIntoCycle + firstTime;
                    }
                    break;
                case FxExtendMode.Linear:
                    return before ? firstKey.Value - (firstKey.Time - time) * firstKey.SlopeIn : lastKey.Value - (lastKey.Time - time) * lastKey.SlopeOut;
            }
        }

        int key = Math.Clamp(TruncateToInt((time - firstTime) / length * segments), 0, segments);
        int startIndex;
        int endIndex;
        if (keys[key].Time > time)
        {
            while (key > 0)
            {
                if (keys[key].Time < time)
                {
                    break;
                }
                key--;
            }
            startIndex = key;
            endIndex = key + 1;
        }
        else
        {
            while (key <= segments)
            {
                if (keys[key].Time > time)
                {
                    break;
                }
                key++;
            }
            endIndex = key;
            startIndex = key - 1;
            if (endIndex > segments && keys[startIndex].Time != time)
            {
                return keys[startIndex].Value + offset;
            }
        }
        return CalculateHermite(keys, startIndex, endIndex, time) + offset;
    }

    private static float CalculateHermite(List<HermiteKey> keys, int first, int second, float time)
    {
        HermiteKey startKey = keys[first];
        if (startKey.Time == time)
        {
            return startKey.Value;
        }
        HermiteKey endKey = keys[second];
        if (endKey.Time == time)
        {
            return endKey.Value;
        }
        float segmentLength = endKey.Time - startKey.Time;
        time = (time - startKey.Time) / segmentLength;
        if (startKey.IsStep)
        {
            return startKey.Value;
        }
        float timeSquared = time * time;
        float timeCubed = time * timeSquared;
        float h00 = 2.0f * timeCubed - 3.0f * timeSquared + 1.0f;
        float h01 = 3.0f * timeSquared - 2.0f * timeCubed;
        float h10 = timeCubed - 2.0f * timeSquared + time;
        float h11 = timeCubed - timeSquared;
        float result = h10 * startKey.SlopeOut * segmentLength;
        result += h11 * endKey.SlopeIn * segmentLength;
        result += h00 * startKey.Value;
        result += h01 * endKey.Value;
        return result;
    }
}
