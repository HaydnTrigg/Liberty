namespace Liberty.Rendering.Materials.FL;

public sealed class CloakMaterial : StandardMaterial
{
    private static readonly MaterialOption[] OptionTable = StandardOptions(MaterialOptionType.Float4);

    public override string TypeName => "CloakMaterial";

    public override MaterialFlags Flags => MaterialFlags.Translucent | MaterialFlags.OpacityPass | MaterialFlags.ApplyPerPrimitive;

    protected override MaterialOption[] Options => OptionTable;

    public override bool Verify(uint maxPasses, float maxDetailLevel) => true;

    public override bool Apply(MaterialContext? context)
    {
        float alpha = 1.0f;
        if (context != null && RootValue.TryGetFloat(services, context.Instance, out float value))
        {
            alpha = value;
        }

        if (context?.Material != null)
        {
            GroupMaterial.Apply(context);
            pipeline.GetMaterial(out material);
            alpha *= material.Diffuse.W;
        }
        else
        {
            SetDisabledTexture();
        }

        material.Diffuse.W = alpha;
        pipeline.SetMaterial(material);

        alphaBlend = alpha < 1.0f;
        SetRenderStates(alphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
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

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (context.Material == null)
        {
            return true;
        }
        if (alphaBlend)
        {
            flags |= MaterialRenderFlags.NoAlphaTest;
        }
        return GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
    }
}
