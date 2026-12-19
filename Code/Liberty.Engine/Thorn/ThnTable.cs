using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

public sealed class ThnTable(int capacity)
{
    private readonly OrderedDictionary<ThnValue, ThnValue> _entries = new(capacity);

    public ThnValue this[ThnValue key] => _entries.TryGetValue(key, out ThnValue value) ? value : default;

    public IEnumerable<KeyValuePair<ThnValue, ThnValue>> Entries => _entries;

    internal void Set(ThnValue key, ThnValue value)
    {
        if (value.IsNil)
        {
            _entries.Remove(key);
        }
        else
        {
            _entries[key] = value;
        }
    }
}
