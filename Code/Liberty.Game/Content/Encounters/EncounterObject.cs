using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Content.Encounters;

public class EncounterObject
{
    public EncounterObject()
    {
        Hostile = true;
        State = EncounterObjectState.Alive;
        Attitude = EncounterGroup.NoAttitude;
        Object = ObjectId.None;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public ObjectId GetObject()
    {
        return Object;
    }

    public bool Hostile;
    public EncounterObjectState State;
    public bool IsTarget;
    public float Attitude;
    public ObjectId Object;
    [AllowNull]
    public NpcShip Npc
    {
        get => _npc ?? throw new InvalidOperationException("The encounter's object is no ship.");
        set => _npc = value;
    }

    private NpcShip? _npc;
    public List<EncounterObjectPart> Parts = new();

    public void CopyFrom(EncounterObject other)
    {
        Hostile = other.Hostile;
        State = other.State;
        IsTarget = other.IsTarget;
        Attitude = other.Attitude;
        Object = other.Object;
        _npc = other._npc;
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
