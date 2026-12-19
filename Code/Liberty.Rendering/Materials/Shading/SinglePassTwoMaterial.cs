using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class SinglePassTwoMaterial : SinglePassMaterial
{
    public override string TypeName => "SinglePassTwoMaterial";

    public override bool DrawsOpacityPass => false;

    public override bool IsTwoSided => true;

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (DrawAlphaTested(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options) && context.Vertices != null)
        {
            DrawBackFaces(context, primitiveType, startVertex, vertexCount, startIndex, indexCount);
        }
    }
}
