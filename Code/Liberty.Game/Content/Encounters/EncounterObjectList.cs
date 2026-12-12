using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectList : List<EncounterObject?>
{
    public void DeleteAll()
    {
        foreach (EncounterObject? encounterObject in this)
        {
            encounterObject?.Delete();
        }
    }

    public EncounterObject? Find(uint objectId)
    {
        if (objectId == 0)
        {
            return null;
        }
        foreach (EncounterObject? encounterObject in this)
        {
            if (encounterObject!.Object == objectId)
            {
                return encounterObject;
            }
        }
        return null;
    }
}
