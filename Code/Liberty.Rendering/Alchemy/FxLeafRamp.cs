using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxLeafRamp<TValue>
{
    protected readonly record struct Key(float Time, TValue Value) : IFxTimedKey;

    protected readonly List<Key> Keys = [];

    private float _inverseLength;
    private int _segment;

    public FxEasing Easing { get; set; } = FxEasing.Smooth;

    public int KeyCount => Keys.Count;

    public void Clear() => Keys.Clear();

    protected void AddValue(float time, TValue value)
    {
        FxKeys.Insert(Keys, new Key(time, value));
        ResetSegment();
    }

    protected bool Find(float time, out int lower, out float fraction, out TValue value)
    {
        int last = Keys.Count - 1;
        lower = 0;
        fraction = 0.0f;
        if (time <= Keys[0].Time)
        {
            value = Keys[0].Value;
            return false;
        }
        if (time >= Keys[last].Time)
        {
            value = Keys[last].Value;
            return false;
        }
        if (time < Keys[_segment].Time)
        {
            _segment--;
            while (time < Keys[_segment].Time)
            {
                _segment--;
            }
            UpdateLength();
        }
        else if (Keys[_segment + 1].Time < time)
        {
            _segment++;
            while (Keys[_segment + 1].Time < time)
            {
                _segment++;
            }
            UpdateLength();
        }
        lower = _segment;
        fraction = (time - Keys[_segment].Time) * _inverseLength;
        value = Keys[_segment].Value;
        return true;
    }

    private void ResetSegment()
    {
        _segment = 0;
        _inverseLength = 0.0f;
        if (Keys.Count > 1)
        {
            float length = Keys[1].Time - Keys[0].Time;
            if (length != 0.0f)
            {
                _inverseLength = 1.0f / length;
            }
        }
    }

    private void UpdateLength()
    {
        float length = Keys[_segment + 1].Time - Keys[_segment].Time;
        _inverseLength = length != 0.0f ? 1.0f / length : 0.0f;
    }
}
