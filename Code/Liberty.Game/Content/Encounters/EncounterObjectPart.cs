using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectPart : MissionLoot
{
    public EncounterObjectPart()
    {
        Kind = 0;
        Goal = 0;
        CriticalLoot = null;
    }

    public int Kind;
    public int Goal;
    public VignetteCriticalLoot? CriticalLoot;

    public new EncounterObjectPart Clone()
    {
        EncounterObjectPart copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterObjectPart other)
    {
        base.CopyFrom(other);
        Kind = other.Kind;
        Goal = other.Goal;
        CriticalLoot = other.CriticalLoot;
    }
}
