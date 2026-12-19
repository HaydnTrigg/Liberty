using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class VisibleCounterMaterial : MaterialBase
{
    public override string TypeName => "VisibleCounterMaterial";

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
