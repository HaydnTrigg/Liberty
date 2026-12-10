using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class PerpParticle : FxParticle<PerpParticle>
{
    public FxPerpAppearance Owner = null!;

    public Vector Up;
}

internal sealed class FxPerpAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0xCCCCCC), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    protected override uint FlagOf(uint key) => key switch
    {
        FxPropertyKeys.RectAppViewingAngleFade => FxAppearanceFlags.ViewingAngleFade,
        FxPropertyKeys.BasicAppUseCommonTexFrame => FxAppearanceFlags.UseCommonTexFrame,
        FxPropertyKeys.BasicAppFlipTexU => FxAppearanceFlags.FlipTexU,
        FxPropertyKeys.BasicAppFlipTexV => FxAppearanceFlags.FlipTexV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key == FxPropertyKeys.BasicAppSize ? Size : base.GetRampSingleRamp(key);
}

internal sealed class FxPerpAppearance : FxPooledAppearance<PerpParticle>
{
    private FxTextureInfo? texture;

    internal FxPerpAppearanceProperties PerpProperties => (FxPerpAppearanceProperties)Properties;

    internal FxTextureInfo Texture => texture ??= new FxTextureInfo(renderer.Textures);

    internal override FxPool<PerpParticle> Pool => renderer.PerpPool;

    internal override int VertexCount => 4 * particleCount;

    internal override int IndexCount => 6 * particleCount;

    internal override FxNodeProperties CreateProperties() => new FxPerpAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxPerpAppearance());

    internal override FxPooledAppearance<PerpParticle> OwnerOf(PerpParticle particle) => particle.Owner;

    internal override void SetOwner(PerpParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        PerpParticle? particle = NewParticle(motion, particleAge, particleLifeSpan);
        if (particle != null)
        {
            particle.Up = motion.Velocity.Equal(new Vector(1.0f, 0.0f, 0.0f), 0.001f) ? new Vector(0.0f, 0.0f, 1.0f) : new Vector(1.0f, 0.0f, 0.0f);
        }
    }

    internal override void Destroy()
    {
        base.Destroy();
        texture?.Release();
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = particles.Head != null ? PerpProperties.LodCurve.Sample(parameter, intensity) : 0.0f;
        return BoundParticles(out sphere, particle => PerpProperties.Size.Sample(parameter, particle.InverseLifeSpan * particle.Age) * lod);
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, particles.Head != null);
        FxPerpAppearanceProperties properties = PerpProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTexFrame) != 0, properties.CommonTexFrame, parameter, age, seconds);
        ApplyFields(particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (particles.Head != null)
        {
            DrawBatched(2);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        renderer.PerpBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void SubmitBatch()
    {
        if (renderer.PerpBatch.End() != 0)
        {
            renderer.statistics.Batches++;
            SetBatchState(PerpProperties.Blend, Texture.Frame, renderer.Camera!.InverseTransform * world);
            renderer.PerpBatch.Draw();
        }
    }

    internal override void AppendToBatch()
    {
        renderer.statistics.PerpFills++;
        FxPerpAppearanceProperties properties = PerpProperties;
        FxDrawBatch batch = renderer.PerpBatch;
        uint propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTexFrame) == 0;
        bool angleFade = (propertyFlags & FxAppearanceFlags.ViewingAngleFade) != 0;

        Transform toLocal = world.GeneralInverse(out _);
        TextureFrame frame = texture.Frame;
        int shownFrame = -1;
        FlipFrame(ref frame, propertyFlags);
        Vector camera = renderer.Camera!.Position;
        float lod = properties.LodCurve.Sample(parameter, intensity);
        for (PerpParticle? particle = particles.Head; particle != null; particle = particle.Next)
        {
            float t = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(parameter, t);
            float half = properties.Size.Sample(parameter, t) * lod * 0.5f;
            if (half <= 0.000001f || alpha <= 0.000001f)
            {
                continue;
            }
            Vector direction = particle.Motion.Velocity;
            Vector up = particle.Up;
            float speed = FastMath.Length(direction);
            if (speed <= 0.000001f)
            {
                direction = new Vector(0.0f, 1.0f, 0.0f);
                if (new Vector(0.0f, 1.0f, 0.0f).Equal(up, 0.0001f))
                {
                    direction = new Vector(1.0f, 0.0f, 0.0f);
                }
            }
            else
            {
                direction = direction / speed;
            }
            Vector position = particle.Motion.Position;
            if (angleFade)
            {
                Vector toCamera = toLocal.RotateTranslate(camera) - position;
                float distance = FastMath.Length(toCamera);
                toCamera = distance <= 0.000001f ? new Vector(0.0f, 1.0f, 0.0f) : toCamera / distance;

                float edgeOn = (float)(1.0 - Math.Abs(Vector.Dot(direction, toCamera)));
                if (edgeOn > FxRectAppearance.FadeEnd)
                {
                    continue;
                }
                if (edgeOn > FxRectAppearance.FadeStart)
                {
                    float fade = (FxRectAppearance.FadeEnd - edgeOn) * FxRectAppearance.FadeScale;
                    alpha *= fade;
                    alpha *= fade;
                }
                if (alpha <= 0.000001f)
                {
                    continue;
                }
            }
            uint color = properties.Color.SamplePacked(parameter, t) | FxMath.AlphaBits(alpha);
            if (perParticleFrame)
            {
                int frameNumber = FxMath.FrameNumber(texture.FrameCount, properties.TexFrame.Sample(parameter, t));
                if (frameNumber != shownFrame)
                {
                    shownFrame = frameNumber;
                    texture.GetFrame((uint)frameNumber, ref frame);
                    FlipFrame(ref frame, properties.Flags);
                }
            }
            Vector across = Vector.Cross(up, direction);
            FxMath.FastNormalize(ref across);
            Vector newUp = Vector.Cross(direction, across);
            particle.Up = newUp;
            across = across * half;
            newUp = newUp * half;
            Vector sum = newUp + across;
            Vector difference = newUp - across;

            ushort d = batch.AddVertex(position.X + difference.X, position.Y + difference.Y, position.Z + difference.Z, color, frame.U1, frame.V0);
            ushort c = batch.AddVertex(position.X - sum.X, position.Y - sum.Y, position.Z - sum.Z, color, frame.U0, frame.V0);
            ushort b = batch.AddVertex(sum.X + position.X, sum.Y + position.Y, sum.Z + position.Z, color, frame.U1, frame.V1);
            ushort a = batch.AddVertex(position.X - difference.X, position.Y - difference.Y, position.Z - difference.Z, color, frame.U0, frame.V1);
            batch.AddQuad(a, b, c, d);
        }
    }
}
