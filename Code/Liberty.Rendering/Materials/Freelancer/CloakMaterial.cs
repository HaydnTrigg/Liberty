using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class CloakMaterial : StandardMaterial
{
    public override string TypeName => "CloakMaterial";

    public override bool IsTranslucent => true;

    public override bool AppliesPerPrimitive => true;

    protected override bool VerifyStates() => true;

    protected override void LoadAmbient(MaterialReader reader) => reader.Color4("Ac", ref Material.Ambient);

    public override void Apply(MaterialContext? context)
    {
        float alpha = 1.0f;
        if (context != null && RootValue.TryGetFloat(Services, context.Instance, out float value))
        {
            alpha = value;
        }

        if (context?.Material != null)
        {
            context.RequiredMaterial.Apply(context);
            Pipeline.GetMaterial(out Material);
            alpha *= Material.Diffuse.W;
        }
        else
        {
            SetDisabledTexture();
        }

        Material.Diffuse.W = alpha;
        Pipeline.SetMaterial(Material);

        AlphaBlend = alpha < 1.0f;
        MaterialStates.Lit(ref Pipeline.States, AlphaBlend);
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
        if (AlphaBlend)
        {
            options = options with { NoAlphaTest = true };
        }
        context.RequiredMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }
}
