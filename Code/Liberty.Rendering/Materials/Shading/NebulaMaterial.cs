using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public class NebulaMaterial() : MaterialBase(new MaterialTexture())
{
    public override string TypeName => "Nebula";

    public override bool IsTranslucent => true;

    public override MaterialTexture? DiffuseTexture => Textures[0];

    protected override void Load(MaterialReader reader) => reader.Texture("Dt", Textures[0]);

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        MaterialStates.Blend(ref Pipeline.States, false, BlendFactor.SourceAlpha, BlendFactor.One);
    }
}
