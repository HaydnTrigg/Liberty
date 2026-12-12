using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Engine.Scene.Animation;

internal sealed class TargetMap
{
    private readonly SortedSet<Target> _keys = [];
    private readonly Dictionary<Target, TargetAffectors> _values = [];

    public int Count => _values.Count;

    public bool TryGetValue(Target key, [MaybeNullWhen(false)] out TargetAffectors value) => _values.TryGetValue(key, out value);

    public TargetAffectors GetOrAdd(Target key)
    {
        if (!_values.TryGetValue(key, out TargetAffectors? value))
        {
            value = new TargetAffectors();
            _values.Add(key, value);
            _keys.Add(key);
        }
        return value;
    }

    public void Remove(Target key)
    {
        if (_values.Remove(key))
        {
            _keys.Remove(key);
        }
    }

    public bool FirstKey(out Target key)
    {
        key = _keys.Min;
        return _keys.Count != 0;
    }

    public bool NextKey(Target after, out Target key)
    {
        if (_keys.Count != 0 && after.CompareTo(_keys.Max) < 0)
        {
            foreach (Target next in _keys.GetViewBetween(after, _keys.Max))
            {
                if (next.CompareTo(after) > 0)
                {
                    key = next;
                    return true;
                }
            }
        }
        key = default;
        return false;
    }
}
