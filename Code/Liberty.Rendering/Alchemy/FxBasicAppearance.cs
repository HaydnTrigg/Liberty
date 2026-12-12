using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxBasicAppearance : FxPooledAppearance<BasicParticle>
{
    private const float BlurTime = 0.033333302f;

    private static readonly float[] s_halfFrameU = [0.0f, 0.0f, 1.0f];

    private static readonly float[] s_halfFrameV = [1.0f, 0.0f, 1.0f];

    private static readonly float[] s_centeredU = [0.5f, 0.0f, 1.0f];

    private static readonly float[] s_centeredV = [0.0f, 1.0f, 1.0f];

    private FxTextureInfo? _texture;

    internal FxBasicAppearanceProperties BasicProperties => (FxBasicAppearanceProperties)Properties;

    internal FxTextureInfo Texture => _texture ??= new FxTextureInfo(_renderer.Textures);

    internal override FxPool<BasicParticle> Pool => _renderer.BasicPool;

    internal override int VertexCount => 4 * _particleCount;

    internal override int IndexCount => 6 * _particleCount;

    internal override FxNodeProperties CreateProperties() => new FxBasicAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxBasicAppearance());

    internal override FxPooledAppearance<BasicParticle> OwnerOf(BasicParticle particle) => particle.Owner;

    internal override void SetOwner(BasicParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan) =>
        NewParticle(motion, particleAge, particleLifeSpan);

    internal override void Destroy()
    {
        base.Destroy();
        _texture?.Release();
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = _particles.Head != null ? BasicProperties.LodCurve.Sample(_parameter, _intensity) : 0.0f;
        return BoundParticles(out sphere, particle => BasicProperties.Size.Sample(_parameter, particle.InverseLifeSpan * particle.Age) * lod);
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, _particles.Head != null);
        FxBasicAppearanceProperties properties = BasicProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTextureFrame) != 0, properties.CommonTextureFrame, _parameter, _age, seconds);
        ApplyFields(_particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (_particles.Head != null)
        {
            DrawBatched(0);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        _renderer.BasicBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void AppendToBatch()
    {
        if ((BasicProperties.Flags & FxAppearanceFlags.QuadTexture) != 0)
        {
            FillQuads();
        }
        else
        {
            FillTriangles();
        }
    }

    internal override void SubmitBatch()
    {
        if (_renderer.BasicBatch.End() != 0)
        {
            SetBatchState(BasicProperties.Blend, Texture.Frame, Transform.Identity);
            _renderer.BasicBatch.Draw();
        }
    }

    private void FillQuads()
    {
        FxBasicAppearanceProperties properties = BasicProperties;
        FxDrawBatch batch = _renderer.BasicBatch;
        float lod = properties.LodCurve.Sample(_parameter, _intensity);
        if (lod == 0.0f)
        {
            return;
        }
        FxAppearanceFlags propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTextureFrame) == 0;
        bool motionBlur = (propertyFlags & FxAppearanceFlags.MotionBlur) != 0;
        Transform viewWorld = _renderer.Camera!.InverseTransform * _world;
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, propertyFlags);
        int shownFrame = -1;
        for (BasicParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            Vector position = viewWorld.RotateTranslate(particle.Motion.Position);
            if (position.Z > 0.0f)
            {
                continue;
            }
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(_parameter, ageFraction);
            float size = properties.Size.Sample(_parameter, ageFraction) * lod;
            if (alpha < 0.01f)
            {
                continue;
            }
            uint color = properties.Color.SamplePacked(_parameter, ageFraction) | FxMath.AlphaBits(alpha);
            float angle = properties.Rotate.Sample(_parameter, ageFraction);
            float aspect = properties.Aspect.Sample(_parameter, ageFraction);
            (float cosine, float sine) = FxMath.SinCos(angle);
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
            ushort corner0, corner1, corner2, corner3;
            if (motionBlur)
            {
                Vector velocity = viewWorld.Orientation * particle.Motion.Velocity;
                Vector along = Vector.Cross(Vector.Cross(position, velocity), position);
                FxMath.FastNormalize(ref along);
                Vector tail = position - along * (Vector.Dot(velocity, along) * BlurTime);
                along = along * size;
                Vector across = new Vector(-along.Y, along.X, 0.0f) * aspect;
                corner3 = batch.AddVertex(tail.X - along.X - across.X, tail.Y - along.Y - across.Y, position.Z, color, frame.U1, frame.V0);
                corner2 = batch.AddVertex(position.X + along.X - across.X, position.Y + along.Y - across.Y, position.Z, color, frame.U1, frame.V1);
                corner1 = batch.AddVertex(tail.X - along.X + across.X, tail.Y - along.Y + across.Y, position.Z, color, frame.U0, frame.V0);
                corner0 = batch.AddVertex(position.X + across.X + along.X, position.Y + across.Y + along.Y, position.Z, color, frame.U0, frame.V1);
            }
            else
            {
                float width = aspect * size;
                float acrossX = cosine * width;
                float acrossY = sine * width;
                float alongX = cosine * size;
                float alongY = sine * size;
                corner3 = batch.AddVertex(position.X + alongY + acrossX, position.Y - acrossY + alongX, position.Z, color, frame.U1, frame.V0);
                corner2 = batch.AddVertex(position.X - acrossX + alongY, position.Y + alongX + acrossY, position.Z, color, frame.U0, frame.V0);
                corner1 = batch.AddVertex(position.X + acrossX - alongY, position.Y - acrossY - alongX, position.Z, color, frame.U1, frame.V1);
                corner0 = batch.AddVertex(position.X - acrossX - alongY, position.Y + acrossY - alongX, position.Z, color, frame.U0, frame.V1);
            }
            batch.AddQuad(corner0, corner1, corner2, corner3);
        }
    }

    private static void MapTriangleCorners(in TextureFrame frame, bool halfFrame, bool mapped, float[] u, float[] v)
    {
        float[] cornerU = halfFrame ? s_halfFrameU : s_centeredU;
        float[] cornerV = halfFrame ? s_halfFrameV : s_centeredV;
        float width = frame.U1 - frame.U0;
        float height = frame.V1 - frame.V0;
        for (int corner = 0; corner < 3; corner++)
        {
            u[corner] = mapped ? cornerU[corner] * width + frame.U0 : cornerU[corner];
            v[corner] = mapped ? cornerV[corner] * height + frame.V0 : cornerV[corner];
        }
    }

    private void FillTriangles()
    {
        FxBasicAppearanceProperties properties = BasicProperties;
        FxDrawBatch batch = _renderer.BasicBatch;
        FxAppearanceFlags propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTextureFrame) == 0;
        bool halfFrame = (propertyFlags & FxAppearanceFlags.TriangleTexture) != 0;
        Transform viewWorld = _renderer.Camera!.InverseTransform * _world;
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, propertyFlags);
        float[] u = new float[3];
        float[] v = new float[3];
        MapTriangleCorners(frame, halfFrame, !perParticleFrame, u, v);
        int shownFrame = -1;
        float lod = properties.LodCurve.Sample(_parameter, _intensity);
        for (BasicParticle? particle = _particles.Head; particle != null; particle = particle.Next)
        {
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(_parameter, ageFraction);
            float size = properties.Size.Sample(_parameter, ageFraction) * lod;
            if (alpha < 0.01f)
            {
                continue;
            }
            Vector position = viewWorld.RotateTranslate(particle.Motion.Position);
            uint color = FxMath.AlphaBits(alpha) | properties.Color.SamplePacked(_parameter, ageFraction);
            float radius = size + size;
            float halfSide = radius * 0.86602539f;
            float angle = properties.Rotate.Sample(_parameter, ageFraction);
            (float cosine, float sine) = FxMath.SinCos(angle);
            float sideX = cosine * halfSide;
            float sideY = sine * halfSide;
            float centerX = cosine * size;
            float centerY = sine * size;
            if (perParticleFrame)
            {
                int frameNumber = FxMath.FrameNumber(texture.FrameCount, properties.ParticleTextureFrame.Sample(_parameter, ageFraction));
                if (frameNumber != shownFrame)
                {
                    shownFrame = frameNumber;
                    texture.GetFrame((uint)frameNumber, ref frame);
                    FlipFrame(ref frame, properties.Flags);
                    MapTriangleCorners(frame, (properties.Flags & FxAppearanceFlags.TriangleTexture) != 0, true, u, v);
                }
            }
            ushort first = batch.AddVertex(position.X + sideX - centerY, position.Y - sideY - centerX, position.Z, color, u[2], v[2]);
            ushort second = batch.AddVertex(position.X - sideX - centerY, position.Y + sideY - centerX, position.Z, color, u[1], v[1]);
            ushort third = batch.AddVertex(sine * radius + position.X, cosine * radius + position.Y, position.Z, color, u[0], v[0]);
            batch.AddTriangle(third, second, first);
        }
    }
}
