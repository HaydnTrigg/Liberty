using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class BackdropMaterial(bool backdrop) : MaterialBase
{
    public override string TypeName => backdrop ? "BackdropMaterial" : "StarsphereMaterial";

    public override bool IsTranslucent => false;

    public override void Apply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            context.RequiredMaterial.Apply(context);
        }
    }

    public override void Unapply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            context.RequiredMaterial.Unapply(context);
        }
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Material == null)
        {
            return;
        }
        using ScopedState<bool> zEnable = new(ref Pipeline.States.ZEnable, false);
        using ScopedState<bool> zWriteEnable = new(ref Pipeline.States.ZWriteEnable, false);
        using ScopedState<CompareFunction> zFunction = new(ref Pipeline.States.ZFunction, CompareFunction.Always);
        context.RequiredMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }
}
