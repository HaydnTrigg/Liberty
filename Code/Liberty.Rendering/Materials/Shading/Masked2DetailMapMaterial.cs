using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class Masked2DetailMapMaterial : TwoPassDetailMapMaterial
{
    public override string TypeName => "Masked2DetailMapMaterial";

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        CurrentPassCount = 2;
        UpdateUseDetailMaps();
        VerifyTextures();
        UseDetailStage = true;
        ApplyPass(0);
        bool pass0Verified = Pipeline.VerifyState() >= GraphicsResult.Ok;
        ApplyPass(1);
        GraphicsResult result = Pipeline.VerifyState();
        bool pass1Verified = result >= GraphicsResult.Ok;
        UseDetailStage = pass0Verified && pass1Verified;
        if (!pass0Verified || !pass1Verified || !UseDetailMaps)
        {
            DisconnectTexture(Textures[Detail0Texture]);
            UseDetailStage = false;
            UseDetailMaps = false;
            CurrentPassCount = 1;
            ApplyPass(0);
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (CurrentPassCount == 1)
        {
            using ScopedRenderState alphaTest = ScopedRenderState.SetAlphaTestEnable(Pipeline, false);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        else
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
        if (CurrentPassCount == 1)
        {
            Pipeline.SetMaterial(Material);
            SetStageTexture(0, Textures[DiffuseTexture]);
            SetStageStates(0, MaterialStates.StageModulate);
            SetStageStates(1, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderOpaque);
            return;
        }
        switch (pass)
        {
            case 0:
                Pipeline.SetMaterial(Material);
                SetStageTexture(0, Textures[DiffuseTexture]);
                SetStageTexture(1, Textures[Detail0Texture]);
                SetStageStates(0, MaterialStates.StageModulate);
                SetStageStates(1, MaterialStates.StageDetail);
                SetStageStates(2, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderOpaque);
                Pipeline.SetTextureCoordinateIndex(1, 0);
                SetStageTileRate(1, TileRate0);
                break;
            case 1:
                SetStageStates(1, MaterialStates.StageDetail);
                SetStageStates(2, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderAlphaBlend);
                SetStageTexture(1, Textures[Detail1Texture]);
                Pipeline.SetTextureCoordinateIndex(1, 0);
                SetStageTileRate(1, TileRate1);
                break;
        }
    }
}
