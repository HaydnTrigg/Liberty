namespace Liberty.Game.Content.Encounters;

public class EncounterSolar : EncounterObject
{
    public EncounterSolar()
    {
        Kind = -1;
        Reputation = -1;
    }

    public int Kind;
    public int Reputation;

    public EncounterSolar Clone()
    {
        EncounterSolar copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterSolar other)
    {
        base.CopyFrom(other);
        Kind = other.Kind;
        Reputation = other.Reputation;
    }
}
