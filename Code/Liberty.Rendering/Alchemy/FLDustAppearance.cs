using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class FLDustAppearance : FxPooledAppearance<DustParticle>
{
    private const float StretchScale = 0.035f;

    private const float StretchLimit = 100.0f;

    private const float FullSpeed = 100.0f;

    private const float VanishSpeed = 1200.0f;

    private const float JoltStart = 20.0f;

    private const float JoltEnd = 35.0f;

    private FxTextureInfo? _texture;
    private Transform _viewWorld = Transform.Identity;
    private float _frameSeconds = 0.05f;
    private Vector _previousCamera;
    private float _previousTravel;

    internal FLDustAppearanceProperties DustProperties => (FLDustAppearanceProperties)Properties;

    internal FxTextureInfo Texture => _texture ??= new FxTextureInfo(_renderer.Textures);

    internal override FxPool<DustParticle> Pool => _renderer.DustPool;

    internal override int VertexCount => 4 * _particleCount;

    internal override int IndexCount => 6 * _particleCount;

    internal override FxNodeProperties CreateProperties() => new FLDustAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FLDustAppearance());

    internal override FxPooledAppearance<DustParticle> OwnerOf(DustParticle particle) => particle.Owner;

    internal override void SetOwner(DustParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        DustParticle? particle = NewParticle(motion, particleAge, particleLifeSpan);
        if (particle != null)
        {
            particle.ViewPosition = _viewWorld.RotateTranslate(motion.Position);
        }
    }

    internal override void Destroy()
    {
        base.Destroy();
        _texture?.Release();
    }

    private float ParticleRadius(DustParticle particle) => DustProperties.Size.Sample(_parameter, particle.InverseLifeSpan * particle.Age);

    public override bool GetBoundingSphere(out FxSphere sphere) => BoundParticles(out sphere, ParticleRadius, lastFirst: false);

    public override void Update(float seconds)
    {
        _frameSeconds = seconds;
        StartUpdate(seconds, _particles.Head != null);
        FLDustAppearanceProperties properties = DustProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTextureFrame) != 0, properties.CommonTextureFrame, _parameter, _age, seconds);
        ApplyFields(_particles.Head);
        AdvanceParticles(seconds);
    }

    private float TravelFade(float travel)
    {
        float speed = travel / _frameSeconds;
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
        float jolt = MathF.Abs(_previousTravel - travel);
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
        for (DustParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            Vector position = _viewWorld.RotateTranslate(particle.Motion.Position);
            if (!(position.Z > -1.0f) && !(particle.ViewPosition.Z > -1.0f))
            {
                float ageFraction = particle.InverseLifeSpan * particle.Age;
                float alpha = properties.Alpha.Sample(_parameter, ageFraction) * fade;
                float halfSize = ParticleRadius(particle) * 0.5f;
                Vector motion = position - particle.ViewPosition;
                Vector screenDirection = Vector.Cross(Vector.Cross(position, motion), position);
                FxMath.FastNormalize(ref screenDirection);
                Vector velocity = motion * StretchScale / _frameSeconds;
                float reach = Vector.Dot(velocity, screenDirection) * 0.5f;
                if (reach < 0.025)
                {
                    screenDirection = new Vector(0.0f, 1.0f, 0.0f);
                }
                if (reach > StretchLimit)
                {
                    reach = StretchLimit;
                }
                Vector extent = screenDirection * (reach + halfSize);
                Vector head = extent * 0.64999998f;
                Vector tail = extent * 1.5384616f;
                Vector side = new Vector(-screenDirection.Y, screenDirection.X, 0.0f) * halfSize;
                if (alpha > 0.0099999998f)
                {
                    uint color = properties.Color.SamplePacked(_parameter, ageFraction) | FxMath.AlphaBits(alpha);
                    ushort corner3 = batch.AddVertex(position.X - tail.X, position.Y - tail.Y, position.Z - tail.Z, color, frame.U1, frame.V0);
                    ushort corner2 = batch.AddVertex(position.X + side.X, position.Y + side.Y, position.Z, color, frame.U1, frame.V1);
                    ushort corner1 = batch.AddVertex(position.X - side.X, position.Y - side.Y, position.Z, color, frame.U0, frame.V0);
                    ushort corner0 = batch.AddVertex(position.X + head.X, position.Y + head.Y, position.Z + head.Z, color, frame.U0, frame.V1);
                    batch.AddQuad(corner0, corner1, corner2, corner3);
                }
            }
            particle.ViewPosition = position;
        }
    }

    public override void Draw()
    {
        if (_particles.Head == null)
        {
            return;
        }
        IFxCamera camera = _renderer.Camera!;
        Transform view = camera.InverseTransform;
        _viewWorld = view * _world;
        Vector position = camera.Position;
        Vector travel = view.Orientation * (position - _previousCamera);
        float travelLength = travel.Magnitude();
        float fade = TravelFade(travelLength);
        FxDrawBatch batch = _renderer.DustBatch;
        if (batch.Begin(D3D8Values.PrimitiveTriangleList, VertexCount, IndexCount))
        {
            FillGeometry(batch, fade);
            if (batch.End() != 0)
            {
                SetBatchState(DustProperties.Blend, Texture.Frame, Transform.Identity);
                batch.Draw();
            }
        }
        _previousCamera = position;
        _previousTravel = travelLength;
    }
}
