using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterShipGroups : List<EncounterShipGroup>
{
    public bool HasWaiting()
    {
        foreach (EncounterShipGroup group in this)
        {
            if (group.Required && !group.Spawned)
            {
                return true;
            }
        }
        return false;
    }
}
