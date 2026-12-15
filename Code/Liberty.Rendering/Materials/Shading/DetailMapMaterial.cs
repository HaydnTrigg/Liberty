using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class DetailMapMaterial : DetailMapMaterialBase
{
    private static readonly MaterialOption[] s_optionTable = MakeOptions("Dm_name", "Dm_flags");

    private bool _detailEnabled = true;

    private bool _useDetailStage = true;

    public override string TypeName => "DetailMapMaterial";

    protected override MaterialOption[] Options => s_optionTable;

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        _detailEnabled = Services.Library.IsGlobalOptionSet(GlobalMaterialOption.DetailTexture);
        VerifyTextures();
        _useDetailStage = true;
        Apply(null);
        GraphicsResult result = Pipeline.VerifyState();
        _useDetailStage = result >= GraphicsResult.Ok;
        if (!_useDetailStage || !_detailEnabled)
        {
            DisconnectTexture(Textures[DetailTexture]);
            Apply(null);
            _useDetailStage = false;
            _detailEnabled = false;
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[DiffuseTexture]);
        SetStageStates(0, MaterialStates.StageModulate);
        uint nextStage = 1;
        if (_useDetailStage)
        {
            SetStageTexture(1, Textures[DetailTexture]);
            SetStageStates(1, MaterialStates.StageDetail);
            Pipeline.SetTextureCoordinateIndex(1, 0);
            SetStageTileRate(1, TileRate);
            nextStage = 2;
        }
        SetStageStates(nextStage, MaterialStates.StageDisable);
        SetRenderStates(MaterialStates.RenderOpaque);
        return true;
    }
}
