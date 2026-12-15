namespace Liberty.Game.Content.Encounters;

public class EncounterShip : EncounterObject
{
    public EncounterShip()
    {
        Role = EncounterShipRole.None;
        GroupId = 0;
    }

    public EncounterShipRole Role;
    public int GroupId;

    public EncounterShip Clone()
    {
        EncounterShip copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterShip other)
    {
        base.CopyFrom(other);
        Role = other.Role;
        GroupId = other.GroupId;
    }
}
