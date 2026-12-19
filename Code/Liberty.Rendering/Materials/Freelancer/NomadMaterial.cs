using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Files.Ini;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class NomadMaterial() : MaterialBase(new MaterialTexture(), new MaterialTexture { Name = "NomadRGB1_NomadAlpha1", WrapMode = WrapModeDefault + 1 })
{
    public const float ScrollPeriod = 5.0f;

    private const uint TintTextured = 0x0AFFE6;

    private const uint TintUntextured = 0x0AEAF5;

    private float _time;

    private int _stageCount;

    private bool _nomadTexture = true;

    public override string TypeName => "NomadMaterial";

    public override bool IsTranslucent => true;

    public override bool DrawsOpacityPass => false;

    public override bool AppliesPerPrimitive => true;

    public override MaterialTexture? DiffuseTexture => Textures[0];

    protected override void Load(MaterialReader reader)
    {
        reader.Texture("Dt", Textures[0]);
        reader.Texture("nt", Textures[1]);
    }

    public override void Update(float seconds)
    {
        _time += seconds;
        base.Update(seconds);
    }

    protected override bool VerifyStates()
    {
        VerifyTextures();
        _nomadTexture = true;
        Apply(null);
        bool result = Pipeline.VerifyState();
        _nomadTexture = result;
        if (!_nomadTexture)
        {
            Apply(null);
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result;
    }

    public override void Apply(MaterialContext? context)
    {
        MaterialStates.Unlit(ref Pipeline.States, true);
        Pipeline.States.ColorVertex = true;

        _stageCount = 0;
        SetStageTexture((uint)_stageCount, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage((uint)_stageCount));
        _stageCount++;

        if (_nomadTexture)
        {
            uint stage = (uint)_stageCount;
            SetStageTexture(stage, Textures[1]);
            Pipeline.Stage(stage).ColorOperation = TextureOperation.Add;
            Pipeline.Stage(stage).ColorArgument1 = TextureArgument.Texture;
            Pipeline.Stage(stage).ColorArgument2 = TextureArgument.Current;
            Pipeline.Stage(stage).AlphaOperation = TextureOperation.Modulate;
            Pipeline.Stage(stage).AlphaArgument1 = TextureArgument.Texture;
            Pipeline.Stage(stage).AlphaArgument2 = TextureArgument.Current;
            _stageCount++;
        }

        MaterialStates.Disable(ref Pipeline.Stage((uint)_stageCount));
    }

    public override void Unapply(MaterialContext? context)
    {
        Pipeline.States.ColorVertex = false;
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        GetFade(context, out uint color, out float scroll);

        VertexFormat format = VertexFormat.Xyz | VertexFormat.Diffuse;
        if (_stageCount > 1)
        {
            format |= VertexFormat.Texture2;
        }
        else if (_stageCount > 0)
        {
            format |= VertexFormat.Texture1;
        }

        if (context.Vertices is not VertexBufferDescription vertices)
        {
            return;
        }

        int vertexSize = MaterialVertexFormat.SizeOf(format);
        int colorOffset = MaterialVertexFormat.ColorOffset(format);
        int mapOffset = MaterialVertexFormat.TextureCoordinateOffset(format);
        Span<byte> destination = PipelineExtensions.ScratchVertices(format, vertexCount);

        Transform modelView = context.WorldToView * context.ObjectToWorld;
        Vector direction = Matrix3.TransposeMultiply(modelView.Orientation, new Vector(0.0f, 0.0f, -1.0f));

        bool indexed = vertices.IsIndexed;
        int sourceSize = MaterialVertexFormat.SizeOf(vertices.Format);
        for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
        {
            int vertex = startVertex + vertexIndex;
            Vector normal = ReadVector(vertices.Normals, vertex, indexed, sourceSize);
            Span<byte> target = destination[(vertexIndex * vertexSize)..];
            MemoryMarshal.Write(target, ReadVector(vertices.Positions, vertex, indexed, sourceSize));
            BinaryPrimitives.WriteUInt32LittleEndian(target[colorOffset..], color);

            float u = (normal.X * direction.X + normal.Y * direction.Y + normal.Z * direction.Z + 1.0f) * 0.5f;

            Span<byte> mapCoordinates = target[mapOffset..];
            if (_stageCount > 1)
            {
                ReadOnlySpan<byte> source = SourceItem(vertices.MapCoordinates[0], vertex, indexed, sourceSize, 8);
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates, source.IsEmpty ? 0.0f : BinaryPrimitives.ReadSingleLittleEndian(source));
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates[4..], source.IsEmpty ? 0.0f : BinaryPrimitives.ReadSingleLittleEndian(source[4..]));
            }
            if (_stageCount > 0)
            {
                int set = 8 * (_stageCount - 1);
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates[set..], u);
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates[(set + 4)..], scroll);
            }
        }

        using ScopedState<bool> zWriteEnable = new(ref Pipeline.States.ZWriteEnable, false);
        using ScopedState<CullMode> cullMode = new(ref Pipeline.States.CullMode, CullMode.None);
        ReadOnlySpan<ushort> indices = IndicesOf(context, startIndex, indexCount);
        Pipeline.DrawIndexed<byte>(primitiveType, format, destination, (uint)vertexCount, indices, (uint)indices.Length);
    }

    private void GetFade(MaterialContext context, out uint color, out float scroll)
    {
        float fade = 1.0f;
        if (RootValue.TryGetFloat(Services, context.Instance, out float value))
        {
            fade = value;
        }

        float fadedOut = 1.0f - fade;
        float eased;
        if (fadedOut < 0.0f)
        {
            eased = 0.0f;
        }
        else if (fadedOut >= 1.0f)
        {
            eased = 1.0f;
        }
        else
        {
            eased = (3.0f - (fadedOut + fadedOut)) * fadedOut * fadedOut;
        }

        float alpha = 1.0f - eased;
        if (_nomadTexture)
        {
            color = (uint)Numbers.TruncateToInt(alpha * 255.0f) << 24 | 0xFFFFFF;
            scroll = 1.0f - _time % ScrollPeriod / ScrollPeriod;
        }
        else
        {
            alpha *= 0.5f;
            color = (uint)Numbers.TruncateToInt(alpha * 255.0f) << 24 | (_stageCount > 0 ? TintTextured : TintUntextured);
            scroll = 1.0f;
        }
    }

    private static Vector ReadVector(in VertexItem stream, int vertex, bool indexed, int sourceSize)
    {
        ReadOnlySpan<byte> source = SourceItem(stream, vertex, indexed, sourceSize, 12);
        return source.IsEmpty ? default : MemoryMarshal.Read<Vector>(source);
    }

    private static ReadOnlySpan<byte> SourceItem(in VertexItem stream, int vertex, bool indexed, int sourceSize, int size)
    {
        long offset;
        if (indexed)
        {
            ReadOnlySpan<uint> indices = stream.Indices.Span;
            if ((uint)vertex >= (uint)indices.Length)
            {
                return default;
            }
            offset = (long)stream.Stride * indices[vertex];
        }
        else
        {
            offset = (long)vertex * sourceSize;
        }
        ReadOnlySpan<byte> data = stream.Data.Span;
        return offset >= 0 && offset + size <= data.Length ? data.Slice((int)offset, size) : default;
    }
}
