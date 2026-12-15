using System.Collections.Generic;

namespace Liberty.Engine.Scene;

public sealed class EngineArchetype
{
    internal EngineArchetype(int id, PartName name)
    {
        Id = id;
        Name = name.SafeName;
        Crc = name.Crc;
    }

    public int Id { get; }

    public string Name { get; }

    public uint Crc { get; }

    public int References { get; private set; }

    public List<ArchetypePart> Parts { get; } = [];

    public List<ArchetypeJoint> Joints { get; } = [];

    internal void AddReference(SceneEngine engine)
    {
        References++;

        foreach (ArchetypePart part in Parts)
        {
            engine.HoldArchetype(part.Archetype.Id);
        }
    }

    internal int ReleaseReference(SceneEngine engine)
    {
        References--;
        foreach (ArchetypePart part in Parts)
        {
            engine.ReleaseArchetype(part.Archetype.Id);
        }
        return References;
    }

    public ArchetypePart? GetPart(PartName name)
    {
        foreach (ArchetypePart part in Parts)
        {
            if (part.Crc == name.Crc)
            {
                return part;
            }
        }
        return null;
    }
}
