using System;
using System.Numerics;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class PlanetWaterMaterial : StandardMaterial
{
    private MaterialAnimationInstance? _animation;

    public override string TypeName => "PlanetWaterMaterial";

    public override bool IsTranslucent => false;

    protected override bool VerifyStates()
    {
        if (Services.Animations is MaterialAnimation animations)
        {
            _animation?.Dispose();
            _animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
        return base.VerifyStates();
    }

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        MaterialStates.Lit(ref Pipeline.States, AlphaBlend);
        if (_animation != null && _animation.TryGetTransform(out Matrix4x4 transform))
        {
            Pipeline.Stage(0).TextureTransformFlags = TextureTransformFlags.Count2;
            Pipeline.SetTextureTransform(0, transform);
        }
    }

    public override void Unapply(MaterialContext? context)
    {
        if (_animation != null)
        {
            Pipeline.Stage(0).TextureTransformFlags = TextureTransformFlags.Disable;
        }
        base.Unapply(context);
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        using ScopedState<bool> zWriteEnable = new(ref Pipeline.States.ZWriteEnable, false);
        using ScopedState<CompareFunction> zFunction = new(ref Pipeline.States.ZFunction, CompareFunction.LessEqual);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }

    public override void Dispose()
    {
        _animation?.Dispose();
        _animation = null;
        base.Dispose();
    }
}
