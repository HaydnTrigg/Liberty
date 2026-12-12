using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class BackdropMaterial(bool backdrop) : MaterialBase
{
    public override string TypeName => backdrop ? "BackdropMaterial" : "StarsphereMaterial";

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    public override bool Apply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            GroupMaterial.Apply(context);
        }
        return false;
    }

    public override bool Unapply(MaterialContext? context) => context?.Material != null && GroupMaterial.Unapply(context);

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (context.Material == null)
        {
            return false;
        }
        using ScopedRenderState zEnable = new(Pipeline, RenderState.ZEnable, 0);
        using ScopedRenderState zWriteEnable = new(Pipeline, RenderState.ZWriteEnable, 0);
        using ScopedRenderState zFunction = new(Pipeline, RenderState.ZFunction, D3D8Values.CompareAlways);
        return GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
    }
}
