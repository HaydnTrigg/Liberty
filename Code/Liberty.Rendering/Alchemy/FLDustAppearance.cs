using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class DustParticle : FxParticle<DustParticle>
{
    public FLDustAppearance Owner = null!;

    public Vector ViewPosition;
}

internal sealed class FLDustAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0xCCCCCC), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    protected override uint FlagOf(uint key) => key switch
    {
        FxPropertyKeys.BasicAppUseCommonTexFrame => FxAppearanceFlags.UseCommonTexFrame,
        FxPropertyKeys.BasicAppFlipTexU => FxAppearanceFlags.FlipTexU,
        FxPropertyKeys.BasicAppFlipTexV => FxAppearanceFlags.FlipTexV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key == FxPropertyKeys.BasicAppSize ? Size : base.GetRampSingleRamp(key);
}

internal sealed class FLDustAppearance : FxPooledAppearance<DustParticle>
{
    private const float StretchScale = 0.035f;
    private const float StretchLimit = 100.0f;

    private const float FullSpeed = 100.0f;
    private const float VanishSpeed = 1200.0f;

    private const float JoltStart = 20.0f;
    private const float JoltEnd = 35.0f;

    private FxTextureInfo? texture;
    private Transform viewWorld = Transform.Identity;
    private float frameSeconds = 0.05f;
    private Vector previousCamera;
    private float previousTravel;

    internal FLDustAppearanceProperties DustProperties => (FLDustAppearanceProperties)Properties;

    internal FxTextureInfo Texture => texture ??= new FxTextureInfo(renderer.Textures);

    internal override FxPool<DustParticle> Pool => renderer.DustPool;

    internal override int VertexCount => 4 * particleCount;

    internal override int IndexCount => 6 * particleCount;

    internal override FxNodeProperties CreateProperties() => new FLDustAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FLDustAppearance());

    internal override FxPooledAppearance<DustParticle> OwnerOf(DustParticle particle) => particle.Owner;

    internal override void SetOwner(DustParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        DustParticle? particle = NewParticle(motion, particleAge, particleLifeSpan);
        if (particle != null)
        {
            particle.ViewPosition = viewWorld.RotateTranslate(motion.Position);
        }
    }

    internal override void Destroy()
    {
        base.Destroy();
        texture?.Release();
    }

    private float ParticleRadius(DustParticle particle) => DustProperties.Size.Sample(parameter, particle.InverseLifeSpan * particle.Age);

    public override bool GetBoundingSphere(out FxSphere sphere) => BoundParticles(out sphere, ParticleRadius, lastFirst: false);

    public override void Update(float seconds)
    {
        frameSeconds = seconds;
        StartUpdate(seconds, particles.Head != null);
        FLDustAppearanceProperties properties = DustProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTexFrame) != 0, properties.CommonTexFrame, parameter, age, seconds);
        ApplyFields(particles.Head);
        AdvanceParticles(seconds);
    }

    private float TravelFade(float travel)
    {
        float speed = travel / frameSeconds;
        float fade;
        if (speed < FullSpeed)
        {
            float rest = (float)(1.0 - speed / FullSpeed);
            fade = (float)(1.0 - rest * rest);
        }
        else if (speed < VanishSpeed)
        {
            float over = (speed - FullSpeed) / (VanishSpeed - FullSpeed);
            fade = 1.0f - over * over;
        }
        else
        {
            fade = 0.0f;
        }
        float jolt = MathF.Abs(previousTravel - travel);
        if (jolt > JoltStart)
        {
            fade = jolt < JoltEnd ? (float)((1.0 - (jolt - JoltStart) / (JoltEnd - JoltStart)) * fade) : 0.0f;
        }
        return fade;
    }

    private void FillGeometry(FxDrawBatch batch, float fade)
    {
        FLDustAppearanceProperties properties = DustProperties;
        TextureFrame frame = Texture.Frame;
        FlipFrame(ref frame, properties.Flags);
        for (DustParticle? particle = particles.Head; particle != null; particle = particle.Next)
        {
            Vector position = viewWorld.RotateTranslate(particle.Motion.Position);
            if (!(position.Z > -1.0f) && !(particle.ViewPosition.Z > -1.0f))
            {
                float t = particle.InverseLifeSpan * particle.Age;
                float alpha = properties.Alpha.Sample(parameter, t) * fade;
                float halfSize = ParticleRadius(particle) * 0.5f;
                Vector motion = position - particle.ViewPosition;

                Vector along = Vector.Cross(Vector.Cross(position, motion), position);
                FxMath.FastNormalize(ref along);
                Vector velocity = motion * StretchScale / frameSeconds;
                float reach = Vector.Dot(velocity, along) * 0.5f;
                if (reach < 0.025)
                {
                    along = new Vector(0.0f, 1.0f, 0.0f);
                }
                if (reach > StretchLimit)
                {
                    reach = StretchLimit;
                }
                Vector extent = along * (reach + halfSize);
                Vector head = extent * 0.64999998f;
                Vector tail = extent * 1.5384616f;
                Vector side = new Vector(-along.Y, along.X, 0.0f) * halfSize;
                if (alpha > 0.0099999998f)
                {
                    uint color = properties.Color.SamplePacked(parameter, t) | FxMath.AlphaBits(alpha);

                    ushort d = batch.AddVertex(position.X - tail.X, position.Y - tail.Y, position.Z - tail.Z, color, frame.U1, frame.V0);
                    ushort c = batch.AddVertex(position.X + side.X, position.Y + side.Y, position.Z, color, frame.U1, frame.V1);
                    ushort b = batch.AddVertex(position.X - side.X, position.Y - side.Y, position.Z, color, frame.U0, frame.V0);
                    ushort a = batch.AddVertex(position.X + head.X, position.Y + head.Y, position.Z + head.Z, color, frame.U0, frame.V1);
                    batch.AddQuad(a, b, c, d);
                }
            }
            particle.ViewPosition = position;
        }
    }

    public override void Draw()
    {
        renderer.statistics.DustFills++;
        if (particles.Head == null)
        {
            return;
        }
        IFxCamera camera = renderer.Camera!;
        Transform view = camera.InverseTransform;
        viewWorld = view * world;

        Vector position = camera.Position;
        Vector travel = view.Orientation * (position - previousCamera);
        float travelLength = travel.Magnitude();
        float fade = TravelFade(travelLength);
        FxDrawBatch batch = renderer.DustBatch;
        if (batch.Begin(D3D8Values.PrimitiveTriangleList, VertexCount, IndexCount))
        {
            FillGeometry(batch, fade);
            if (batch.End() != 0)
            {
                renderer.statistics.Batches++;
                SetBatchState(DustProperties.Blend, Texture.Frame, Transform.Identity);
                batch.Draw();
            }
        }
        previousCamera = position;
        previousTravel = travelLength;
    }
}
