using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteRangeList
{
    public void Add(VignetteRangeList other)
    {
        foreach (VignetteRange range in other.Ranges)
        {
            Add(in range);
        }
    }

    public bool Contains(float value)
    {
        foreach (VignetteRange range in Ranges)
        {
            if (range.Contains(value))
            {
                return true;
            }
        }
        return false;
    }

    public bool Overlaps(in VignetteRange other)
    {
        foreach (VignetteRange range in Ranges)
        {
            if (range.Overlaps(in other))
            {
                return true;
            }
        }
        return false;
    }

    public List<VignetteRange> Ranges = new();

    public VignetteRangeList Clone()
    {
        VignetteRangeList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteRangeList other)
    {
        Ranges.Clear();
        Ranges.AddRange(other.Ranges);
    }

    public void Add(in VignetteRange range)
    {
        foreach (VignetteRange existing in Ranges)
        {
            if (existing == range)
            {
                return;
            }
        }
        Ranges.Add(range);
    }

    public void Shift(in VignetteRange range)
    {
        if (Ranges.Count == 0)
        {
            Add(in range);
            return;
        }

        foreach (ref VignetteRange shiftedRange in CollectionsMarshal.AsSpan(Ranges))
        {
            shiftedRange.AddAssign(in range);
        }
    }
}
