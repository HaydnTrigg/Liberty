using Liberty.Files;

namespace Liberty.Rendering.Materials.Shading;

public sealed class NullMaterial : MaterialBase
{
    public override string TypeName => "NullMaterial";

    public override bool IsTranslucent => false;

    public override bool Verify(uint maxPasses, float maxDetailLevel) => true;

    public override bool Apply(MaterialContext? context) => true;

    public override bool Unapply(MaterialContext? context) => true;

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options) => true;
}
