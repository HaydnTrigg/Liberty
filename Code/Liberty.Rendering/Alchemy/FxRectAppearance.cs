using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxRectAppearance : FxPooledAppearance<RectParticle>
{
    internal const float FadeStart = 0.86602539f;

    internal const float FadeEnd = 0.98480773f;

    internal const float FadeScale = 8.4187593f;

    private const float BlurTime = 0.03333f;

    private FxTextureInfo? _texture;

    internal FxRectAppearanceProperties RectProperties => (FxRectAppearanceProperties)Properties;

    internal FxTextureInfo Texture => _texture ??= new FxTextureInfo(_renderer.Textures);

    internal override FxPool<RectParticle> Pool => _renderer.RectPool;

    internal override int VertexCount => 4 * _particleCount;

    internal override int IndexCount => 6 * _particleCount;

    internal override FxNodeProperties CreateProperties() => new FxRectAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxRectAppearance());

    internal override FxPooledAppearance<RectParticle> OwnerOf(RectParticle particle) => particle.Owner;

    internal override void SetOwner(RectParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan) =>
        NewParticle(motion, particleAge, particleLifeSpan);

    internal override void Destroy()
    {
        base.Destroy();
        _texture?.Release();
    }

    private float ParticleSize(float ageFraction)
    {
        float length = RectProperties.Length.Sample(_parameter, ageFraction);
        float width = RectProperties.Width.Sample(_parameter, ageFraction);
        return length > width ? length : width;
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = _particles.Head != null ? RectProperties.LodCurve.Sample(_parameter, _intensity) : 0.0f;
        return BoundParticles(out sphere, particle =>
        {
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float size = ParticleSize(ageFraction);
            return size * (RectProperties.Scale.Sample(_parameter, ageFraction) * lod);
        });
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, _particles.Head != null);
        FxRectAppearanceProperties properties = RectProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTextureFrame) != 0, properties.CommonTextureFrame, _parameter, _age, seconds);
        ApplyFields(_particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (_particles.Head != null)
        {
            DrawBatched(1);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        _renderer.RectBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void SubmitBatch()
    {
        if (_renderer.RectBatch.End() != 0)
        {
            SetBatchState(RectProperties.Blend, Texture.Frame, _renderer.Camera!.InverseTransform * _world);
            _renderer.RectBatch.Draw();
        }
    }

    internal override void AppendToBatch()
    {
        FxRectAppearanceProperties properties = RectProperties;
        FxDrawBatch batch = _renderer.RectBatch;
        FxAppearanceFlags propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTextureFrame) == 0;
        bool motionBlur = (propertyFlags & FxAppearanceFlags.MotionBlur) != 0;
        bool centered = (propertyFlags & FxAppearanceFlags.CenterOnPosition) != 0;
        bool angleFade = (propertyFlags & FxAppearanceFlags.ViewingAngleFade) != 0;

        Transform worldToAppearance = _world.GeneralInverse();
        int shownFrame = -1;
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, propertyFlags);
        Vector camera = worldToAppearance.RotateTranslate(_renderer.Camera!.Position);
        float lod = properties.LodCurve.Sample(_parameter, _intensity);
        for (RectParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(_parameter, ageFraction);
            float scale = properties.Scale.Sample(_parameter, ageFraction) * lod;
            float length = properties.Length.Sample(_parameter, ageFraction) * scale;
            float halfWidth = properties.Width.Sample(_parameter, ageFraction) * scale * 0.5f;
            if (length <= 0.000001f || halfWidth <= 0.000001f || alpha <= 0.0001f)
            {
                continue;
            }
            Vector position = particle.Motion.Position;
            Vector direction = particle.Motion.Velocity;
            float speed = FastMath.Length(direction);
            direction = speed <= 0.000001f ? new Vector(0.0f, 1.0f, 0.0f) : direction / speed;
            Vector toEye = position - camera;
            if (angleFade)
            {
                float eyeDistance = FastMath.Length(toEye);
                toEye = eyeDistance <= 0.000001f ? new Vector(0.0f, 1.0f, 0.0f) : toEye / eyeDistance;
                float alignment = Math.Abs(Vector.Dot(toEye, direction));
                if (alignment > FadeEnd)
                {
                    continue;
                }
                if (alignment > FadeStart)
                {
                    float fade = (FadeEnd - alignment) * FadeScale;
                    alpha *= fade;
                    alpha *= fade;
                }
                if (alpha <= 0.0001f)
                {
                    continue;
                }
            }
            uint color = FxMath.AlphaBits(alpha) | properties.Color.SamplePacked(_parameter, ageFraction);
            if (perParticleFrame)
            {
                int frameNumber = FxMath.FrameNumber(texture.FrameCount, properties.ParticleTextureFrame.Sample(_parameter, ageFraction));
                if (frameNumber != shownFrame)
                {
                    shownFrame = frameNumber;
                    texture.GetFrame((uint)shownFrame, ref frame);
                    FlipFrame(ref frame, properties.Flags);
                }
            }
            float reach = motionBlur ? speed * BlurTime + length : length;
            Vector start;
            Vector tip;
            if (centered)
            {
                Vector offset = direction * (reach * 0.5f);
                start = position - offset;
                tip = offset + position;
            }
            else
            {
                start = position;
                tip = direction * reach + position;
            }

            Vector side = Vector.Cross(direction, toEye);
            float sideLength = FastMath.Length(side);
            if (sideLength <= 0.000001f)
            {
                continue;
            }
            side = side * (halfWidth / sideLength);

            ushort corner3 = batch.AddVertex(tip.X - side.X, tip.Y - side.Y, tip.Z - side.Z, color, frame.U1, frame.V0);
            ushort corner2 = batch.AddVertex(side.X + tip.X, side.Y + tip.Y, side.Z + tip.Z, color, frame.U0, frame.V0);
            ushort corner1 = batch.AddVertex(start.X - side.X, start.Y - side.Y, start.Z - side.Z, color, frame.U1, frame.V1);
            ushort corner0 = batch.AddVertex(start.X + side.X, start.Y + side.Y, start.Z + side.Z, color, frame.U0, frame.V1);
            batch.AddQuad(corner0, corner1, corner2, corner3);
        }
    }
}
