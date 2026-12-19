using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class DetailMapMaterial() : DetailMapMaterialBase("Dm")
{
    private bool _detailEnabled = true;

    private bool _useDetailStage = true;

    public override string TypeName => "DetailMapMaterial";

    protected override bool VerifyStates()
    {
        _detailEnabled = Services.Library.DetailTexture;
        VerifyTextures();
        _useDetailStage = true;
        Apply(null);
        bool result = Pipeline.VerifyState();
        _useDetailStage = result;
        if (!_useDetailStage || !_detailEnabled)
        {
            DisconnectTexture(Textures[Detail]);
            Apply(null);
            _useDetailStage = false;
            _detailEnabled = false;
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result;
    }

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[Diffuse]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        uint nextStage = 1;
        if (_useDetailStage)
        {
            SetStageTexture(1, Textures[Detail]);
            MaterialStates.Detail(ref Pipeline.Stage(1));
            Pipeline.Stage(1).TextureCoordinateIndex = 0;
            SetStageTileRate(1, TileRate);
            nextStage = 2;
        }
        MaterialStates.Disable(ref Pipeline.Stage(nextStage));
        MaterialStates.Lit(ref Pipeline.States, false);
    }
}
