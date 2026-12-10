using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class RectParticle : FxParticle<RectParticle>
{
    public FxRectAppearance Owner = null!;
}

internal sealed class FxRectAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0xCCCCCC), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Length = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    protected override uint FlagOf(uint key) => key switch
    {
        FxPropertyKeys.RectAppCenterOnPos => FxAppearanceFlags.CenterOnPos,
        FxPropertyKeys.BasicAppMotionBlur => FxAppearanceFlags.MotionBlur,
        FxPropertyKeys.RectAppViewingAngleFade => FxAppearanceFlags.ViewingAngleFade,
        FxPropertyKeys.BasicAppUseCommonTexFrame => FxAppearanceFlags.UseCommonTexFrame,
        FxPropertyKeys.BasicAppFlipTexU => FxAppearanceFlags.FlipTexU,
        FxPropertyKeys.BasicAppFlipTexV => FxAppearanceFlags.FlipTexV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.RectAppScale => Scale,
        FxPropertyKeys.RectAppLength => Length,
        FxPropertyKeys.RectAppWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };
}

internal sealed class FxRectAppearance : FxPooledAppearance<RectParticle>
{
    internal const float FadeStart = 0.86602539f;

    internal const float FadeEnd = 0.98480773f;

    internal const float FadeScale = 8.4187593f;

    private const float BlurTime = 0.03333f;

    private FxTextureInfo? texture;

    internal FxRectAppearanceProperties RectProperties => (FxRectAppearanceProperties)Properties;

    internal FxTextureInfo Texture => texture ??= new FxTextureInfo(renderer.Textures);

    internal override FxPool<RectParticle> Pool => renderer.RectPool;

    internal override int VertexCount => 4 * particleCount;

    internal override int IndexCount => 6 * particleCount;

    internal override FxNodeProperties CreateProperties() => new FxRectAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxRectAppearance());

    internal override FxPooledAppearance<RectParticle> OwnerOf(RectParticle particle) => particle.Owner;

    internal override void SetOwner(RectParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan) =>
        NewParticle(motion, particleAge, particleLifeSpan);

    internal override void Destroy()
    {
        base.Destroy();
        texture?.Release();
    }

    private float ParticleSize(float t)
    {
        float length = RectProperties.Length.Sample(parameter, t);
        float width = RectProperties.Width.Sample(parameter, t);
        return length > width ? length : width;
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = particles.Head != null ? RectProperties.LodCurve.Sample(parameter, intensity) : 0.0f;
        return BoundParticles(out sphere, particle =>
        {
            float t = particle.InverseLifeSpan * particle.Age;
            float size = ParticleSize(t);
            return size * (RectProperties.Scale.Sample(parameter, t) * lod);
        });
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, particles.Head != null);
        FxRectAppearanceProperties properties = RectProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTexFrame) != 0, properties.CommonTexFrame, parameter, age, seconds);
        ApplyFields(particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (particles.Head != null)
        {
            DrawBatched(1);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        renderer.RectBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void SubmitBatch()
    {
        if (renderer.RectBatch.End() != 0)
        {
            renderer.statistics.Batches++;
            SetBatchState(RectProperties.Blend, Texture.Frame, renderer.Camera!.InverseTransform * world);
            renderer.RectBatch.Draw();
        }
    }

    internal override void AppendToBatch()
    {
        renderer.statistics.RectFills++;
        FxRectAppearanceProperties properties = RectProperties;
        FxDrawBatch batch = renderer.RectBatch;
        uint propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTexFrame) == 0;
        bool motionBlur = (propertyFlags & FxAppearanceFlags.MotionBlur) != 0;
        bool centred = (propertyFlags & FxAppearanceFlags.CenterOnPos) != 0;
        bool angleFade = (propertyFlags & FxAppearanceFlags.ViewingAngleFade) != 0;

        Transform toLocal = world.GeneralInverse(out _);
        int shownFrame = -1;
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, propertyFlags);
        Vector camera = toLocal.RotateTranslate(renderer.Camera!.Position);
        float lod = properties.LodCurve.Sample(parameter, intensity);
        for (RectParticle? particle = particles.Head; particle != null; particle = particle.Next)
        {
            float t = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(parameter, t);
            float scale = properties.Scale.Sample(parameter, t) * lod;
            float length = properties.Length.Sample(parameter, t) * scale;
            float halfWidth = properties.Width.Sample(parameter, t) * scale * 0.5f;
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
            uint color = FxMath.AlphaBits(alpha) | properties.Color.SamplePacked(parameter, t);
            if (perParticleFrame)
            {
                int frameNumber = FxMath.FrameNumber(texture.FrameCount, properties.TexFrame.Sample(parameter, t));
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
            if (centred)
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

            ushort d = batch.AddVertex(tip.X - side.X, tip.Y - side.Y, tip.Z - side.Z, color, frame.U1, frame.V0);
            ushort c = batch.AddVertex(side.X + tip.X, side.Y + tip.Y, side.Z + tip.Z, color, frame.U0, frame.V0);
            ushort b = batch.AddVertex(start.X - side.X, start.Y - side.Y, start.Z - side.Z, color, frame.U1, frame.V1);
            ushort a = batch.AddVertex(start.X + side.X, start.Y + side.Y, start.Z + side.Z, color, frame.U0, frame.V1);
            batch.AddQuad(a, b, c, d);
        }
    }
}
