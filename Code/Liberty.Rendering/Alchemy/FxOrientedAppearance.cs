using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxOrientedAppearance : FxPooledAppearance<OrientedParticle>
{
    private FxTextureInfo? _texture;

    internal FxOrientedAppearanceProperties OrientedProperties => (FxOrientedAppearanceProperties)Properties;

    internal FxTextureInfo Texture => _texture ??= new FxTextureInfo(_renderer.Textures);

    internal override FxPool<OrientedParticle> Pool => _renderer.OrientedPool;

    internal override int VertexCount => 4 * _particleCount;

    internal override int IndexCount => 6 * _particleCount;

    internal override FxNodeProperties CreateProperties() => new FxOrientedAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxOrientedAppearance());

    internal override FxPooledAppearance<OrientedParticle> OwnerOf(OrientedParticle particle) => particle.Owner;

    internal override void SetOwner(OrientedParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan) =>
        NewParticle(motion, particleAge, particleLifeSpan);

    internal override void Destroy()
    {
        base.Destroy();
        _texture?.Release();
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = _particles.Head != null ? OrientedProperties.LodCurve.Sample(_parameter, _intensity) : 0.0f;
        return BoundParticles(out sphere, particle =>
        {
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float scale = OrientedProperties.Scale.Sample(_parameter, ageFraction) * lod;
            float height = OrientedProperties.Height.Sample(_parameter, ageFraction);
            float width = OrientedProperties.Width.Sample(_parameter, ageFraction);
            return (width > height ? width : height) * scale;
        }, lastFirst: false);
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, _particles.Head != null);
        FxOrientedAppearanceProperties properties = OrientedProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTextureFrame) != 0, properties.CommonTextureFrame, _parameter, _age, seconds);
        ApplyFields(_particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (_particles.Head == null)
        {
            return;
        }
        FxDrawBatch batch = _renderer.OrientedBatch;
        if (batch.Begin(D3D8Values.PrimitiveTriangleList, VertexCount, IndexCount))
        {
            FillGeometry(batch);
            if (batch.End() != 0)
            {
                SetBatchState(OrientedProperties.Blend, Texture.Frame, _renderer.Camera!.InverseTransform * _world);
                batch.Draw();
            }
        }
    }

    private void FillGeometry(FxDrawBatch batch)
    {
        FxOrientedAppearanceProperties properties = OrientedProperties;
        FxTextureInfo texture = Texture;
        bool angleFade = (properties.Flags & FxAppearanceFlags.ViewingAngleFade) != 0;
        bool perParticleFrame = texture.FrameCount != 1 && (properties.Flags & FxAppearanceFlags.UseCommonTextureFrame) == 0;

        Transform worldToAppearance = default;
        Vector camera = default;
        if (angleFade)
        {
            worldToAppearance = _world.GeneralInverse();
            camera = _renderer.Camera!.Position;
        }
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, properties.Flags);
        int shownFrame = -1;
        float lod = properties.LodCurve.Sample(_parameter, _intensity);
        for (OrientedParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(_parameter, ageFraction);
            float scale = properties.Scale.Sample(_parameter, ageFraction) * lod;
            float height = properties.Height.Sample(_parameter, ageFraction) * scale;
            float width = properties.Width.Sample(_parameter, ageFraction) * scale;
            if (alpha == 0.0f || scale < 1.0e-11f)
            {
                continue;
            }
            Transform orientation;
            Vector position = particle.Motion.Position;
            if (!properties.ParticleTransform.IsIdentity)
            {
                orientation = properties.ParticleTransform.Sample(_parameter, ageFraction);
                position = position + orientation.Translation;
            }
            else
            {
                orientation = Transform.Identity;
            }
            if (angleFade)
            {
                Vector normal = Vector.Cross(orientation.Orientation.GetI(), orientation.Orientation.GetJ());
                Vector toCamera = worldToAppearance.RotateTranslate(camera) - position;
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
            uint color = FxMath.AlphaBits(alpha) | properties.Color.SamplePacked(_parameter, ageFraction);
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
            Vector across = orientation.Orientation.GetI() * width;
            Vector upward = orientation.Orientation.GetJ() * height;
            Vector bottomLeft = position - across - upward;
            Vector bottomRight = across + position - upward;
            Vector topLeft = position - across + upward;
            Vector topRight = across + position + upward;

            ushort corner3 = batch.AddVertex(topRight.X, topRight.Y, topRight.Z, color, frame.U1, frame.V0);
            ushort corner2 = batch.AddVertex(topLeft.X, topLeft.Y, topLeft.Z, color, frame.U0, frame.V0);
            ushort corner1 = batch.AddVertex(bottomRight.X, bottomRight.Y, bottomRight.Z, color, frame.U1, frame.V1);
            ushort corner0 = batch.AddVertex(bottomLeft.X, bottomLeft.Y, bottomLeft.Z, color, frame.U0, frame.V1);
            batch.AddQuad(corner0, corner1, corner2, corner3);
        }
    }
}
