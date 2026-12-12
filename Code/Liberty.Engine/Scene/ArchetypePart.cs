namespace Liberty.Engine.Scene;

public sealed class ArchetypePart
{
    public string Name { get; internal set; } = "";

    public uint Crc { get; internal set; }

    public EngineArchetype? Archetype { get; internal set; }
}
