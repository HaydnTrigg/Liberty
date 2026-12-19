using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public abstract class TwoPassDetailMapMaterial() : MaterialBase(MaterialTexture.Clamped(), new MaterialTexture(), new MaterialTexture())
{
    protected const int Diffuse = 0;

    protected const int Detail0 = 1;

    protected const int Detail1 = 2;

    protected float TileRate0 = TileRateDefault;

    protected float TileRate1 = TileRateDefault;

    protected uint CurrentPassCount = 2;

    protected bool UseDetailMaps = true;

    protected bool UseDetailStage = true;

    public override uint PassCount => CurrentPassCount;

    public override bool IsTranslucent => false;

    public override MaterialTexture? DiffuseTexture => Textures[Diffuse];

    protected override void Load(MaterialReader reader)
    {
        reader.Color("Ac", ref Material.Ambient);
        LoadDiffuse(reader);
        reader.Texture("Dt", Textures[Diffuse]);
        reader.Texture("Dm0", Textures[Detail0]);
        reader.Float("TileRate0", ref TileRate0);
        reader.Texture("Dm1", Textures[Detail1]);
        reader.Float("TileRate1", ref TileRate1);
    }

    public override void Apply(MaterialContext? context)
    {
    }

    public override void Unapply(MaterialContext? context)
    {
        ResetDetailStage();
    }

    protected void UpdateUseDetailMaps() => UseDetailMaps = Services.Library.DetailTexture;
}
