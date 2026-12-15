using Liberty.Files;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class VisibleCounterMaterial : MaterialBase
{
    public override string TypeName => "VisibleCounterMaterial";

    public override bool Apply(MaterialContext? context) => true;

    public override bool Unapply(MaterialContext? context) => true;

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options) => true;
}
