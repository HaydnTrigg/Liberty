using System;
using Liberty.Engine.Components;
using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class HudAnimationMaterial : StandardMaterial
{
    private IMaterialAnimation? _animation;

    private bool _animate;

    public override string TypeName => "HUDAnimMaterial";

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
            Pipeline.SetTextureTransformFlags(0, TextureTransformFlags.Count2);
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
            Pipeline.SetTextureTransformFlags(0, TextureTransformFlags.Disable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (!_animate || !options.Prebound)
        {
            return true;
        }
        return Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options) >= GraphicsResult.Ok;
    }

    public override void Dispose()
    {
        _animation?.Release();
        _animation = null;
        base.Dispose();
    }

    private void RefreshAnimation()
    {
        if (Services.Library.GetGlobalOption(GlobalMaterialOption.HudAnimation, out uint enabled))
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
