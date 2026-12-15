using Liberty.Files;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class CloakMaterial : StandardMaterial
{
    private static readonly MaterialOption[] s_optionTable = StandardOptions(MaterialOptionType.Float4);

    public override string TypeName => "CloakMaterial";

    public override bool IsTranslucent => true;

    public override bool AppliesPerPrimitive => true;

    protected override MaterialOption[] Options => s_optionTable;

    public override bool Verify(uint maxPasses, float maxDetailLevel) => true;

    public override bool Apply(MaterialContext? context)
    {
        float alpha = 1.0f;
        if (context != null && RootValue.TryGetFloat(Services, context.Instance, out float value))
        {
            alpha = value;
        }

        if (context?.Material != null)
        {
            GroupMaterial.Apply(context);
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
        SetRenderStates(AlphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            GroupMaterial.Unapply(context);
        }
        return true;
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Material == null)
        {
            return true;
        }
        if (AlphaBlend)
        {
            options = options with { NoAlphaTest = true };
        }
        return GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }
}
