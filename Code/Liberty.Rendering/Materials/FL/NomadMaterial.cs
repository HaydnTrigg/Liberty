using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Vector4 = System.Numerics.Vector4;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Graphics;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials.FL;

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

    private static readonly MaterialOption[] OptionTable =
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

    private float time;

    private Vector4 diffuseColor;

    private int stageCount;

    private bool nomadTexture = true;

    public override string TypeName => "NomadMaterial";

    public override uint Flags => MaterialFlags.Translucent | MaterialFlags.ApplyPerPrimitive | MaterialFlags.Unknown80;

    protected override MaterialOption[] Options => OptionTable;

    public override bool Update(float seconds)
    {
        time += seconds;
        return base.Update(seconds);
    }

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        VerifyTextures();
        nomadTexture = true;
        GraphicsResult result = Apply(null) ? pipeline.VerifyState() : GraphicsResult.Failed;
        nomadTexture = result >= GraphicsResult.Ok;
        if (!nomadTexture)
        {
            Apply(null);
            result = pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context)
    {
        SetRenderStates(MaterialStates.RenderUnlitAlphaBlend);
        pipeline.SetRenderState(RenderState.ColorVertex, 1);

        stageCount = 0;
        SetStageTexture((uint)stageCount, textures[0]);
        SetStageStates((uint)stageCount, MaterialStates.StageModulate);
        stageCount++;

        if (nomadTexture)
        {
            uint stage = (uint)stageCount;
            SetStageTexture(stage, textures[1]);
            pipeline.SetStageState(stage, StageState.ColorOperation, (uint)TextureOperation.Add);
            pipeline.SetStageState(stage, StageState.ColorArgument1, D3D8Values.ArgumentTexture);
            pipeline.SetStageState(stage, StageState.ColorArgument2, D3D8Values.ArgumentCurrent);
            pipeline.SetStageState(stage, StageState.AlphaOperation, (uint)TextureOperation.Modulate);
            pipeline.SetStageState(stage, StageState.AlphaArgument1, D3D8Values.ArgumentTexture);
            pipeline.SetStageState(stage, StageState.AlphaArgument2, D3D8Values.ArgumentCurrent);
            stageCount++;
        }

        SetStageStates((uint)stageCount, MaterialStates.StageDisable);
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        pipeline.SetRenderState(RenderState.ColorVertex, 0);
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags)
    {
        GetFade(context, out uint color, out float scroll);

        uint format = VertexFormat.Xyz | VertexFormat.Diffuse;
        if (stageCount > 1)
        {
            format |= 2u << VertexFormat.TextureCountShift;
        }
        else if (stageCount > 0)
        {
            format |= 1u << VertexFormat.TextureCountShift;
        }

        if (context.Vertices is not VertexBufferDescription vertices ||
            pipeline.AcquireVertexBuffer(format, (uint)vertexCount, out VertexAcquire acquire) < GraphicsResult.Ok)
        {
            return false;
        }

        int vertexSize = MaterialVertexFormat.SizeOf(acquire.VertexFormat);
        int colorOffset = MaterialVertexFormat.ColorOffset(acquire.VertexFormat);
        int mapOffset = MaterialVertexFormat.TexCoordOffset(acquire.VertexFormat);
        Span<byte> destination = PipelineAccess.Locked<byte>(PipelineAccess.Memory(acquire), vertexCount * vertexSize);

        Transform modelView = context.WorldToView * context.ObjectToWorld;
        Vector direction = Matrix3.TransposeMultiply(modelView.Orientation, new Vector(0.0f, 0.0f, -1.0f));

        bool indexed = (vertices.Flags & VertexBufferDescription.Indexed) != 0;
        int sourceSize = MaterialVertexFormat.SizeOf(vertices.Format);
        for (int i = 0; i < vertexCount; i++)
        {
            int vertex = startVertex + i;
            Vector normal = ReadVector(vertices.Normals, vertex, indexed, sourceSize);
            Span<byte> target = destination[(i * vertexSize)..];
            MemoryMarshal.Write(target, ReadVector(vertices.Positions, vertex, indexed, sourceSize));
            BinaryPrimitives.WriteUInt32LittleEndian(target[colorOffset..], color);

            float u = (normal.X * direction.X + normal.Y * direction.Y + normal.Z * direction.Z + 1.0f) * 0.5f;

            Span<byte> mapCoordinates = target[mapOffset..];
            if (stageCount > 1)
            {
                ReadOnlySpan<byte> source = SourceItem(vertices.MapCoordinates[0], vertex, indexed, sourceSize, 8);
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates, source.IsEmpty ? 0.0f : BinaryPrimitives.ReadSingleLittleEndian(source));
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates[4..], source.IsEmpty ? 0.0f : BinaryPrimitives.ReadSingleLittleEndian(source[4..]));
            }
            if (stageCount > 0)
            {
                int set = 8 * (stageCount - 1);
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates[set..], u);
                BinaryPrimitives.WriteSingleLittleEndian(mapCoordinates[(set + 4)..], scroll);
            }
        }

        pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);

        using ScopedRenderState zWriteEnable = new(pipeline, RenderState.ZWriteEnable, 0);
        using ScopedRenderState cullMode = new(pipeline, RenderState.CullMode, D3D8Values.CullNone);
        PipelineAccess.DrawIndexed(pipeline, primitiveType, acquire.VertexBuffer, acquire.Offset, (uint)vertexCount, IndicesOf(context, startIndex, indexCount));
        return true;
    }

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.DiffuseColor => new(ref diffuseColor),
        Option.DiffuseName => new(ref textures[0].Name),
        Option.DiffuseWrapMode => new(ref textures[0].WrapMode),
        Option.DiffuseAddressU => new(ref textures[0].AddressU),
        Option.DiffuseAddressV => new(ref textures[0].AddressV),
        Option.NomadName => new(ref textures[1].Name),
        Option.NomadWrapMode => new(ref textures[1].WrapMode),
        Option.NomadAddressU => new(ref textures[1].AddressU),
        Option.NomadAddressV => new(ref textures[1].AddressV),
        _ => default,
    };

    private void GetFade(MaterialContext context, out uint color, out float scroll)
    {
        float fade = 1.0f;
        if (RootValue.TryGetFloat(services, context.Instance, out float value))
        {
            fade = value;
        }

        float t = 1.0f - fade;
        float eased;
        if (t < 0.0f)
        {
            eased = 0.0f;
        }
        else if (t >= 1.0f)
        {
            eased = 1.0f;
        }
        else
        {
            eased = (3.0f - (t + t)) * t * t;
        }

        float alpha = 1.0f - eased;
        if (nomadTexture)
        {
            color = (uint)CNumbers.LegacyFtol(alpha * 255.0f) << 24 | 0xFFFFFF;
            scroll = 1.0f - time % ScrollPeriod / ScrollPeriod;
        }
        else
        {
            alpha *= 0.5f;
            color = (uint)CNumbers.LegacyFtol(alpha * 255.0f) << 24 | (stageCount > 0 ? TintTextured : TintUntextured);
            scroll = 1.0f;
        }
    }

    private static Vector ReadVector(in VertexItem item, int vertex, bool indexed, int sourceSize)
    {
        ReadOnlySpan<byte> source = SourceItem(item, vertex, indexed, sourceSize, 12);
        return source.IsEmpty ? default : MemoryMarshal.Read<Vector>(source);
    }

    private static ReadOnlySpan<byte> SourceItem(in VertexItem item, int vertex, bool indexed, int sourceSize, int size)
    {
        long offset;
        if (indexed)
        {
            ReadOnlySpan<uint> indices = item.Indices.Span;
            if ((uint)vertex >= (uint)indices.Length)
            {
                return default;
            }
            offset = (long)item.Stride * indices[vertex];
        }
        else
        {
            offset = (long)vertex * sourceSize;
        }
        ReadOnlySpan<byte> data = item.Data.Span;
        return offset >= 0 && offset + size <= data.Length ? data.Slice((int)offset, size) : default;
    }
}
