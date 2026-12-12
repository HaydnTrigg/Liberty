using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public sealed class DfmUVBone
{
    public int Bone { get; init; }

    public required UVBone Projection { get; init; }
}
