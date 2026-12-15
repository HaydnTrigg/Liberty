using System.Collections.Generic;

namespace Liberty.Graphics.Resources;

internal sealed class HandleTable<T> where T : class
{
    private readonly Dictionary<uint, T> _objects = [];
    private uint _next = 1;

    public IEnumerable<T> Values => _objects.Values;

    public uint Add(T value)
    {
        while (_next == 0 || _next == uint.MaxValue || _objects.ContainsKey(_next))
        {
            _next++;
        }
        uint id = _next++;
        _objects[id] = value;
        return id;
    }

    public T this[uint id] => _objects[id];

    public T? Get(uint id) => _objects.GetValueOrDefault(id);

    public T? Remove(uint id) => _objects.Remove(id, out T? value) ? value : null;

    public void Clear() => _objects.Clear();
}
