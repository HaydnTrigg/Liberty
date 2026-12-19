namespace Liberty.Rendering.Materials.Freelancer;

public abstract class StandardMaterial() : MaterialBase(new MaterialTexture())
{
    public override float Opacity => Material.Diffuse.W;

    public override MaterialTexture? DiffuseTexture => Textures[0];

    protected override void Load(MaterialReader reader)
    {
        LoadLighting(reader);
        reader.Texture("Dt", Textures[0]);
    }

    protected void SetDisabledTexture()
    {
        SetStageTexture(0, Textures[0]);
        MaterialStates.Disable(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
    }
}
