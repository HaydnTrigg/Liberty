using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class IllumDetailMapMaterial : TwoPassDetailMapMaterial
{
    public override string TypeName => "IllumDetailMapMaterial";

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        GraphicsResult result = GraphicsResult.Ok;
        CurrentPassCount = 2;
        UpdateUseDetailMaps();
        VerifyTextures();
        bool pass0Verified = false;
        bool pass1Verified = false;
        UseDetailStage = true;
        if (UseDetailMaps)
        {
            ApplyPass(0);
            pass0Verified = Pipeline.VerifyState() >= GraphicsResult.Ok;
            ApplyPass(1);
            pass1Verified = Pipeline.VerifyState() >= GraphicsResult.Ok;
        }
        UseDetailStage = pass0Verified && pass1Verified;
        if (!pass0Verified || !pass1Verified || !UseDetailMaps)
        {
            CurrentPassCount = 1;
            UseDetailStage = pass0Verified;
            if (!pass0Verified || !UseDetailMaps)
            {
                DisconnectTexture(Textures[Detail0Texture]);
                UseDetailStage = false;
                UseDetailMaps = false;
                ApplyPass(0);
                result = Pipeline.VerifyState();
            }
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (CurrentPassCount == 1)
        {
            using ScopedRenderState alphaTest = new(Pipeline, RenderState.AlphaTestEnable, 0);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        else
        {
            using ScopedRenderState alphaTest = new(Pipeline, RenderState.AlphaTestEnable, 0);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
            Pipeline.SetRenderState(RenderState.AlphaTestEnable, 1);
            using ScopedRenderState alphaReference = new(Pipeline, RenderState.AlphaReference, 1);
            using ScopedRenderState alphaFunction = new(Pipeline, RenderState.AlphaFunction, D3D8Values.CompareGreater);
            using ScopedRenderState zFunction = new(Pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
            using ScopedRenderState zWrite = new(Pipeline, RenderState.ZWriteEnable, 0);
            ApplyPass(1);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        Unapply(null);
        return true;
    }

    private void ApplyPass(uint pass)
    {
        switch (pass)
        {
            case 0:
            {
                Pipeline.SetMaterial(Material);
                SetStageTexture(0, Textures[DiffuseTexture]);
                SetStageStates(0, MaterialStates.StageModulate);
                uint nextStage = 1;
                if (UseDetailStage)
                {
                    SetStageTexture(1, Textures[Detail0Texture]);
                    SetStageStates(1, MaterialStates.StageDetail);
                    Pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 0);
                    SetStageTileRate(1, TileRate0);
                    nextStage = 2;
                }
                SetStageStates(nextStage, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderOpaque);
                break;
            }
            case 1:
                SetStageStates(0, MaterialStates.StageSelectTexture);
                SetStageStates(1, MaterialStates.StageDetail);
                SetStageStates(2, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderUnlitAlphaBlend);
                SetStageTexture(1, Textures[Detail1Texture]);
                SetStageTileRate(1, TileRate1);
                break;
        }
    }
}
