using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials.Appearance;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ShadowMaterial : MaterialBase
{
    private readonly ShadowTexture _shadow = new();

    private uint _passCount;

    public override string TypeName => "ShadowMaterial";

    public override bool IsTranslucent => false;

    public override void Apply(MaterialContext? context)
    {
        _shadow.Initialize(Services.Textures);
        if (context?.Material != null)
        {
            _passCount = context.Material.PassCount;
            context.RequiredMaterial.Apply(context);
        }
    }

    public override void Unapply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            context.RequiredMaterial.Unapply(context);
        }
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        CompareFunction oldZFunction = Pipeline.States.ZFunction;
        uint stage = _passCount <= 1 ? 1u : 0u;
        Pipeline.SetTexture(stage, _shadow.Texture);
        if (stage == 1)
        {
            MaterialStates.ModulateCurrent(ref Pipeline.Stage(1));
        }
        Pipeline.Stage(stage).AddressU = TextureAddress.Clamp;
        Pipeline.Stage(stage).AddressV = TextureAddress.Clamp;
        Pipeline.Stage(stage).TextureCoordinateIndex = (uint)TextureCoordinateGeneration.CameraSpacePosition;
        Pipeline.Stage(stage).TextureTransformFlags = TextureTransformFlags.Count3 | TextureTransformFlags.Projected;

        if (context.Material != null)
        {
            context.RequiredMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        if (_passCount > 1)
        {
            Pipeline.States.Lighting = false;
            Pipeline.States.ZFunction = CompareFunction.LessEqual;
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }

        Pipeline.Stage(stage).TextureCoordinateIndex = stage;
        Pipeline.Stage(stage).TextureTransformFlags = TextureTransformFlags.Disable;
        Pipeline.States.ZFunction = oldZFunction;
        Pipeline.States.Lighting = true;
    }

    public override void Dispose()
    {
        _shadow.Release();
        base.Dispose();
    }
}
