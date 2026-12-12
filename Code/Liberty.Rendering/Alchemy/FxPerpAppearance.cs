using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxPerpAppearance : FxPooledAppearance<PerpParticle>
{
    private FxTextureInfo? _texture;

    internal FxPerpAppearanceProperties PerpProperties => (FxPerpAppearanceProperties)Properties;

    internal FxTextureInfo Texture => _texture ??= new FxTextureInfo(_renderer.Textures);

    internal override FxPool<PerpParticle> Pool => _renderer.PerpPool;

    internal override int VertexCount => 4 * _particleCount;

    internal override int IndexCount => 6 * _particleCount;

    internal override FxNodeProperties CreateProperties() => new FxPerpAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxPerpAppearance());

    internal override FxPooledAppearance<PerpParticle> OwnerOf(PerpParticle particle) => particle.Owner;

    internal override void SetOwner(PerpParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        PerpParticle? particle = NewParticle(motion, particleAge, particleLifeSpan);
        if (particle != null)
        {
            particle.UpDirection = motion.Velocity.Equal(new Vector(1.0f, 0.0f, 0.0f), 0.001f) ? new Vector(0.0f, 0.0f, 1.0f) : new Vector(1.0f, 0.0f, 0.0f);
        }
    }

    internal override void Destroy()
    {
        base.Destroy();
        _texture?.Release();
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = _particles.Head != null ? PerpProperties.LodCurve.Sample(_parameter, _intensity) : 0.0f;
        return BoundParticles(out sphere, particle => PerpProperties.Size.Sample(_parameter, particle.InverseLifeSpan * particle.Age) * lod);
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, _particles.Head != null);
        FxPerpAppearanceProperties properties = PerpProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTextureFrame) != 0, properties.CommonTextureFrame, _parameter, _age, seconds);
        ApplyFields(_particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (_particles.Head != null)
        {
            DrawBatched(2);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        _renderer.PerpBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void SubmitBatch()
    {
        if (_renderer.PerpBatch.End() != 0)
        {
            SetBatchState(PerpProperties.Blend, Texture.Frame, _renderer.Camera!.InverseTransform * _world);
            _renderer.PerpBatch.Draw();
        }
    }

    internal override void AppendToBatch()
    {
        FxPerpAppearanceProperties properties = PerpProperties;
        FxDrawBatch batch = _renderer.PerpBatch;
        FxAppearanceFlags propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTextureFrame) == 0;
        bool angleFade = (propertyFlags & FxAppearanceFlags.ViewingAngleFade) != 0;

        Transform worldToAppearance = _world.GeneralInverse();
        TextureFrame frame = texture.Frame;
        int shownFrame = -1;
        FlipFrame(ref frame, propertyFlags);
        Vector camera = _renderer.Camera!.Position;
        float lod = properties.LodCurve.Sample(_parameter, _intensity);
        for (PerpParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(_parameter, ageFraction);
            float halfSize = properties.Size.Sample(_parameter, ageFraction) * lod * 0.5f;
            if (halfSize <= 0.000001f || alpha <= 0.000001f)
            {
                continue;
            }
            Vector direction = particle.Motion.Velocity;
            Vector previousUp = particle.UpDirection;
            float speed = FastMath.Length(direction);
            if (speed <= 0.000001f)
            {
                direction = new Vector(0.0f, 1.0f, 0.0f);
                if (new Vector(0.0f, 1.0f, 0.0f).Equal(previousUp, 0.0001f))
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
                Vector toCamera = worldToAppearance.RotateTranslate(camera) - position;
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
            uint color = properties.Color.SamplePacked(_parameter, ageFraction) | FxMath.AlphaBits(alpha);
            if (perParticleFrame)
            {
                int frameNumber = FxMath.FrameNumber(texture.FrameCount, properties.ParticleTextureFrame.Sample(_parameter, ageFraction));
                if (frameNumber != shownFrame)
                {
                    shownFrame = frameNumber;
                    texture.GetFrame((uint)frameNumber, ref frame);
                    FlipFrame(ref frame, properties.Flags);
                }
            }
            Vector across = Vector.Cross(previousUp, direction);
            FxMath.FastNormalize(ref across);
            Vector newUp = Vector.Cross(direction, across);
            particle.UpDirection = newUp;
            across = across * halfSize;
            newUp = newUp * halfSize;
            Vector sum = newUp + across;
            Vector difference = newUp - across;

            ushort corner3 = batch.AddVertex(position.X + difference.X, position.Y + difference.Y, position.Z + difference.Z, color, frame.U1, frame.V0);
            ushort corner2 = batch.AddVertex(position.X - sum.X, position.Y - sum.Y, position.Z - sum.Z, color, frame.U0, frame.V0);
            ushort corner1 = batch.AddVertex(sum.X + position.X, sum.Y + position.Y, sum.Z + position.Z, color, frame.U1, frame.V1);
            ushort corner0 = batch.AddVertex(position.X - difference.X, position.Y - difference.Y, position.Z - difference.Z, color, frame.U0, frame.V1);
            batch.AddQuad(corner0, corner1, corner2, corner3);
        }
    }
}
