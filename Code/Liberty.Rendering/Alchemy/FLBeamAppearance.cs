using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class BeamParticle : FxParticle<BeamParticle>
{
    public FLBeamAppearance Owner = null!;
}

internal sealed class FLBeamAppearanceProperties() : FxTexturedProperties(
    FxRampColorRamp.Constant(0.8f, 0.8f, 0.8f), new FxBlendPair(D3D8Values.BlendSourceAlpha, D3D8Values.BlendOne), FxAppearanceFlags.QuadTexture)
{
    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Length = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    public readonly FxAnimatedTransform UnnamedTransform = new();

    protected override uint FlagOf(uint key) => key switch
    {
        FxPropertyKeys.BeamAppDisablePlaceHolder => FxAppearanceFlags.DisablePlaceHolder,
        FxPropertyKeys.BeamAppDupeFirstParticle => FxAppearanceFlags.DupeFirstParticle,
        FxPropertyKeys.BeamAppLineAppearance => FxAppearanceFlags.LineAppearance,
        FxPropertyKeys.BasicAppQuadTexture => FxAppearanceFlags.QuadTexture,
        _ => 0,
    };

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.RectAppScale => Scale,
        FxPropertyKeys.RectAppLength => Length,
        FxPropertyKeys.RectAppWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.BeamAppUnnamedTransform ? UnnamedTransform : base.GetTransform(key);
}

internal sealed class FLBeamAppearance : FxPooledAppearance<BeamParticle>
{
    private const float MinimumSectionDistance = 0.01f;

    private FxTextureInfo? texture;
    private bool stripPhase;

    internal FLBeamAppearanceProperties BeamProperties => (FLBeamAppearanceProperties)Properties;

    internal FxTextureInfo Texture => texture ??= new FxTextureInfo(renderer.Textures);

    internal override FxPool<BeamParticle> Pool => renderer.BeamPool;

    internal override int VertexCount => 5 * particleCount + ((BeamProperties.Flags & FxAppearanceFlags.DupeFirstParticle) != 0 ? 5 : 0);

    internal override int IndexCount => 24 * particleCount + ((BeamProperties.Flags & FxAppearanceFlags.DupeFirstParticle) != 0 ? 24 : 0);

    internal override FxNodeProperties CreateProperties() => new FLBeamAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FLBeamAppearance());

    internal override FxPooledAppearance<BeamParticle> OwnerOf(BeamParticle particle) => particle.Owner;

    internal override void SetOwner(BeamParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        if (NewParticle(motion, particleAge, particleLifeSpan, atFront: true) != null)
        {
            stripPhase = !stripPhase;
        }
    }

    internal override void Destroy()
    {
        base.Destroy();
        texture?.Release();
    }

    private float ParticleRadius(BeamParticle particle)
    {
        float t = particle.InverseLifeSpan * particle.Age;
        float scale = BeamProperties.Scale.Sample(parameter, t);
        float width = BeamProperties.Width.Sample(parameter, t);
        return 0.5f * (width * scale);
    }

    public override bool GetBoundingSphere(out FxSphere sphere) => BoundParticles(out sphere, ParticleRadius, lastFirst: false);

    public override void Update(float seconds)
    {
        StartUpdate(seconds, particles.Head != null);
        FxTextureInfo texture = Texture;
        texture.SetName(BeamProperties.TextureCrc);
        if (texture.Texture == TextureLibrary.InvalidId)
        {
            texture.Create();
        }
        ApplyFields(particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (particles.Head != null)
        {
            DrawBatched(3);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        renderer.BeamBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void SubmitBatch()
    {
        if (renderer.BeamBatch.End() == 0)
        {
            return;
        }
        renderer.statistics.Batches++;
        RenderPipeline pipeline = renderer.Pipeline;
        pipeline.GetRenderState(RenderState.FillMode, out uint savedFillMode);
        FLBeamAppearanceProperties properties = BeamProperties;
        pipeline.SetRenderState(RenderState.SourceBlend, properties.Blend.Source);
        pipeline.SetRenderState(RenderState.DestinationBlend, properties.Blend.Destination);
        bool lines = (properties.Flags & FxAppearanceFlags.LineAppearance) != 0;
        pipeline.SetTexture(0, lines ? 0 : Texture.Frame.Texture);
        pipeline.SetRenderState(RenderState.FillMode, lines ? D3D8Values.FillWireframe : D3D8Values.FillSolid);
        Interop.PipelineAccess.SetModelView(pipeline, renderer.Camera!.InverseTransform * world);
        renderer.BeamBatch.Draw();
        pipeline.SetRenderState(RenderState.FillMode, savedFillMode);
    }

    internal override void AppendToBatch()
    {
        renderer.statistics.BeamFills++;
        BeamParticle newest = particles.Head!;
        bool hasStart = false;
        Vector start = default;
        foreach (FxField field in fields)
        {
            if (field.ClassName == "FLBeamField")
            {
                start = world.InverseRotateTranslate(field.world.Translation);
                hasStart = (newest.Motion.Position - start).MagnitudeSquared() > MinimumSectionDistance;
                break;
            }
        }
        FLBeamAppearanceProperties properties = BeamProperties;
        if (!hasStart)
        {
            if (particleCount < 2)
            {
                return;
            }
            BeamParticle second = newest.Next!;
            if ((properties.Flags & FxAppearanceFlags.DisablePlaceHolder) == 0)
            {
                Vector delta = second.Motion.Position - newest.Motion.Position;
                if (delta.MagnitudeSquared() > MinimumSectionDistance)
                {
                    float ratio = newest.Age / (second.Age - newest.Age);
                    start = newest.Motion.Position - delta * ratio;
                    hasStart = true;
                }
            }
        }

        Strip strip = new(this);
        BeamParticle? placed = newest.Next;
        Vector previous = newest.Motion.Position;
        if (hasStart)
        {
            if ((properties.Flags & FxAppearanceFlags.DupeFirstParticle) != 0)
            {
                strip.AddSection(newest, start);
            }
            else
            {
                placed = newest;
                previous = start;
            }
        }
        strip.AddSection(newest, previous);
        for (BeamParticle? particle = newest.Next; particle != null; particle = particle.Next)
        {
            if ((placed!.Motion.Position - previous).MagnitudeSquared() > MinimumSectionDistance)
            {
                strip.AddSection(particle, placed.Motion.Position);
                previous = placed.Motion.Position;
            }
            placed = placed.Next;
        }
    }

    private sealed class Strip(FLBeamAppearance owner)
    {
        private readonly Matrix3 axes = owner.world.Orientation.Transpose() * owner.renderer.Camera!.Orientation;
        private (ushort Left, ushort Right) lastAcross = (0xFFFF, 0);
        private (ushort Left, ushort Right) lastUp = (0, 0);
        private Vector previous;
        private int count;

        private static uint ColorByte(float value) => (uint)CNumbers.LegacyFtol(value * 255.0f) & 0xFF;

        public void AddSection(BeamParticle particle, in Vector position)
        {
            FLBeamAppearanceProperties properties = owner.BeamProperties;
            FxDrawBatch batch = owner.renderer.BeamBatch;
            float parameter = owner.parameter;
            float t = particle.InverseLifeSpan * particle.Age;
            float lod = properties.LodCurve.Sample(parameter, owner.intensity);
            float scale = properties.Scale.Sample(parameter, t) * lod;
            float halfWidth = properties.Width.Sample(parameter, t) * scale * 0.5f;
            float alpha = properties.Alpha.Sample(parameter, t);
            (float red, float green, float blue) = properties.Color.Sample(parameter, t);
            uint color = FxMath.AlphaBits(alpha) | ColorByte(red) << 16 | ColorByte(green) << 8 | ColorByte(blue);
            TextureFrame frame = owner.Texture.Frame;
            float v = (count & 1) == (owner.stripPhase ? 1 : 0) ? frame.V0 : frame.V1;

            Vector offset = axes.GetI() * halfWidth;
            Vector corner = position - offset;
            ushort acrossLeft = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U0, v);
            corner = position + offset;
            ushort acrossRight = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U1, v);
            offset = axes.GetJ() * halfWidth;
            corner = position - offset;
            ushort upLeft = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U0, v);
            corner = position + offset;
            ushort upRight = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U1, v);

            if (lastAcross.Left != 0xFFFF)
            {
                if ((properties.Flags & FxAppearanceFlags.QuadTexture) != 0)
                {
                    Vector middle = (position + previous) * 0.5f;
                    ushort centre = batch.AddVertex(middle.X, middle.Y, middle.Z, color, 0.5f, 0.5f);
                    batch.AddTriangle(lastAcross.Left, lastAcross.Right, centre);
                    batch.AddTriangle(lastAcross.Right, acrossRight, centre);
                    batch.AddTriangle(acrossRight, acrossLeft, centre);
                    batch.AddTriangle(acrossLeft, lastAcross.Left, centre);
                    batch.AddTriangle(lastUp.Left, lastUp.Right, centre);
                    batch.AddTriangle(lastUp.Right, upRight, centre);
                    batch.AddTriangle(upRight, upLeft, centre);
                    batch.AddTriangle(upLeft, lastUp.Left, centre);
                }
                else
                {
                    batch.AddQuad(lastAcross.Left, lastAcross.Right, acrossLeft, acrossRight);
                    batch.AddQuad(lastUp.Left, lastUp.Right, upLeft, upRight);
                }
            }
            lastAcross = (acrossLeft, acrossRight);
            lastUp = (upLeft, upRight);
            previous = position;
            count++;
        }
    }
}
