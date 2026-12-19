using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Engine.Scene;

public sealed class EngineArchetype
{
    private object?[] _slots = [];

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

    public bool IsFreed { get; internal set; }

    public List<ArchetypePart> Parts { get; } = [];

    public List<ArchetypeJoint> Joints { get; } = [];

    public bool IsCompound => Parts.Count > 0;

    public IEnumerable<string> HardpointNames => Hardpoints.NamesOf(this);

    public bool TryGetHardpoint(PartName name, out HardpointInfo info) => Hardpoints.TryGet(this, name, out info);

    public bool TryGet<T>(ComponentSlot<T> slot, [MaybeNullWhen(false)] out T value) => slot.TryGet(_slots, out value);

    public void Set<T>(ComponentSlot<T> slot, T value) => slot.Set(ref _slots, value);

    public void Clear(ComponentSlot slot) => slot.Clear(_slots);

    internal void AddReference()
    {
        if (IsFreed)
        {
            return;
        }

        References++;

        foreach (ArchetypePart part in Parts)
        {
            part.Archetype.AddReference();
        }
    }

    internal int ReleaseReference(SceneEngine engine)
    {
        References--;
        foreach (ArchetypePart part in Parts)
        {
            engine.ReleaseArchetype(part.Archetype);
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

    public string? GetPartName(EngineArchetype archetype) => Parts.Find(part => part.Archetype == archetype)?.Name;
}
