
namespace Liberty.Game.Content;

public partial class SystemEncounters
{
    public SystemEncounters()
    {
    }

    protected virtual void Destruct()
    {
        for (StdMap<uint, Encounter?>.Iterator it = encounters.begin(); it != encounters.end(); ++it)
        {
            it.Value.second?.Delete();
        }
    }

    public void Delete() => Destruct();

    public Encounter get(uint id)
    {
        return encounters.find(id).Value.second!.Clone();
    }

    public StdMap<uint, Encounter?> encounters = new();
}

public partial class TradeLaneRingInfo : IClone<TradeLaneRingInfo>
{
    public TradeLaneRingInfo()
    {
        ring = 0;
        prev_ring = 0;
        next_ring = 0;
        reputation = unchecked((uint)(-1));
    }

    public uint ring;
    public Vector position;
    public Transform transform = Transform.Identity;
    public uint prev_ring;
    public uint next_ring;
    public uint reputation;

    public TradeLaneRingInfo Clone()
    {
        TradeLaneRingInfo copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(TradeLaneRingInfo other)
    {
        ring = other.ring;
        position = other.position;
        transform = other.transform;
        prev_ring = other.prev_ring;
        next_ring = other.next_ring;
        reputation = other.reputation;
    }
}
