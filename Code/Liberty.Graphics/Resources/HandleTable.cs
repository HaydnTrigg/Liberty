using System.Collections.Generic;

namespace Liberty.Graphics.Resources;

internal sealed class HandleTable<T> where T : class
{
    private readonly Dictionary<uint, T> objects = [];
    private uint next = 1;

    public IEnumerable<T> Values => objects.Values;

    public IEnumerable<KeyValuePair<uint, T>> Entries => objects;

    public uint Add(T value)
    {
        while (next == 0 || next == uint.MaxValue || objects.ContainsKey(next))
        {
            next++;
        }
        uint id = next++;
        objects[id] = value;
        return id;
    }

    public T? Get(uint id) => objects.GetValueOrDefault(id);

    public T? Remove(uint id) => objects.Remove(id, out T? value) ? value : null;

    public void Clear() => objects.Clear();
}
