using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials.Shading;

public sealed class DcDtEtMaterial() : MaterialBase(new MaterialTexture(), new MaterialTexture())
{
    private const int Diffuse = 0;

    private const int Emissive = 1;

    private bool _useEmissiveTexture = true;

    public override string TypeName => "DcDtEt";

    public override MaterialTexture? DiffuseTexture => Textures[Diffuse];

    protected override void Load(MaterialReader reader)
    {
        LoadDiffuse(reader);
        reader.Texture("Dt", Textures[Diffuse]);
        reader.Texture("Et", Textures[Emissive]);
    }

    protected override bool VerifyStates()
    {
        UpdateUseEmissiveTexture();
        VerifyTextures();
        Apply(null);
        bool result = Pipeline.VerifyState();
        if (!result || !_useEmissiveTexture)
        {
            DisconnectTexture(Textures[Emissive]);
            if (_useEmissiveTexture)
            {
                Apply(null);
                result = Pipeline.VerifyState();
            }
        }
        Unapply(null);
        return result;
    }

    public override void Update(float seconds)
    {
        base.Update(seconds);
        UpdateUseEmissiveTexture();
    }

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        MaterialStates.Lit(ref Pipeline.States, false);
        SetStageTexture(0, Textures[Diffuse]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        uint nextStage = 1;
        if (_useEmissiveTexture && Textures[Emissive].Reference != TextureReference.None)
        {
            Pipeline.Stage(1).TextureCoordinateIndex = 0;
            SetStageTexture(1, Textures[Emissive]);
            MaterialStates.Combine(ref Pipeline.Stage(1), TextureOperation.Add, TextureOperation.Modulate, TextureArgument.Current);
            nextStage = 2;
        }
        MaterialStates.Disable(ref Pipeline.Stage(nextStage));
    }

    private void UpdateUseEmissiveTexture() => _useEmissiveTexture = Services.Library.EmissiveTexture;
}
