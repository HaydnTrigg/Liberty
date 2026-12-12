using System.Collections.Generic;

namespace Liberty.Game.Content;

public class TradeLane
{
    public TradeLane()
    {
        ForwardTime = -1.0f;
        BackwardTime = -1.0f;
        AttackChance = 0.0f;
        AttackTime = 0.0f;
    }

    public int FindRing(uint ring)
    {
        int index = Rings.FindIndex(entry => entry.Ring == ring);
        return index < 0 ? Rings.Count : index;
    }

    public TradeLaneRings Rings = new();
    public Vector Start;
    public Vector End;
    public Transform Orientation = Transform.Identity;
    public List<uint> ForwardShips = new();
    public List<uint> BackwardShips = new();
    public float ForwardTime;
    public float BackwardTime;
    public float AttackChance;
    public float AttackTime;
    public WeightedVector<TradeLaneTarget> Targets = new();
}
