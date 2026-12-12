using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Graphics;
using Vector4 = System.Numerics.Vector4;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class NomadMaterial : MaterialBase
{
    public const float ScrollPeriod = 5.0f;

    private const uint TintTextured = 0x0AFFE6;

    private const uint TintUntextured = 0x0AEAF5;

    private enum Option
    {
        DiffuseColor,
        DiffuseName,
        DiffuseWrapMode,
        DiffuseAddressU,
        DiffuseAddressV,
        NomadName,
        NomadWrapMode,
        NomadAddressU,
        NomadAddressV,
    }

    private static readonly MaterialOption[] s_optionTable =
    [
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Diffuse Name"),
        WrapModeOption("Dt_flags", "Diffuse Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Diffuse U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Diffuse V Address Mode"),
        TextureNameOption("nt_name", "NomadTexture Name") with
        {
            Default = new MaterialOptionValue { Type = MaterialOptionType.TextureName, Text = "NomadRGB1_NomadAlpha1" },
        },
        WrapModeOption("nt_flags", "NomadTexture Wrap Mode", WrapModeDefault + 1),
        AddressModeOption(MaterialOptionFlags.AddressU, "nt_flags", "NomadTexture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "nt_flags", "NomadTexture V Address Mode"),
    ];

    private float _time;

    private Vector4 _diffuseColor;

    private int _stageCount;

    private bool _nomadTexture = true;

    public override string TypeName => "NomadMaterial";

    public override MaterialFlags Flags => MaterialFlags.Translucent | MaterialFlags.ApplyPerPrimitive;

    protected override MaterialOption[] Options => s_optionTable;

    public override bool Update(float seconds)
    {
        _time += seconds;
        return base.Update(seconds);
    }

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        VerifyTextures();
        _nomadTexture = true;
        GraphicsResult result = Apply(null) ? Pipeline.VerifyState() : GraphicsResult.Failed;
        _nomadTexture = result >= GraphicsResult.Ok;
        if (!_nomadTexture)
        {
            Apply(null);
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context)
    {
        SetRenderStates(MaterialStates.RenderUnlitAlphaBlend);
        Pipeline.SetRenderState(RenderState.ColorVertex, 1);

        _stageCount = 0;
        SetStageTexture((uint)_stageCount, Textures[0]);
        SetStageStates((uint)_stageCount, MaterialStates.StageModulate);
        _stageCount++;

        if (_nomadTexture)
        {
            uint stage = (uint)_stageCount;
            SetStageTexture(stage, Textures[1]);
            Pipeline.SetStageState(stage, StageState.ColorOperation, (uint)TextureOperation.Add);
            Pipeline.SetStageState(stage, StageState.ColorArgument1, D3D8Values.ArgumentTexture);
            Pipeline.SetStageState(stage, StageState.ColorArgument2, D3D8Values.ArgumentCurrent);
            Pipeline.SetStageState(stage, StageState.AlphaOperation, (uint)TextureOperation.Modulate);
            Pipeline.SetStageState(stage, StageState.AlphaArgument1, D3D8Values.ArgumentTexture);
            Pipeline.SetStageState(stage, StageState.AlphaArgument2, D3D8Values.ArgumentCurrent);
            _stageCount++;
        }

        SetStageStates((uint)_stageCount, MaterialStates.StageDisable);
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        Pipeline.SetRenderState(RenderState.ColorVertex, 0);
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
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

        if (context.Vertices is not VertexBufferDescription vertices ||
            Pipeline.AcquireVertexBuffer(format, (uint)vertexCount, out VertexAcquire acquire) < GraphicsResult.Ok)
        {
            return false;
        }

        int vertexSize = MaterialVertexFormat.SizeOf(acquire.VertexFormat);
        int colorOffset = MaterialVertexFormat.ColorOffset(acquire.VertexFormat);
        int mapOffset = MaterialVertexFormat.TextureCoordinateOffset(acquire.VertexFormat);
        Span<byte> destination = acquire.Data.Span[..(vertexCount * vertexSize)];

        Transform modelView = context.WorldToView * context.ObjectToWorld;
        Vector direction = Matrix3.TransposeMultiply(modelView.Orientation, new Vector(0.0f, 0.0f, -1.0f));

        bool indexed = (vertices.Flags & VertexDescriptionFlags.Indexed) != 0;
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

        Pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);

        using ScopedRenderState zWriteEnable = new(Pipeline, RenderState.ZWriteEnable, 0);
        using ScopedRenderState cullMode = new(Pipeline, RenderState.CullMode, D3D8Values.CullNone);
        Pipeline.DrawIndexedVertices(primitiveType, acquire.VertexBuffer, acquire.Offset, (uint)vertexCount, IndicesOf(context, startIndex, indexCount));
        return true;
    }

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.DiffuseColor => new(ref _diffuseColor),
        Option.DiffuseName => new(ref Textures[0].Name),
        Option.DiffuseWrapMode => new(ref Textures[0].WrapMode),
        Option.DiffuseAddressU => new(ref Textures[0].AddressU),
        Option.DiffuseAddressV => new(ref Textures[0].AddressV),
        Option.NomadName => new(ref Textures[1].Name),
        Option.NomadWrapMode => new(ref Textures[1].WrapMode),
        Option.NomadAddressU => new(ref Textures[1].AddressU),
        Option.NomadAddressV => new(ref Textures[1].AddressV),
        _ => default,
    };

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
