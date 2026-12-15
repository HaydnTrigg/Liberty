using System.Collections.Generic;

namespace Liberty.Game.Content.RandomMissions;

public class NameRange
{
    public NameRange()
    {
        Count = 0;
    }

    public void Add(StringId first, StringId last)
    {
        Ranges.Add((first, last));
        Count += (int)(last - first + 1);
    }

    public int Count;

    public List<(StringId First, StringId Last)> Ranges = new();

    public StringId Get(uint index)
    {
        if (index >= (uint)Count)
        {
            return StringId.None;
        }

        int range = 0;
        uint size = Ranges[range].Last - Ranges[range].First + 1;

        while (size <= index)
        {
            ++range;
            index -= size;
            size = Ranges[range].Last - Ranges[range].First + 1;
        }

        return Ranges[range].First + index;
    }

    public bool Empty()
    {
        return Count == 0;
    }
}
