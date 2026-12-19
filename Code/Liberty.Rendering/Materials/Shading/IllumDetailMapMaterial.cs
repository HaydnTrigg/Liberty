using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class IllumDetailMapMaterial : TwoPassDetailMapMaterial
{
    public override string TypeName => "IllumDetailMapMaterial";

    protected override bool VerifyStates()
    {
        bool result = true;
        CurrentPassCount = 2;
        UpdateUseDetailMaps();
        VerifyTextures();
        bool pass0Verified = false;
        bool pass1Verified = false;
        UseDetailStage = true;
        if (UseDetailMaps)
        {
            ApplyPass(0);
            pass0Verified = Pipeline.VerifyState();
            ApplyPass(1);
            pass1Verified = Pipeline.VerifyState();
        }
        UseDetailStage = pass0Verified && pass1Verified;
        if (!pass0Verified || !pass1Verified || !UseDetailMaps)
        {
            CurrentPassCount = 1;
            UseDetailStage = pass0Verified;
            if (!pass0Verified || !UseDetailMaps)
            {
                DisconnectTexture(Textures[Detail0]);
                UseDetailStage = false;
                UseDetailMaps = false;
                ApplyPass(0);
                result = Pipeline.VerifyState();
            }
        }
        Unapply(null);
        return result;
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (CurrentPassCount == 1)
        {
            using ScopedState<bool> alphaTest = new(ref Pipeline.States.AlphaTestEnable, false);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        else
        {
            using ScopedState<bool> alphaTest = new(ref Pipeline.States.AlphaTestEnable, false);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
            Pipeline.States.AlphaTestEnable = true;
            using ScopedState<uint> alphaReference = new(ref Pipeline.States.AlphaReference, 1);
            using ScopedState<CompareFunction> alphaFunction = new(ref Pipeline.States.AlphaFunction, CompareFunction.Greater);
            using ScopedState<CompareFunction> zFunction = new(ref Pipeline.States.ZFunction, CompareFunction.LessEqual);
            using ScopedState<bool> zWrite = new(ref Pipeline.States.ZWriteEnable, false);
            ApplyPass(1);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        Unapply(null);
    }

    private void ApplyPass(uint pass)
    {
        switch (pass)
        {
            case 0:
            {
                Pipeline.SetMaterial(Material);
                SetStageTexture(0, Textures[Diffuse]);
                MaterialStates.Modulate(ref Pipeline.Stage(0));
                uint nextStage = 1;
                if (UseDetailStage)
                {
                    SetStageTexture(1, Textures[Detail0]);
                    MaterialStates.Detail(ref Pipeline.Stage(1));
                    Pipeline.Stage(1).TextureCoordinateIndex = 0;
                    SetStageTileRate(1, TileRate0);
                    nextStage = 2;
                }
                MaterialStates.Disable(ref Pipeline.Stage(nextStage));
                MaterialStates.Lit(ref Pipeline.States, false);
                break;
            }
            case 1:
                MaterialStates.SelectTexture(ref Pipeline.Stage(0));
                MaterialStates.Detail(ref Pipeline.Stage(1));
                MaterialStates.Disable(ref Pipeline.Stage(2));
                MaterialStates.Unlit(ref Pipeline.States, true);
                SetStageTexture(1, Textures[Detail1]);
                SetStageTileRate(1, TileRate1);
                break;
        }
    }
}
