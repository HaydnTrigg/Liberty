using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterRuleTable : SortedDictionary<int, EncounterObjective?>
{
    public new EncounterObjective? this[int type]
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

    protected virtual void Destruct()
    {
        foreach (int type in new List<int>(Keys))
        {
            this[type]?.Delete();
            this[type] = null;
        }
    }

    public void Delete() => Destruct();
}
