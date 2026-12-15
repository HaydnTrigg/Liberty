using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public sealed class DfmFaceGroup
{
    public IMaterial? Material { get; set; }

    public int MinVertex { get; set; }

    public int MaxVertex { get; set; }

    public ushort[] Indices { get; set; } = [];

    public int UVBone { get; set; } = -1;

    internal void Render(IDeformableGraphics? graphics, DeformablePart part, MaterialContext context, int startIndex, UVBoneContext? uvContext)
    {
        int vertexCount = 0;
        if (Material is { } material && Indices.Length != 0)
        {
            vertexCount = MaxVertex - MinVertex + 1;
            context.ComponentContext = uvContext;
            graphics?.DrawFaceGroup(part, material, context, MinVertex, vertexCount, startIndex, Indices.Length);
        }
    }
}
