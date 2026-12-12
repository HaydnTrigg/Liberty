using System;

namespace Liberty.Engine.Thorn;

public sealed class ThnTable
{
    private readonly ThnValue[] _keysAndValues;

    public ThnTable(ThnValue[] keysAndValues)
    {
        if (keysAndValues.Length % 2 != 0)
        {
            throw new ArgumentException("a key without a value", nameof(keysAndValues));
        }
        _keysAndValues = keysAndValues;
    }

    public int Count => _keysAndValues.Length / 2;

    public ThnValue KeyAt(int index) => _keysAndValues[2 * index];

    public ThnValue ValueAt(int index) => _keysAndValues[2 * index + 1];

    public ThnValue this[string key]
    {
        get
        {
            for (int index = 0; index < _keysAndValues.Length; index += 2)
            {
                if (_keysAndValues[index].Kind == ThnKind.String && _keysAndValues[index].String == key)
                {
                    return _keysAndValues[index + 1];
                }
            }
            return default;
        }
    }

    public ThnValue this[double key]
    {
        get
        {
            for (int index = 0; index < _keysAndValues.Length; index += 2)
            {
                if (_keysAndValues[index].Kind == ThnKind.Number && _keysAndValues[index].Number == key)
                {
                    return _keysAndValues[index + 1];
                }
            }
            return default;
        }
    }
}
