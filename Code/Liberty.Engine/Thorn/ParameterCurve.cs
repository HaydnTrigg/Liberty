using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

public abstract class ParameterCurve
{
    private readonly SortedDictionary<int, Key> _keys = [];

    private readonly List<Key> _sortedKeys = [];
    private int _nextId = 2;

    protected ParameterCurve()
    {
        _keys[0] = new Key(0, 0, 0, 0, 0);
        _keys[1] = new Key(1, 1, 0, 0, 1);
        SortKeys();
    }

    protected IReadOnlyDictionary<int, Key> Keys => _keys;

    protected IReadOnlyList<Key> SortedKeys => _sortedKeys;

    public abstract float Evaluate(float time);

    public void AddKey(float time, float value, float inTangent, float outTangent)
    {
        if (time < 0.0f || time > 1.0f)
        {
            return;
        }

        int id = _nextId;
        if (time == 0.0f)
        {
            id = 0;
            SetKey(id, time, value, inTangent, outTangent);
        }
        else if (time == 1.0f)
        {
            id = 1;
            SetKey(id, time, value, inTangent, outTangent);
        }
        else
        {
            _keys[id] = new Key(time, value, inTangent, outTangent, id);
            do
            {
                _nextId++;
            }
            while (_nextId is -1 or 0 or 1);
        }

        Update();
    }

    public float EvaluateStep(int step, int stepCount)
    {
        if (stepCount == 0)
        {
            return Evaluate(0);
        }
        return Evaluate((float)(step % stepCount) / stepCount);
    }

    protected virtual void Update() => SortKeys();

    private void SetKey(int id, float time, float value, float inTangent, float outTangent)
    {
        if (!_keys.ContainsKey(id))
        {
            return;
        }

        if (id == 0)
        {
            time = 0.0f;
        }
        else if (id == 1)
        {
            time = 1.0f;
        }
        else if (time > 1.0f)
        {
            time = 1.0f;
        }
        else if (time < 0.0f)
        {
            time = 0.0f;
        }

        if ((time == 0.0f && id != 0) || (time == 1.0f && id != 1))
        {
            return;
        }

        _keys[id] = new Key(time, value, inTangent, outTangent, id);
        Update();
    }

    private void SortKeys()
    {
        _sortedKeys.Clear();
        foreach (Key key in _keys.Values)
        {
            int hole = _sortedKeys.Count;
            _sortedKeys.Add(key);
            while (hole > 0 && key.Time < _sortedKeys[hole - 1].Time)
            {
                _sortedKeys[hole] = _sortedKeys[hole - 1];
                hole--;
            }
            _sortedKeys[hole] = key;
        }
    }

    protected readonly record struct Key(float Time, float Value, float InTangent, float OutTangent, int Id);
}
