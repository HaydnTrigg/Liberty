using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class BasicParticle : FxParticle<BasicParticle>
{
    public FxBasicAppearance Owner = null!;
}

internal sealed class FxBasicAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(0.8f, 0.8f, 0.8f), AlphaBlend, 0)
{
    public readonly FxRampSingleRamp Size = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Rotate = FxRampSingleRamp.Constant(0.0f);

    public readonly FxRampSingleRamp Aspect = FxRampSingleRamp.Constant(1.0f);

    protected override uint FlagOf(uint key) => key switch
    {
        FxPropertyKeys.BasicAppTriTexture => FxAppearanceFlags.TriTexture,
        FxPropertyKeys.BasicAppQuadTexture => FxAppearanceFlags.QuadTexture,
        FxPropertyKeys.BasicAppMotionBlur => FxAppearanceFlags.MotionBlur,
        FxPropertyKeys.BasicAppUseCommonTexFrame => FxAppearanceFlags.UseCommonTexFrame,
        FxPropertyKeys.BasicAppFlipTexU => FxAppearanceFlags.FlipTexU,
        FxPropertyKeys.BasicAppFlipTexV => FxAppearanceFlags.FlipTexV,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.BasicAppSize => Size,
        FxPropertyKeys.BasicAppRotate => Rotate,
        FxPropertyKeys.BasicAppHToVAspect => Aspect,
        _ => base.GetRampSingleRamp(key),
    };
}

internal sealed class FxBasicAppearance : FxPooledAppearance<BasicParticle>
{
    private const float BlurTime = 0.033333302f;

    private static readonly float[] HalfFrameU = [0.0f, 0.0f, 1.0f];
    private static readonly float[] HalfFrameV = [1.0f, 0.0f, 1.0f];
    private static readonly float[] CentredU = [0.5f, 0.0f, 1.0f];
    private static readonly float[] CentredV = [0.0f, 1.0f, 1.0f];

    private FxTextureInfo? texture;

    internal FxBasicAppearanceProperties BasicProperties => (FxBasicAppearanceProperties)Properties;

    internal FxTextureInfo Texture => texture ??= new FxTextureInfo(renderer.Textures);

    internal override FxPool<BasicParticle> Pool => renderer.BasicPool;

    internal override int VertexCount => 4 * particleCount;

    internal override int IndexCount => 6 * particleCount;

    internal override FxNodeProperties CreateProperties() => new FxBasicAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FxBasicAppearance());

    internal override FxPooledAppearance<BasicParticle> OwnerOf(BasicParticle particle) => particle.Owner;

    internal override void SetOwner(BasicParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan) =>
        NewParticle(motion, particleAge, particleLifeSpan);

    internal override void Destroy()
    {
        base.Destroy();
        texture?.Release();
    }

    public override bool GetBoundingSphere(out FxSphere sphere)
    {
        float lod = particles.Head != null ? BasicProperties.LodCurve.Sample(parameter, intensity) : 0.0f;
        return BoundParticles(out sphere, particle => BasicProperties.Size.Sample(parameter, particle.InverseLifeSpan * particle.Age) * lod);
    }

    public override void Update(float seconds)
    {
        StartUpdate(seconds, particles.Head != null);
        FxBasicAppearanceProperties properties = BasicProperties;
        Texture.UpdateFrame(properties.TextureCrc, (properties.Flags & FxAppearanceFlags.UseCommonTexFrame) != 0, properties.CommonTexFrame, parameter, age, seconds);
        ApplyFields(particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (particles.Head != null)
        {
            DrawBatched(0);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        renderer.BasicBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void AppendToBatch()
    {
        renderer.statistics.BasicFills++;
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
        if (renderer.BasicBatch.End() != 0)
        {
            renderer.statistics.Batches++;
            SetBatchState(BasicProperties.Blend, Texture.Frame, Transform.Identity);
            renderer.BasicBatch.Draw();
        }
    }

    private void FillQuads()
    {
        FxBasicAppearanceProperties properties = BasicProperties;
        FxDrawBatch batch = renderer.BasicBatch;
        float lod = properties.LodCurve.Sample(parameter, intensity);
        if (lod == 0.0f)
        {
            return;
        }
        uint propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTexFrame) == 0;
        bool motionBlur = (propertyFlags & FxAppearanceFlags.MotionBlur) != 0;
        Transform viewWorld = renderer.Camera!.InverseTransform * world;
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, propertyFlags);
        int shownFrame = -1;
        for (BasicParticle? particle = particles.Head; particle != null; particle = particle.Next)
        {
            Vector position = viewWorld.RotateTranslate(particle.Motion.Position);
            if (position.Z > 0.0f)
            {
                continue;
            }
            float t = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(parameter, t);
            float size = properties.Size.Sample(parameter, t) * lod;
            if (alpha < 0.01f)
            {
                continue;
            }
            uint color = properties.Color.SamplePacked(parameter, t) | FxMath.AlphaBits(alpha);
            float angle = properties.Rotate.Sample(parameter, t);
            float aspect = properties.Aspect.Sample(parameter, t);
            (float cosine, float sine) = FxMath.SinCos(angle);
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

            ushort a, b, c, d;
            if (motionBlur)
            {
                Vector velocity = viewWorld.Orientation * particle.Motion.Velocity;
                Vector along = Vector.Cross(Vector.Cross(position, velocity), position);
                FxMath.FastNormalize(ref along);
                Vector tail = position - along * (Vector.Dot(velocity, along) * BlurTime);
                along = along * size;
                Vector across = new Vector(-along.Y, along.X, 0.0f) * aspect;
                d = batch.AddVertex(tail.X - along.X - across.X, tail.Y - along.Y - across.Y, position.Z, color, frame.U1, frame.V0);
                c = batch.AddVertex(position.X + along.X - across.X, position.Y + along.Y - across.Y, position.Z, color, frame.U1, frame.V1);
                b = batch.AddVertex(tail.X - along.X + across.X, tail.Y - along.Y + across.Y, position.Z, color, frame.U0, frame.V0);
                a = batch.AddVertex(position.X + across.X + along.X, position.Y + across.Y + along.Y, position.Z, color, frame.U0, frame.V1);
            }
            else
            {
                float width = aspect * size;
                float acrossX = cosine * width;
                float acrossY = sine * width;
                float alongX = cosine * size;
                float alongY = sine * size;
                d = batch.AddVertex(position.X + alongY + acrossX, position.Y - acrossY + alongX, position.Z, color, frame.U1, frame.V0);
                c = batch.AddVertex(position.X - acrossX + alongY, position.Y + alongX + acrossY, position.Z, color, frame.U0, frame.V0);
                b = batch.AddVertex(position.X + acrossX - alongY, position.Y - acrossY - alongX, position.Z, color, frame.U1, frame.V1);
                a = batch.AddVertex(position.X - acrossX - alongY, position.Y + acrossY - alongX, position.Z, color, frame.U0, frame.V1);
            }
            batch.AddQuad(a, b, c, d);
        }
    }

    private static void MapTriangleCorners(in TextureFrame frame, bool halfFrame, bool mapped, float[] u, float[] v)
    {
        float[] cornerU = halfFrame ? HalfFrameU : CentredU;
        float[] cornerV = halfFrame ? HalfFrameV : CentredV;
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
        FxDrawBatch batch = renderer.BasicBatch;
        uint propertyFlags = properties.Flags;
        FxTextureInfo texture = Texture;
        bool perParticleFrame = texture.FrameCount != 1 && (propertyFlags & FxAppearanceFlags.UseCommonTexFrame) == 0;
        bool halfFrame = (propertyFlags & FxAppearanceFlags.TriTexture) != 0;
        Transform viewWorld = renderer.Camera!.InverseTransform * world;
        TextureFrame frame = texture.Frame;
        FlipFrame(ref frame, propertyFlags);

        float[] u = new float[3];
        float[] v = new float[3];
        MapTriangleCorners(frame, halfFrame, !perParticleFrame, u, v);
        int shownFrame = -1;
        float lod = properties.LodCurve.Sample(parameter, intensity);
        for (BasicParticle? particle = particles.Head; particle != null; particle = particle.Next)
        {
            float t = particle.InverseLifeSpan * particle.Age;
            float alpha = properties.Alpha.Sample(parameter, t);
            float size = properties.Size.Sample(parameter, t) * lod;
            if (alpha < 0.01f)
            {
                continue;
            }
            Vector position = viewWorld.RotateTranslate(particle.Motion.Position);
            uint color = FxMath.AlphaBits(alpha) | properties.Color.SamplePacked(parameter, t);
            float radius = size + size;
            float half = radius * 0.86602539f;
            float angle = properties.Rotate.Sample(parameter, t);
            (float cosine, float sine) = FxMath.SinCos(angle);
            float sideX = cosine * half;
            float sideY = sine * half;
            float centreX = cosine * size;
            float centreY = sine * size;
            if (perParticleFrame)
            {
                int frameNumber = FxMath.FrameNumber(texture.FrameCount, properties.TexFrame.Sample(parameter, t));
                if (frameNumber != shownFrame)
                {
                    shownFrame = frameNumber;
                    texture.GetFrame((uint)frameNumber, ref frame);
                    FlipFrame(ref frame, properties.Flags);
                    MapTriangleCorners(frame, (properties.Flags & FxAppearanceFlags.TriTexture) != 0, true, u, v);
                }
            }
            ushort first = batch.AddVertex(position.X + sideX - centreY, position.Y - sideY - centreX, position.Z, color, u[2], v[2]);
            ushort second = batch.AddVertex(position.X - sideX - centreY, position.Y + sideY - centreX, position.Z, color, u[1], v[1]);
            ushort third = batch.AddVertex(sine * radius + position.X, cosine * radius + position.Y, position.Z, color, u[0], v[0]);
            batch.AddTriangle(third, second, first);
        }
    }
}
