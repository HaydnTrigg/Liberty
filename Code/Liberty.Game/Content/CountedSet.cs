using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content;

public class CountedSet<TKey> where TKey : notnull
{
    private readonly Dictionary<TKey, int> _counts = new();

    public int Count => _counts.Count;

    public bool Contains(TKey key) => _counts.ContainsKey(key);

    public void Use(TKey key)
    {
        _counts[key] = _counts.GetValueOrDefault(key) + 1;
    }

    public int Release(TKey key)
    {
        if (!_counts.TryGetValue(key, out int count))
        {
            return 0;
        }
        count--;
        if (count == 0)
        {
            _counts.Remove(key);
        }
        else
        {
            _counts[key] = count;
        }
        return count;
    }
}
