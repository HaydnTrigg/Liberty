namespace Liberty.Engine.Scene;

public sealed class ArchetypePart
{
    internal ArchetypePart(string name, EngineArchetype archetype)
    {
        Name = name;
        Crc = PartName.FromName(name).Crc;
        Archetype = archetype;
    }

    public string Name { get; }

    public uint Crc { get; }

    public EngineArchetype Archetype { get; }
}
