namespace Liberty.Game.Content.Encounters;

public class EncounterLoot : EncounterObject
{
    public EncounterLoot()
    {
        Owner = 0;
        Count = 0;
        Kind = 0;
        Goal = 0;
        CarrierClient = 0;
        CargoId = SubObjectIds.None;
        Good = 0;
    }

    public uint Owner;
    public int Count;
    public int Kind;
    public int Goal;
    public uint CarrierClient;
    public ushort CargoId;
    public uint Good;

    public EncounterLoot Clone()
    {
        EncounterLoot copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterLoot other)
    {
        base.CopyFrom(other);
        Owner = other.Owner;
        Count = other.Count;
        Kind = other.Kind;
        Goal = other.Goal;
        CarrierClient = other.CarrierClient;
        CargoId = other.CargoId;
        Good = other.Good;
    }
}
