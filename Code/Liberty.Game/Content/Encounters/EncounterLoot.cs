namespace Liberty.Game.Content.Encounters;

public class EncounterLoot : EncounterObject
{
    public EncounterLoot()
    {
        Owner = ObjectId.None;
        Count = 0;
        Kind = EncounterPartKind.None;
        Goal = LootGoal.None;
        CarrierClient = ClientId.None;
        CargoId = SubObjectIds.None;
        Good = GoodId.None;
    }

    public ObjectId Owner;
    public int Count;
    public EncounterPartKind Kind;
    public LootGoal Goal;
    public ClientId CarrierClient;
    public ushort CargoId;
    public GoodId Good;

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
