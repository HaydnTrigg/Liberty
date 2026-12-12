namespace Liberty.Rendering.Materials.Freelancer;

public sealed class HudIconMaterial : StandardMaterial
{
    public override string TypeName => "HUDIconMaterial";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass | MaterialFlags.ApplyPerPrimitive;

    public override bool Apply(MaterialContext? context)
    {
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        if (context != null && Services.Instances?.TryGetAppearanceColor(context.Instance, out AppearanceColor color) == true)
        {
            Material.Ambient = color.Color;
            Material.Diffuse.W = color.Opacity;
        }
        Pipeline.SetMaterial(Material);
        SetRenderStates(Material.Diffuse.W < 1.0f || AlphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        return true;
    }
}
