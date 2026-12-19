using System.Numerics;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public class EcEtMaterial : MaterialBase
{
    public EcEtMaterial()
        : base(new MaterialTexture())
    {
        Material.Emissive = new Vector4(1.0f, 1.0f, 1.0f, 0.0f);
    }

    public override string TypeName => "EcEt";

    protected override void Load(MaterialReader reader)
    {
        reader.Color("Ec", ref Material.Emissive);
        reader.Texture("Et", Textures[0]);
    }

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        MaterialStates.Blend(ref Pipeline.States, true, BlendFactor.One, BlendFactor.One);
    }
}
