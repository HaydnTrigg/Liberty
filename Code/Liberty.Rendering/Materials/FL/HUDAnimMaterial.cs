using System;
using Liberty.Engine.Components;
using Liberty.Graphics;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials.FL;

public sealed class HUDAnimMaterial : StandardMaterial
{
    private IMaterialAnimation? animation;

    private bool animate;

    public override string TypeName => "HUDAnimMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    public override bool Update(float seconds)
    {
        base.Update(seconds);
        RefreshAnimation();
        return true;
    }

    public override bool Apply(MaterialContext? context)
    {
        if (!animate)
        {
            return true;
        }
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
        if (!animate)
        {
            return true;
        }
        if (animation != null)
        {
            pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (!animate || (flags & MaterialRenderFlags.Prebound) == 0)
        {
            return true;
        }
        return Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
    }

    public override void Dispose()
    {
        animation?.Release();
        animation = null;
        base.Dispose();
    }

    private void RefreshAnimation()
    {
        if (services.Library.GetGlobalOption(MaterialLibrary.HudAnimationOption, out uint enabled))
        {
            animate = enabled >= 1;
        }
        if (services.Animations is not IMaterialAnimations animations)
        {
            return;
        }
        if (!animate)
        {
            animation?.Release();
            animation = null;
        }
        else if (animation == null)
        {
            animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
    }
}
