using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class DetailMap2Dm1Msk2PassMaterial : DetailMapMaterialBase
{
    private static readonly MaterialOption[] s_optionTable = MakeOptions("Dm1_name", "Dm1_flags");

    private uint _passCount = 2;

    private bool _detailEnabled = true;

    private bool _useDetailStage = true;

    public override string TypeName => "DetailMap2Dm1Msk2PassMaterial";

    public override uint PassCount => _passCount;

    public override bool IsTranslucent => false;

    protected override MaterialOption[] Options => s_optionTable;

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        _passCount = 2;
        _detailEnabled = Services.Library.IsGlobalOptionSet(GlobalMaterialOption.DetailTexture);
        VerifyTextures();
        _useDetailStage = true;
        ApplyPass(0);
        bool firstPassVerified = Pipeline.VerifyState() >= GraphicsResult.Ok;
        ApplyPass(1);
        GraphicsResult result = Pipeline.VerifyState();
        _useDetailStage = firstPassVerified && result >= GraphicsResult.Ok;
        if (!_useDetailStage || !_detailEnabled)
        {
            DisconnectTexture(Textures[DetailTexture]);
            _useDetailStage = false;
            _detailEnabled = false;
            _passCount = 1;
            ApplyPass(0);
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context) => true;

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (_passCount == 1)
        {
            {
                using ScopedRenderState alphaTest = ScopedRenderState.SetAlphaTestEnable(Pipeline, false);
                ApplyPass(0);
                Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
            }
            Unapply(null);
            return true;
        }

        {
            using ScopedRenderState alphaTest = ScopedRenderState.SetAlphaTestEnable(Pipeline, true);
            using ScopedRenderState alphaReference = ScopedRenderState.SetAlphaReference(Pipeline, 254);
            using ScopedRenderState alphaFunction = ScopedRenderState.SetAlphaFunction(Pipeline, CompareFunction.Less);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);

            Pipeline.SetAlphaReference(1);
            Pipeline.SetAlphaFunction(CompareFunction.Greater);
            using ScopedRenderState zFunction = ScopedRenderState.SetZFunction(Pipeline, CompareFunction.LessEqual);
            ApplyPass(1);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        Unapply(null);
        return true;
    }

    private void ApplyPass(uint pass)
    {
        if (_passCount == 1)
        {
            Pipeline.SetMaterial(Material);
            SetStageTexture(0, Textures[DiffuseTexture]);
            SetStageStates(0, MaterialStates.StageModulate);
            SetStageStates(1, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderOpaque);
            return;
        }
        if (pass == 0)
        {
            Pipeline.SetMaterial(Material);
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
        }
        else if (pass == 1 && _useDetailStage)
        {
            SetStageStates(1, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderAlphaBlend);
            Pipeline.SetTextureTransformFlags(1, TextureTransformFlags.Disable);
        }
    }
}
