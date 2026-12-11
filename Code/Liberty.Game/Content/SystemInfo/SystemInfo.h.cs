
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class SystemEncounters
{
    protected virtual void Destruct()
    {
        foreach (Encounter? encounter in encounters.Values)
        {
            encounter?.Delete();
        }
    }

    public void Delete() => Destruct();

    public Encounter get(uint id)
    {
        return encounters[id]!.Clone();
    }

    public Dictionary<uint, Encounter?> encounters = new();
}

public partial class TradeLaneRingInfo
{
    public TradeLaneRingInfo()
    {
        ring = 0;
        prev_ring = 0;
        next_ring = 0;
    }

    public uint ring;
    public Vector position;
    public Transform transform = Transform.Identity;
    public uint prev_ring;
    public uint next_ring;
}
