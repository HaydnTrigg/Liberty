namespace Liberty.Rendering.Materials.FL;

public sealed class VisibleCounterMaterial : MaterialBase
{
    public override string TypeName => "VisibleCounterMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    public override bool Apply(MaterialContext? context) => true;

    public override bool Unapply(MaterialContext? context) => true;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) => true;
}
