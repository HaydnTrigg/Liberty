namespace Liberty.Rendering.Materials.Freelancer;

public sealed class HudIconMaterial : StandardMaterial
{
    public override string TypeName => "HUDIconMaterial";

    public override bool AppliesPerPrimitive => true;

    public override void Apply(MaterialContext? context)
    {
        SetStageTexture(0, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        if (context != null && Services.Instances?.TryGetAppearanceColor(context.Instance, out AppearanceColor color) == true)
        {
            Material.Ambient = color.Color;
            Material.Diffuse.W = color.Opacity;
        }
        Pipeline.SetMaterial(Material);
        MaterialStates.Lit(ref Pipeline.States, Material.Diffuse.W < 1.0f || AlphaBlend);
    }
}
