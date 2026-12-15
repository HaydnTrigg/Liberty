using System;
using Liberty.Engine.Components;
using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class PlanetWaterMaterial : StandardMaterial
{
    private IMaterialAnimation? _animation;

    public override string TypeName => "PlanetWaterMaterial";

    public override bool IsTranslucent => false;

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        if (Services.Animations is IMaterialAnimations animations)
        {
            _animation?.Release();
            _animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
        return base.Verify(maxPasses, maxDetailLevel);
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(AlphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        Span<float> transform = new float[16];
        if (_animation != null && _animation.GetTransform(transform))
        {
            Pipeline.SetTextureTransformFlags(0, TextureTransformFlags.Count2);
            Pipeline.SetTextureTransform(0, transform);
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (_animation != null)
        {
            Pipeline.SetTextureTransformFlags(0, TextureTransformFlags.Disable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        using ScopedRenderState zWriteEnable = ScopedRenderState.SetZWriteEnable(Pipeline, false);
        using ScopedRenderState zFunction = ScopedRenderState.SetZFunction(Pipeline, CompareFunction.LessEqual);
        return Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options) >= GraphicsResult.Ok;
    }

    public override void Dispose()
    {
        _animation?.Release();
        _animation = null;
        base.Dispose();
    }
}
