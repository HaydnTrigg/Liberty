using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public abstract class DetailMapMaterialBase(string detailName) : MaterialBase(MaterialTexture.Clamped(), new MaterialTexture())
{
    protected const int Diffuse = 0;

    protected const int Detail = 1;

    protected float TileRate = TileRateDefault;

    public override MaterialTexture? DiffuseTexture => Textures[Diffuse];

    protected override void Load(MaterialReader reader)
    {
        reader.Color("Ac", ref Material.Ambient);
        LoadDiffuse(reader);
        reader.Texture("Dt", Textures[Diffuse]);
        reader.Texture(detailName, Textures[Detail]);
        reader.Float("TileRate", ref TileRate);
    }

    public override void Unapply(MaterialContext? context)
    {
        ResetDetailStage();
    }
}
