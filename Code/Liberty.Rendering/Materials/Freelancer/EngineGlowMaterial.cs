using System.Numerics;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class EngineGlowMaterial : StandardMaterial
{
    public override string TypeName => "EngineGlowMaterial";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        Material = new Material { Diffuse = new Vector4(0.0f, 0.0f, 0.0f, 1.0f), Emissive = new Vector4(0.75f, 0.7f, 0.7f, 1.0f) };
        return base.Verify(maxPasses, maxDetailLevel);
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageStates(0, MaterialStates.StageDisable);
        SetRenderStates(MaterialStates.RenderOpaque);
        Pipeline.SetMaterial(Material);
        return true;
    }
}
