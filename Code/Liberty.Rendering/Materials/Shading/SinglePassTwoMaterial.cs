using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class SinglePassTwoMaterial : SinglePassMaterial
{
    public override string TypeName => "SinglePassTwoMaterial";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.TwoSided;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        GraphicsResult result = DrawAlphaTested(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        if (result < GraphicsResult.Ok || context.Vertices == null)
        {
            return result >= GraphicsResult.Ok;
        }
        return DrawBackFaces(context, primitiveType, startVertex, vertexCount, startIndex, indexCount) >= GraphicsResult.Ok;
    }
}
