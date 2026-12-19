using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public sealed class DfmFaceGroup
{
    public MaterialBase? Material { get; set; }

    public int MinVertex { get; set; }

    public int MaxVertex { get; set; }

    public ushort[] Indices { get; set; } = [];

    public int UVBone { get; set; } = -1;

    internal void Render(DeformablePart part, MaterialContext context, int startIndex, UVBoneContext? uvContext)
    {
        if (Material is { } material && Indices.Length != 0)
        {
            context.ComponentContext = uvContext;
            context.VertexBuffer = part.VertexBuffer;
            context.IndexBuffer = part.IndexBuffer;
            material.Submit(context, PrimitiveType.TriangleList, MinVertex, MaxVertex - MinVertex + 1, startIndex, Indices.Length, new DrawOptions { Prebound = true });
        }
    }
}
