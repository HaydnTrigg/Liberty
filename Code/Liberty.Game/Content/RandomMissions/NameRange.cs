using System.Collections.Generic;

namespace Liberty.Game.Content.RandomMissions;

public class NameRange
{
    public NameRange()
    {
        Count = 0;
    }

    public void Add(uint first, int last)
    {
        Ranges.Add((first, last));
        Count += (int)((uint)last - first + 1);
    }

    public int Count;

    public List<(uint First, int Last)> Ranges = new();

    public uint Get(uint index)
    {
        if (index >= (uint)Count)
        {
            return 0;
        }

        int range = 0;
        uint size = (uint)Ranges[range].Last - Ranges[range].First + 1;

        while (size <= index)
        {
            ++range;
            index -= size;
            size = (uint)Ranges[range].Last - Ranges[range].First + 1;
        }

        return Ranges[range].First + index;
    }

    public bool Empty()
    {
        return Count == 0;
    }
}
