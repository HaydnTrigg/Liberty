using System.Collections.Generic;

namespace Liberty.Game.Content;

public class VectorSet<T> : List<T>
{
    public VectorSet()
    {
    }

    public VectorSet(IEnumerable<T> values)
        : base(values)
    {
    }

    public void AddUnique(T value)
    {
        if (!Contains(value))
        {
            Add(value);
        }
    }

    public void AddUnique(IEnumerable<T> values)
    {
        foreach (T value in values)
        {
            AddUnique(value);
        }
    }
}
