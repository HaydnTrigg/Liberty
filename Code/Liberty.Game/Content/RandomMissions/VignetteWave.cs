using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteWave
{
    public VignetteWave()
    {
        Required = false;
        Target = false;
        MustKill = false;
        EndsShipObjectives = false;
        CriticalLoot = false;
        CriticalLootGoal = LootGoal.None;
        SpawnKind = ShipGroupSpawnKind.WithPrevious;
        SpawnValue = -1;
    }

    public VignetteWave(bool required, bool target, bool mustKill, bool endsShipObjectives, bool criticalLoot)
    {
        this.Required = required;
        this.Target = target;
        this.MustKill = mustKill;
        this.EndsShipObjectives = endsShipObjectives;
        this.CriticalLoot = criticalLoot;
        CriticalLootGoal = LootGoal.None;
        SpawnKind = ShipGroupSpawnKind.WithPrevious;
        SpawnValue = -1;
    }

    public bool Required;

    public bool Target;

    public bool MustKill;

    public bool EndsShipObjectives;

    public bool CriticalLoot;

    public VignetteShipChoice Choice = new();

    public LootGoal CriticalLootGoal;

    public ShipGroupSpawnKind SpawnKind;

    public int SpawnValue;

    public VignetteWave Clone()
    {
        VignetteWave copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteWave other)
    {
        Required = other.Required;
        Target = other.Target;
        MustKill = other.MustKill;
        EndsShipObjectives = other.EndsShipObjectives;
        CriticalLoot = other.CriticalLoot;
        Choice.CopyFrom(other.Choice);
        CriticalLootGoal = other.CriticalLootGoal;
        SpawnKind = other.SpawnKind;
        SpawnValue = other.SpawnValue;
    }
}
