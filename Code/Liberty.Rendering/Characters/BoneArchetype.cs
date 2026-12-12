using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class BoneArchetype
{
    public int Archetype { get; init; } = SceneEngine.InvalidIndex;

    public Transform BoneToRoot { get; init; }
}
