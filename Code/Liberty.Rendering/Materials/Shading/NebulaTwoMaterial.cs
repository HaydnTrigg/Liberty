using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class NebulaTwoMaterial : NebulaMaterial
{
    public override string TypeName => "NebulaTwo";

    public override bool DrawsOpacityPass => false;

    public override bool IsTwoSided => true;

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options) =>
        DrawTwoSided(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options) >= GraphicsResult.Ok;
}
