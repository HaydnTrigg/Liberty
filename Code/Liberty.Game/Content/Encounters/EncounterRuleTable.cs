using System;
using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterRuleTable : SortedDictionary<EncounterObjectiveKind, EncounterObjective?>
{
    public new EncounterObjective? this[EncounterObjectiveKind type]
    {
        get
        {
            if (!TryGetValue(type, out EncounterObjective? objective))
            {
                Add(type, null);
            }
            return objective;
        }
        set => base[type] = value;
    }

    public EncounterObjective Require(EncounterObjectiveKind type) =>
        this[type] ?? throw new InvalidOperationException($"The table has no objective of kind {type}.");

    protected virtual void Destruct()
    {
        foreach (EncounterObjectiveKind type in new List<EncounterObjectiveKind>(Keys))
        {
            this[type]?.Delete();
            this[type] = null;
        }
    }

    public void Delete() => Destruct();
}
