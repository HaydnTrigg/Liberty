using System.Collections.Generic;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.Systems;

public class SystemEncounters
{
    protected virtual void Destruct()
    {
        foreach (Encounter? encounter in Encounters.Values)
        {
            encounter?.Delete();
        }
    }

    public void Delete() => Destruct();

    public Encounter Get(uint id)
    {
        return Encounters[id]!.Clone();
    }

    public Dictionary<uint, Encounter?> Encounters = new();
}
