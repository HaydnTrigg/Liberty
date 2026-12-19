using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class Masked2DetailMapMaterial : TwoPassDetailMapMaterial
{
    public override string TypeName => "Masked2DetailMapMaterial";

    protected override bool VerifyStates()
    {
        CurrentPassCount = 2;
        UpdateUseDetailMaps();
        VerifyTextures();
        UseDetailStage = true;
        ApplyPass(0);
        bool pass0Verified = Pipeline.VerifyState();
        ApplyPass(1);
        bool result = Pipeline.VerifyState();
        bool pass1Verified = result;
        UseDetailStage = pass0Verified && pass1Verified;
        if (!pass0Verified || !pass1Verified || !UseDetailMaps)
        {
            DisconnectTexture(Textures[Detail0]);
            UseDetailStage = false;
            UseDetailMaps = false;
            CurrentPassCount = 1;
            ApplyPass(0);
            result = Pipeline.VerifyState();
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
            using ScopedState<bool> alphaTest = new(ref Pipeline.States.AlphaTestEnable, true);
            using ScopedState<uint> alphaReference = new(ref Pipeline.States.AlphaReference, 254);
            using ScopedState<CompareFunction> alphaFunction = new(ref Pipeline.States.AlphaFunction, CompareFunction.Less);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
            Pipeline.States.AlphaReference = 1;
            Pipeline.States.AlphaFunction = CompareFunction.Greater;
            using ScopedState<CompareFunction> zFunction = new(ref Pipeline.States.ZFunction, CompareFunction.LessEqual);
            ApplyPass(1);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        Unapply(null);
    }

    private void ApplyPass(uint pass)
    {
        if (CurrentPassCount == 1)
        {
            Pipeline.SetMaterial(Material);
            SetStageTexture(0, Textures[Diffuse]);
            MaterialStates.Modulate(ref Pipeline.Stage(0));
            MaterialStates.Disable(ref Pipeline.Stage(1));
            MaterialStates.Lit(ref Pipeline.States, false);
            return;
        }
        switch (pass)
        {
            case 0:
                Pipeline.SetMaterial(Material);
                SetStageTexture(0, Textures[Diffuse]);
                SetStageTexture(1, Textures[Detail0]);
                MaterialStates.Modulate(ref Pipeline.Stage(0));
                MaterialStates.Detail(ref Pipeline.Stage(1));
                MaterialStates.Disable(ref Pipeline.Stage(2));
                MaterialStates.Lit(ref Pipeline.States, false);
                Pipeline.Stage(1).TextureCoordinateIndex = 0;
                SetStageTileRate(1, TileRate0);
                break;
            case 1:
                MaterialStates.Detail(ref Pipeline.Stage(1));
                MaterialStates.Disable(ref Pipeline.Stage(2));
                MaterialStates.Lit(ref Pipeline.States, true);
                SetStageTexture(1, Textures[Detail1]);
                Pipeline.Stage(1).TextureCoordinateIndex = 0;
                SetStageTileRate(1, TileRate1);
                break;
        }
    }
}
