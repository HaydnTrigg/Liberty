using System;

namespace Liberty.Engine.Thorn;

public sealed class ThnTable
{
    private readonly ThnValue[] keysAndValues;

    public ThnTable(ThnValue[] keysAndValues)
    {
        if (keysAndValues.Length % 2 != 0)
        {
            throw new ArgumentException("a key without a value", nameof(keysAndValues));
        }
        this.keysAndValues = keysAndValues;
    }

    public int Count => keysAndValues.Length / 2;

    public ThnValue KeyAt(int index) => keysAndValues[2 * index];

    public ThnValue ValueAt(int index) => keysAndValues[2 * index + 1];

    public ThnValue this[string key]
    {
        get
        {
            for (int index = 0; index < keysAndValues.Length; index += 2)
            {
                if (keysAndValues[index].Kind == ThnKind.String && keysAndValues[index].String == key)
                {
                    return keysAndValues[index + 1];
                }
            }
            return default;
        }
    }

    public ThnValue this[double key]
    {
        get
        {
            for (int index = 0; index < keysAndValues.Length; index += 2)
            {
                if (keysAndValues[index].Kind == ThnKind.Number && keysAndValues[index].Number == key)
                {
                    return keysAndValues[index + 1];
                }
            }
            return default;
        }
    }
}
