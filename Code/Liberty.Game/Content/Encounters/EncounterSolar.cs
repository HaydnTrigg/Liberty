namespace Liberty.Game.Content.Encounters;

public class EncounterSolar : EncounterObject
{
    public EncounterSolar()
    {
        Kind = SolarKind.None;
        Reputation = -1;
    }

    public SolarKind Kind;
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
