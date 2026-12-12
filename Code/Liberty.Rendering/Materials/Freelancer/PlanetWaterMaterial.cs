using System;
using Liberty.Engine.Components;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class PlanetWaterMaterial : StandardMaterial
{
    private IMaterialAnimation? _animation;

    public override string TypeName => "PlanetWaterMaterial";

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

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
            Pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount2);
            Pipeline.SetTextureTransform(0, transform);
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (_animation != null)
        {
            Pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        using ScopedRenderState zWriteEnable = new(Pipeline, RenderState.ZWriteEnable, 0);
        using ScopedRenderState zFunction = new(Pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
        return Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
    }

    public override void Dispose()
    {
        _animation?.Release();
        _animation = null;
        base.Dispose();
    }
}
