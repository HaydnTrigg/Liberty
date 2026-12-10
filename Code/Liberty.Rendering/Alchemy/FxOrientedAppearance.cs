using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class OrientedParticle : FxParticle<OrientedParticle>
{
    public FxOrientedAppearance Owner = null!;
}

internal sealed class FxOrientedAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0xCCCCCC), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Height = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    public readonly FxAnimatedTransform ParticleTransform = new();

    protected override uint FlagOf(uint key) => key switch
    {
        FxPropertyKeys.RectAppViewingAngleFade => FxAppearanceFlags.ViewingAngleFade,
        FxPropertyKeys.BasicAppUseCommonTexFrame => FxAppearanceFlags.UseCommonTexFrame,
        FxPropertyKeys.BasicAppFlipTexU => FxAppearanceFlags.FlipTexU,
        FxPropertyKeys.BasicAppFlipTexV => FxAppearanceFlags.FlipTexV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.RectAppScale => Scale,
        FxPropertyKeys.OrientedAppHeight => Height,
        FxPropertyKeys.OrientedAppWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.MeshAppParticleTransform ? ParticleTransform : base.GetTransform(key);
}

internal sealed class FxOrientedAppearance : FxPooledAppearance<OrientedParticle>
{
    private FxTextureInfo? texture;

    internal FxOrientedAppearanceProperties OrientedProperties => (FxOrientedAppearanceProperties)Properties;

    internal FxTextureInfo Texture => texture ??= new FxTextureInfo(renderer.Textures);

    internal override FxPool<OrientedParticle> Pool => renderer.OrientedPool;

    internal override int VertexCount => 4 * particleCount;

    internal override int IndexCount => 6 * particleCount;

    internal override FxNodeProperties CreateProperties() => new FxOrientedAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxOrientedAppearance());

    internal override FxPooledAppearance<OrientedParticle> OwnerOf(OrientedParticle particle) => particle.Owner;

    internal override void SetOwner(OrientedParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan) =>
        NewParticle(motion, particleAge, particleLifeSpan);

    internal override void Destroy()
    {
        base.Destroy();
        texture?.Release();
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = particles.Head != null ? OrientedProperties.LodCurve.Sample(parameter, intensity) : 0.0f;
        return BoundParticles(out sphere, particle =>
        {
            float t = particle.InverseLifeSpan * particle.Age;
            float scale = OrientedProperties.Scale.Sample(parameter, t) * lod;
            float height = OrientedProperties.Height.Sample(parameter, t);
            float width = OrientedProperties.Width.Sample(parameter, t);
            return (width > height ? width : height) * scale;
        }, lastFirst: false);
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, particles.Head != null);
        FxOrientedAppearanceProperties properties = OrientedProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTexFrame) != 0, properties.CommonTexFrame, parameter, age, seconds);
        ApplyFields(particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        renderer.statistics.OrientedFills++;
        if (particles.Head == null)
        {
            return;
        }
        FxDrawBatch batch = renderer.OrientedBatch;
        if (batch.Begin(D3D8Values.PrimitiveTriangleList, VertexCount, IndexCount))
        {
            FillGeometry(batch);
            if (batch.End() != 0)
            {
                renderer.statistics.Batches++;
                SetBatchState(OrientedProperties.Blend, Texture.Frame, renderer.Camera!.InverseTransform * world);
                batch.Draw();
            }
        }
    }

    private void FillGeometry(FxDrawBatch batch)
    {
        FxOrientedAppearanceProperties properties = OrientedProperties;
        FxTextureInfo texture = Texture;
        bool angleFade = (properties.Flags & FxAppearanceFlags.ViewingAngleFade) != 0;
        bool perParticleFrame = texture.FrameCount != 1 && (properties.Flags & FxAppearanceFlags.UseCommonTexFrame) == 0;

        Transform toLocal = default;
        Vector camera = default;
        if (angleFade)
        {
            toLocal = world.GeneralInverse(out _);
            camera = renderer.Camera!.Position;
        }
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, properties.Flags);
        int shownFrame = -1;
        float lod = properties.LodCurve.Sample(parameter, intensity);
        for (OrientedParticle? particle = particles.Head; particle != null; particle = particle.Next)
        {
            float t = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(parameter, t);
            float scale = properties.Scale.Sample(parameter, t) * lod;
            float height = properties.Height.Sample(parameter, t) * scale;
            float width = properties.Width.Sample(parameter, t) * scale;
            if (alpha == 0.0f || scale < 1.0e-11f)
            {
                continue;
            }
            Transform orientation;
            Vector position = particle.Motion.Position;
            if (!properties.ParticleTransform.IsIdentity)
            {
                orientation = properties.ParticleTransform.Sample(parameter, t);
                position = position + orientation.Translation;
            }
            else
            {
                orientation = Transform.Identity;
            }
            if (angleFade)
            {
                Vector normal = Vector.Cross(orientation.Orientation.GetI(), orientation.Orientation.GetJ());
                Vector toCamera = toLocal.RotateTranslate(camera) - position;
                float distance = FastMath.Length(toCamera);
                toCamera = distance <= 0.000001f ? new Vector(0.0f, 1.0f, 0.0f) : toCamera / distance;

                float edgeOn = (float)(1.0 - Math.Abs(Vector.Dot(normal, toCamera)));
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
                if (alpha == 0.0f)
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
                    texture.GetFrame((uint)frameNumber, ref frame);
                    FlipFrame(ref frame, properties.Flags);
                }
            }
            Vector across = orientation.Orientation.GetI() * width;
            Vector up = orientation.Orientation.GetJ() * height;
            Vector bottomLeft = position - across - up;
            Vector bottomRight = across + position - up;
            Vector topLeft = position - across + up;
            Vector topRight = across + position + up;

            ushort d = batch.AddVertex(topRight.X, topRight.Y, topRight.Z, color, frame.U1, frame.V0);
            ushort c = batch.AddVertex(topLeft.X, topLeft.Y, topLeft.Z, color, frame.U0, frame.V0);
            ushort b = batch.AddVertex(bottomRight.X, bottomRight.Y, bottomRight.Z, color, frame.U1, frame.V1);
            ushort a = batch.AddVertex(bottomLeft.X, bottomLeft.Y, bottomLeft.Z, color, frame.U0, frame.V1);
            batch.AddQuad(a, b, c, d);
        }
    }
}
