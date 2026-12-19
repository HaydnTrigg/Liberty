using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class BoneArchetype
{
    public ArchetypeLease? Lease { get; init; }

    public EngineArchetype? Archetype => Lease?.Archetype;

    public Transform BoneToRoot { get; init; }
}
