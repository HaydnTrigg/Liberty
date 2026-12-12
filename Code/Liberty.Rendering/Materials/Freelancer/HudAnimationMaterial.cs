using System;
using Liberty.Engine.Components;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class HudAnimationMaterial : StandardMaterial
{
    private IMaterialAnimation? _animation;

    private bool _animate;

    public override string TypeName => "HUDAnimMaterial";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    public override bool Update(float seconds)
    {
        base.Update(seconds);
        RefreshAnimation();
        return true;
    }

    public override bool Apply(MaterialContext? context)
    {
        if (!_animate)
        {
            return true;
        }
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
        if (!_animate)
        {
            return true;
        }
        if (_animation != null)
        {
            Pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (!_animate || (flags & MaterialRenderFlags.Prebound) == 0)
        {
            return true;
        }
        return Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
    }

    public override void Dispose()
    {
        _animation?.Release();
        _animation = null;
        base.Dispose();
    }

    private void RefreshAnimation()
    {
        if (Services.Library.GetGlobalOption(MaterialLibrary.HudAnimationOption, out uint enabled))
        {
            _animate = enabled >= 1;
        }
        if (Services.Animations is not IMaterialAnimations animations)
        {
            return;
        }
        if (!_animate)
        {
            _animation?.Release();
            _animation = null;
        }
        else if (_animation == null)
        {
            _animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
    }
}
