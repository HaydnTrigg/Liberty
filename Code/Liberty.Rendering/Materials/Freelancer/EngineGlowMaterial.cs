using System.Numerics;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class EngineGlowMaterial : StandardMaterial
{
    public override string TypeName => "EngineGlowMaterial";

    protected override bool VerifyStates()
    {
        Material = new Material { Diffuse = new Vector4(0.0f, 0.0f, 0.0f, 1.0f), Emissive = new Vector4(0.75f, 0.7f, 0.7f, 1.0f) };
        return base.VerifyStates();
    }

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        MaterialStates.Disable(ref Pipeline.Stage(0));
        MaterialStates.Lit(ref Pipeline.States, false);
        Pipeline.SetMaterial(Material);
    }
}
