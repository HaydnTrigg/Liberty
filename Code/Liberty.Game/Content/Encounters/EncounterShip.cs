namespace Liberty.Game.Content.Encounters;

public class EncounterShip : EncounterObject
{
    public EncounterShip()
    {
        Role = 0;
        GroupId = 0;
    }

    public int Role;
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
