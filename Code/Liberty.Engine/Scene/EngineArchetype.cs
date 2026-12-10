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

    internal int AddReference(SceneEngine engine)
    {
        References++;

        foreach (ArchetypePart part in Parts)
        {
            engine.HoldArchetype(part.Archetype?.Id ?? SceneEngine.InvalidIndex);
        }
        return References;
    }

    internal int ReleaseReference(SceneEngine engine)
    {
        References--;
        foreach (ArchetypePart part in Parts)
        {
            engine.ReleaseArchetype(part.Archetype?.Id ?? SceneEngine.InvalidIndex);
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

public sealed class ArchetypePart
{
    public string Name { get; internal set; } = "";

    public uint Crc { get; internal set; }

    public EngineArchetype? Archetype { get; internal set; }
}

public sealed class ArchetypeJoint(ArchetypePart parent, ArchetypePart child, JointInfo info)
{
    public ArchetypePart Parent { get; } = parent;

    public ArchetypePart Child { get; } = child;

    public JointInfo Info { get; } = info;
}
