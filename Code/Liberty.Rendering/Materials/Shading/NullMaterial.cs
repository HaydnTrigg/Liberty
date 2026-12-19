using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class NullMaterial : MaterialBase
{
    public override string TypeName => "NullMaterial";

    public override bool IsTranslucent => false;

    protected override bool VerifyStates() => true;

    public override void Apply(MaterialContext? context)
    {
    }

    public override void Unapply(MaterialContext? context)
    {
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
    }
}
