using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class BackdropMaterial(bool backdrop) : MaterialBase
{
    public override string TypeName => backdrop ? "BackdropMaterial" : "StarsphereMaterial";

    public override bool IsTranslucent => false;

    public override bool Apply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            GroupMaterial.Apply(context);
        }
        return false;
    }

    public override bool Unapply(MaterialContext? context) => context?.Material != null && GroupMaterial.Unapply(context);

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Material == null)
        {
            return false;
        }
        using ScopedRenderState zEnable = ScopedRenderState.SetZEnable(Pipeline, false);
        using ScopedRenderState zWriteEnable = ScopedRenderState.SetZWriteEnable(Pipeline, false);
        using ScopedRenderState zFunction = ScopedRenderState.SetZFunction(Pipeline, CompareFunction.Always);
        return GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }
}
