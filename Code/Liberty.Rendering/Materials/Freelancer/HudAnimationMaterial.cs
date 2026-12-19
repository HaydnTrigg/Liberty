using System;
using System.Numerics;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class HudAnimationMaterial : StandardMaterial
{
    private MaterialAnimationInstance? _animation;

    private bool _animate;

    public override string TypeName => "HUDAnimMaterial";

    public override void Update(float seconds)
    {
        base.Update(seconds);
        RefreshAnimation();
    }

    public override void Apply(MaterialContext? context)
    {
        if (!_animate)
        {
            return;
        }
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
        if (!_animate)
        {
            return;
        }
        if (_animation != null)
        {
            Pipeline.Stage(0).TextureTransformFlags = TextureTransformFlags.Disable;
        }
        base.Unapply(context);
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (!_animate || !options.Prebound)
        {
            return;
        }
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }

    public override void Dispose()
    {
        _animation?.Dispose();
        _animation = null;
        base.Dispose();
    }

    private void RefreshAnimation()
    {
        _animate = Services.Library.HudAnimation;
        if (Services.Animations is not MaterialAnimation animations)
        {
            return;
        }
        if (!_animate)
        {
            _animation?.Dispose();
            _animation = null;
        }
        else if (_animation == null)
        {
            _animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
    }
}
