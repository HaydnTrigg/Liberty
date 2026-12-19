using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public class BtDetailMapMaterial() : MaterialBase(new MaterialTexture(), new MaterialTexture())
{
    private const int Diffuse = 0;

    private const int Detail = 1;

    private bool _detailEnabled = true;

    private bool _detailStage = true;

    public override string TypeName => "BtDetailMapMaterial";

    public override float Opacity => Material.Diffuse.W;

    public override MaterialTexture? DiffuseTexture => Textures[Diffuse];

    protected override void Load(MaterialReader reader)
    {
        LoadLighting(reader);
        reader.Texture("Dt", Textures[Diffuse]);
        reader.Texture("Bt", Textures[Detail], false);
    }

    protected override bool VerifyStates()
    {
        _detailEnabled = Services.Library.DetailTexture;
        VerifyTextures();
        _detailStage = true;
        Apply(null);
        bool result = Pipeline.VerifyState();
        _detailStage = result;
        if (!_detailStage || !_detailEnabled)
        {
            DisconnectTexture(Textures[Detail]);
            Apply(null);
            _detailStage = false;
            _detailEnabled = false;
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result;
    }

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        MaterialStates.Lit(ref Pipeline.States, false);
        SetStageTexture(0, Textures[Diffuse]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        uint nextStage = 1;
        if (_detailStage)
        {
            SetStageTexture(1, Textures[Detail]);
            MaterialStates.Detail(ref Pipeline.Stage(1));
            nextStage = 2;
        }
        MaterialStates.Disable(ref Pipeline.Stage(nextStage));
    }

    public override void Unapply(MaterialContext? context)
    {
        MaterialStates.Disable(ref Pipeline.Stage(1));
        base.Unapply(context);
    }
}
