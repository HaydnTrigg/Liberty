using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterShipSpawn : MissionShip
{
    public EncounterShipSpawn()
    {
        Name = null;
        IsTarget = true;
        Role = EncounterShipRole.Defensive;
    }

    public SpaceNpc Npc = new();
    public NpcReputationInfo? Name;
    public bool IsTarget;
    public EncounterShipRole Role;
    public List<EncounterObjectPart> Parts = new();

    public new EncounterShipSpawn Clone()
    {
        EncounterShipSpawn copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterShipSpawn other)
    {
        base.CopyFrom(other);
        Npc.CopyFrom(other.Npc);
        Name = other.Name;
        IsTarget = other.IsTarget;
        Role = other.Role;
        EncounterObject.CopyParts(Parts, other.Parts);
    }
}
