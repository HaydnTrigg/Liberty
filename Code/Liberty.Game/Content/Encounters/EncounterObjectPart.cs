using System;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectPart : MissionLoot
{
    public EncounterObjectPart()
    {
        Kind = EncounterPartKind.None;
        Goal = LootGoal.None;
        CriticalLoot = null;
    }

    public EncounterPartKind Kind;
    public LootGoal Goal;
    public VignetteCriticalLoot? CriticalLoot;

    public VignetteCriticalLoot RequiredCriticalLoot =>
        CriticalLoot ?? throw new InvalidOperationException("The part has no critical loot.");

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
