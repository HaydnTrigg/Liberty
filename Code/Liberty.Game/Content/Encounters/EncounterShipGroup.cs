using System.Collections.Generic;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Encounters;

public class EncounterShipGroup
{
    public int GetId()
    {
        return Id;
    }

    public bool Required;
    public bool Spawned;
    public bool EndsShipObjectives;
    public int SpawnKind;
    public int SpawnValue;
    public SystemInfo? System;
    public Transform Transform = Transform.Identity;
    public float Attitude;
    public IdString Formation = new();
    public List<EncounterShipSpawn> Ships = new();
    public int Id;

    public EncounterShipGroup()
    {
        Required = true;
        Spawned = false;
        EndsShipObjectives = false;
        SpawnKind = ShipGroupSpawnKind.WithPrevious;
        SpawnValue = -1;
        System = null;
        Attitude = EncounterGroup.NoAttitude;
        Formation = new IdString("transport_liberty");
        Id = ++ContentModule.Current._lastShipGroupId;
    }
}
