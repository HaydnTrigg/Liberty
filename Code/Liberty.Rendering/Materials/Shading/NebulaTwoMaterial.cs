using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class NebulaTwoMaterial : NebulaMaterial
{
    public override string TypeName => "NebulaTwo";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.Translucent | MaterialFlags.TwoSided;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        DrawTwoSided(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
}
