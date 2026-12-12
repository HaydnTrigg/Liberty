using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class EcEtTwoMaterial : EcEtMaterial
{
    public override string TypeName => "EcEtTwo";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.TwoSided;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        DrawTwoSided(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
}
