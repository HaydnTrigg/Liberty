using System;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ScriptEventSound
{
    public ArchetypeClient.SoundArchetype? Archetype;
    public ThornSound? Entity;

    public uint End;

    public bool Loop = false;

    public bool Spatial = false;

    public ArchetypeClient.SoundArchetype RequiredArchetype => Archetype ?? throw new InvalidOperationException("The event has no sound archetype.");

    public void CopyFrom(ScriptEventSound other)
    {
        Archetype = other.Archetype;
        Entity = other.Entity;
        End = other.End;
        Loop = other.Loop;
        Spatial = other.Spatial;
    }
}
