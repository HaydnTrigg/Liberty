using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Engine.Scene.Animation;

internal sealed class TargetMap
{
    private readonly List<Target> _keys = [];
    private readonly Dictionary<Target, TargetAffectors> _values = [];

    public int Count => _values.Count;

    public bool TryGetValue(Target key, [MaybeNullWhen(false)] out TargetAffectors value) => _values.TryGetValue(key, out value);

    public TargetAffectors GetOrAdd(Target key)
    {
        if (!_values.TryGetValue(key, out TargetAffectors? value))
        {
            value = new TargetAffectors();
            _values.Add(key, value);
            _keys.Insert(~_keys.BinarySearch(key), key);
        }
        return value;
    }

    public void Remove(Target key)
    {
        if (_values.Remove(key))
        {
            _keys.RemoveAt(_keys.BinarySearch(key));
        }
    }

    public bool FirstKey(out Target key)
    {
        key = _keys.Count != 0 ? _keys[0] : default;
        return _keys.Count != 0;
    }

    public bool NextKey(Target after, out Target key)
    {
        int index = _keys.BinarySearch(after);
        index = index >= 0 ? index + 1 : ~index;
        key = index < _keys.Count ? _keys[index] : default;
        return index < _keys.Count;
    }
}
