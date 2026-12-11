namespace Liberty.Rendering.Materials.FL;

public sealed class HUDIconMaterial : StandardMaterial
{
    public override string TypeName => "HUDIconMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass | MaterialFlags.ApplyPerPrimitive;

    public override bool Apply(MaterialContext? context)
    {
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        if (context != null && services.Instances?.TryGetAppearanceColor(context.Instance, out AppearanceColor color) == true)
        {
            material.Ambient = color.Color;
            material.Diffuse.W = color.Opacity;
        }
        pipeline.SetMaterial(material);
        SetRenderStates(material.Diffuse.W < 1.0f || alphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        return true;
    }
}
