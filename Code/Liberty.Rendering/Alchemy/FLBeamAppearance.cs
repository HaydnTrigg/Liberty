using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Alchemy;

internal sealed class FLBeamAppearance : FxPooledAppearance<BeamParticle>
{
    private const float MinimumSectionDistance = 0.01f;

    private FxTextureInfo? _texture;
    private bool _stripPhase;

    internal FLBeamAppearanceProperties BeamProperties => (FLBeamAppearanceProperties)Properties;

    internal FxTextureInfo Texture => _texture ??= new FxTextureInfo(_renderer.Textures);

    internal override FxPool<BeamParticle> Pool => _renderer.BeamPool;

    internal override int VertexCount => 5 * _particleCount + ((BeamProperties.Flags & FxAppearanceFlags.DuplicateFirstParticle) != 0 ? 5 : 0);

    internal override int IndexCount => 24 * _particleCount + ((BeamProperties.Flags & FxAppearanceFlags.DuplicateFirstParticle) != 0 ? 24 : 0);

    internal override FxNodeProperties CreateProperties() => new FLBeamAppearanceProperties();

    internal override FxNode Clone() => CloneAppearance(new FLBeamAppearance());

    internal override FxPooledAppearance<BeamParticle> OwnerOf(BeamParticle particle) => particle.Owner;

    internal override void SetOwner(BeamParticle particle) => particle.Owner = this;

    internal override void EmitParticle(in FxParticleMotion motion, float particleAge, float particleLifeSpan)
    {
        if (NewParticle(motion, particleAge, particleLifeSpan, atFront: true) != null)
        {
            _stripPhase = !_stripPhase;
        }
    }

    internal override void Destroy()
    {
        base.Destroy();
        _texture?.Release();
    }

    private float ParticleRadius(BeamParticle particle)
    {
        float ageFraction = particle.InverseLifeSpan * particle.Age;
        float scale = BeamProperties.Scale.Sample(_parameter, ageFraction);
        float width = BeamProperties.Width.Sample(_parameter, ageFraction);
        return 0.5f * (width * scale);
    }

    public override bool GetBoundingSphere(out FxSphere sphere) => BoundParticles(out sphere, ParticleRadius, lastFirst: false);

    public override void Update(float seconds)
    {
        StartUpdate(seconds, _particles.Head != null);
        FxTextureInfo texture = Texture;
        texture.SetName(BeamProperties.TextureCrc);
        if (texture.Texture == TextureLibrary.InvalidId)
        {
            texture.Create();
        }
        ApplyFields(_particles.Head);
        AdvanceParticles(seconds);
    }

    public override void Draw()
    {
        if (_particles.Head != null)
        {
            DrawBatched(3);
        }
    }

    internal override bool BeginBatch(int vertexCount, int indexCount) =>
        _renderer.BeamBatch.Begin(D3D8Values.PrimitiveTriangleList, vertexCount, indexCount);

    internal override void SubmitBatch()
    {
        if (_renderer.BeamBatch.End() == 0)
        {
            return;
        }
        RenderPipeline pipeline = _renderer.Pipeline;
        pipeline.GetRenderState(RenderState.FillMode, out uint savedFillMode);
        FLBeamAppearanceProperties properties = BeamProperties;
        pipeline.SetRenderState(RenderState.SourceBlend, properties.Blend.Source);
        pipeline.SetRenderState(RenderState.DestinationBlend, properties.Blend.Destination);
        bool lines = (properties.Flags & FxAppearanceFlags.LineAppearance) != 0;
        pipeline.SetTexture(0, lines ? 0 : Texture.Frame.Texture);
        pipeline.SetRenderState(RenderState.FillMode, lines ? D3D8Values.FillWireframe : D3D8Values.FillSolid);
        pipeline.SetModelView(_renderer.Camera!.InverseTransform * _world);
        _renderer.BeamBatch.Draw();
        pipeline.SetRenderState(RenderState.FillMode, savedFillMode);
    }

    internal override void AppendToBatch()
    {
        BeamParticle newest = _particles.Head!;
        bool hasStart = false;
        Vector start = default;
        foreach (FxField field in _fields)
        {
            if (field.ClassName == "FLBeamField")
            {
                start = _world.InverseRotateTranslate(field._world.Translation);
                hasStart = (newest.Motion.Position - start).MagnitudeSquared() > MinimumSectionDistance;
                break;
            }
        }
        FLBeamAppearanceProperties properties = BeamProperties;
        if (!hasStart)
        {
            if (_particleCount < 2)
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
            if ((properties.Flags & FxAppearanceFlags.DuplicateFirstParticle) != 0)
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
        private readonly Matrix3 _axes = owner._world.Orientation.Transpose() * owner._renderer.Camera!.Orientation;
        private (ushort Left, ushort Right) _lastAcross = (0xFFFF, 0);
        private (ushort Left, ushort Right) _lastUp = (0, 0);
        private Vector _previous;
        private int _count;

        private static uint ColorByte(float value) => (uint)Numbers.TruncateToInt(value * 255.0f) & 0xFF;

        public void AddSection(BeamParticle particle, in Vector position)
        {
            FLBeamAppearanceProperties properties = owner.BeamProperties;
            FxDrawBatch batch = owner._renderer.BeamBatch;
            float parameter = owner._parameter;
            float ageFraction = particle.InverseLifeSpan * particle.Age;
            float lod = properties.LodCurve.Sample(parameter, owner._intensity);
            float scale = properties.Scale.Sample(parameter, ageFraction) * lod;
            float halfWidth = properties.Width.Sample(parameter, ageFraction) * scale * 0.5f;
            float alpha = properties.Alpha.Sample(parameter, ageFraction);
            (float red, float green, float blue) = properties.Color.Sample(parameter, ageFraction);
            uint color = FxMath.AlphaBits(alpha) | ColorByte(red) << 16 | ColorByte(green) << 8 | ColorByte(blue);
            TextureFrame frame = owner.Texture.Frame;
            float v = (_count & 1) == (owner._stripPhase ? 1 : 0) ? frame.V0 : frame.V1;

            Vector offset = _axes.GetI() * halfWidth;
            Vector corner = position - offset;
            ushort acrossLeft = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U0, v);
            corner = position + offset;
            ushort acrossRight = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U1, v);
            offset = _axes.GetJ() * halfWidth;
            corner = position - offset;
            ushort upLeft = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U0, v);
            corner = position + offset;
            ushort upRight = batch.AddVertex(corner.X, corner.Y, corner.Z, color, frame.U1, v);

            if (_lastAcross.Left != 0xFFFF)
            {
                if ((properties.Flags & FxAppearanceFlags.QuadTexture) != 0)
                {
                    Vector middle = (position + _previous) * 0.5f;
                    ushort center = batch.AddVertex(middle.X, middle.Y, middle.Z, color, 0.5f, 0.5f);
                    batch.AddTriangle(_lastAcross.Left, _lastAcross.Right, center);
                    batch.AddTriangle(_lastAcross.Right, acrossRight, center);
                    batch.AddTriangle(acrossRight, acrossLeft, center);
                    batch.AddTriangle(acrossLeft, _lastAcross.Left, center);
                    batch.AddTriangle(_lastUp.Left, _lastUp.Right, center);
                    batch.AddTriangle(_lastUp.Right, upRight, center);
                    batch.AddTriangle(upRight, upLeft, center);
                    batch.AddTriangle(upLeft, _lastUp.Left, center);
                }
                else
                {
                    batch.AddQuad(_lastAcross.Left, _lastAcross.Right, acrossLeft, acrossRight);
                    batch.AddQuad(_lastUp.Left, _lastUp.Right, upLeft, upRight);
                }
            }
            _lastAcross = (acrossLeft, acrossRight);
            _lastUp = (upLeft, upRight);
            _previous = position;
            _count++;
        }
    }
}
