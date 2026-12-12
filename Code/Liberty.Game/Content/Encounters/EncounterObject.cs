using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterObject
{
    public EncounterObject()
    {
        Hostile = true;
        State = EncounterObjectState.Alive;
        Flags = EncounterObjectFlags.None;
        Attitude = EncounterGroup.NoAttitude;
        Object = 0;
        Npc = null;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public uint GetObject()
    {
        return Object;
    }

    public bool Hostile;
    public int State;
    public EncounterObjectFlags Flags;
    public float Attitude;
    public uint Object;
    public NpcShip? Npc;
    public List<EncounterObjectPart> Parts = new();

    public void CopyFrom(EncounterObject other)
    {
        Hostile = other.Hostile;
        State = other.State;
        Flags = other.Flags;
        Attitude = other.Attitude;
        Object = other.Object;
        Npc = other.Npc;
        CopyParts(Parts, other.Parts);
    }

    public static void CopyParts(List<EncounterObjectPart> parts, List<EncounterObjectPart> other)
    {
        parts.Clear();
        foreach (EncounterObjectPart part in other)
        {
            parts.Add(part.Clone());
        }
    }
}
