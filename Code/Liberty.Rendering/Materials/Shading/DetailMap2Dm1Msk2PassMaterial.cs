using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class DetailMap2Dm1Msk2PassMaterial() : DetailMapMaterialBase("Dm1")
{
    private uint _passCount = 2;

    private bool _detailEnabled = true;

    private bool _useDetailStage = true;

    public override string TypeName => "DetailMap2Dm1Msk2PassMaterial";

    public override uint PassCount => _passCount;

    public override bool IsTranslucent => false;

    protected override bool VerifyStates()
    {
        _passCount = 2;
        _detailEnabled = Services.Library.DetailTexture;
        VerifyTextures();
        _useDetailStage = true;
        ApplyPass(0);
        bool firstPassVerified = Pipeline.VerifyState();
        ApplyPass(1);
        bool result = Pipeline.VerifyState();
        _useDetailStage = firstPassVerified && result;
        if (!_useDetailStage || !_detailEnabled)
        {
            DisconnectTexture(Textures[Detail]);
            _useDetailStage = false;
            _detailEnabled = false;
            _passCount = 1;
            ApplyPass(0);
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result;
    }

    public override void Apply(MaterialContext? context)
    {
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (_passCount == 1)
        {
            {
                using ScopedState<bool> alphaTest = new(ref Pipeline.States.AlphaTestEnable, false);
                ApplyPass(0);
                Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
            }
            Unapply(null);
            return;
        }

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
        if (_passCount == 1)
        {
            Pipeline.SetMaterial(Material);
            SetStageTexture(0, Textures[Diffuse]);
            MaterialStates.Modulate(ref Pipeline.Stage(0));
            MaterialStates.Disable(ref Pipeline.Stage(1));
            MaterialStates.Lit(ref Pipeline.States, false);
            return;
        }
        if (pass == 0)
        {
            Pipeline.SetMaterial(Material);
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
        else if (pass == 1 && _useDetailStage)
        {
            MaterialStates.Disable(ref Pipeline.Stage(1));
            MaterialStates.Lit(ref Pipeline.States, true);
            Pipeline.Stage(1).TextureTransformFlags = TextureTransformFlags.Disable;
        }
    }
}
