using System;
using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectList : List<EncounterObject>
{
    public void DeleteAll()
    {
        foreach (EncounterObject? encounterObject in this)
        {
            encounterObject?.Delete();
        }
    }

    public EncounterObject? Find(ObjectId objectId)
    {
        if (objectId == ObjectId.None)
        {
            return null;
        }
        foreach (EncounterObject encounterObject in this)
        {
            if (encounterObject.Object == objectId)
            {
                return encounterObject;
            }
        }
        return null;
    }

    public EncounterObject Require(ObjectId objectId) =>
        Find(objectId) ?? throw new InvalidOperationException($"The encounter has no object {objectId.Value}.");
}
