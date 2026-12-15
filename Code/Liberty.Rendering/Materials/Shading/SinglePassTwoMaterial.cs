using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class SinglePassTwoMaterial : SinglePassMaterial
{
    public override string TypeName => "SinglePassTwoMaterial";

    public override bool DrawsOpacityPass => false;

    public override bool IsTwoSided => true;

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        GraphicsResult result = DrawAlphaTested(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        if (result < GraphicsResult.Ok || context.Vertices == null)
        {
            return result >= GraphicsResult.Ok;
        }
        return DrawBackFaces(context, primitiveType, startVertex, vertexCount, startIndex, indexCount) >= GraphicsResult.Ok;
    }
}
