using System;
using System.Collections.Generic;

namespace Liberty.Game.Content;

public class TradeLaneRings : List<TradeLaneRing>, IEquatable<TradeLaneRings>
{
    public TradeLaneRings Clone()
    {
        TradeLaneRings copy = new();
        CopyRings(this, copy);
        return copy;
    }

    public void CopyFrom(TradeLaneRings other)
    {
        CopyRings(other, this);
    }

    public static void CopyRings(List<TradeLaneRing> source, List<TradeLaneRing> destination)
    {
        destination.Clear();
        foreach (TradeLaneRing ring in source)
        {
            destination.Add(ring.Clone());
        }
    }

    public bool Equals(TradeLaneRings? other)
    {
        return other != null && Count > 0 && other.Count > 0 && this[0].Ring == other[0].Ring;
    }
}
