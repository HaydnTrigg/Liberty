using System;
using Liberty.Engine.Components;
using Liberty.Graphics;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials.FL;

public sealed class PlanetWaterMaterial : StandardMaterial
{
    private IMaterialAnimation? animation;

    public override string TypeName => "PlanetWaterMaterial";

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        if (services.Animations is IMaterialAnimations animations)
        {
            animation?.Release();
            animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
        return base.Verify(maxPasses, maxDetailLevel);
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(alphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        Span<float> transform = new float[16];
        if (animation != null && animation.GetTransform(transform))
        {
            pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount2);
            pipeline.SetTextureTransform(0, transform);
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (animation != null)
        {
            pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        using ScopedRenderState zWriteEnable = new(pipeline, RenderState.ZWriteEnable, 0);
        using ScopedRenderState zFunction = new(pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
        return Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
    }

    public override void Dispose()
    {
        animation?.Release();
        animation = null;
        base.Dispose();
    }
}
