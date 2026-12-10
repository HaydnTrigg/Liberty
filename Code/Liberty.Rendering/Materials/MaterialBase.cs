using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials;

public sealed class MaterialTexture
{
    public string? Name;

    public uint Reference = TextureLibrary.InvalidId;

    public TextureFrame Frame;

    public uint WrapMode = MaterialBase.WrapModeDefault;

    public uint AddressU;

    public uint AddressV;

    public bool StaticFrame;
}

public abstract class MaterialBase : IMaterial, IDisposable
{
    public const string TextureNone = "(None)";

    public const uint WrapModeDefault = 4;

    public const uint AddressClamp = 2;

    public const float ColorMax = 10.0f;

    public const float TileRateDefault = 4.0f;

    private static readonly (int AlphaBits, bool HasAlpha)[] PixelFormatAlpha =
    [
        (0, false), (0, false), (0, false), (0, false), (0, false), (4, true), (1, true), (8, true), (0, false), (0, false),
        (1, true), (0, true), (0, true), (0, true), (0, true),
    ];

    private const float FltEpsilon = 1.1920929E-07f;

    private static readonly uint[] ReversedCull = [0, D3D8Values.CullNone, D3D8Values.CullCounterClockwise, D3D8Values.CullClockwise];

    protected RenderPipeline pipeline = null!;

    protected MaterialServices services = null!;

    protected Material material = new() { Ambient = Vector4.One, Diffuse = Vector4.One };

    protected MaterialTexture[] textures = [];

    protected bool alphaBlend;

    protected bool alphaTest;

    private string? name;

    public string Name => name ?? "";

    public abstract string TypeName { get; }

    public abstract uint Flags { get; }

    public virtual uint PassCount => 1;

    public int OptionCount => Options.Length;

    protected virtual MaterialOption[] Options => [];

    public virtual bool Initialize(MaterialServices services)
    {
        this.services = services;
        pipeline = services.Pipeline;
        MaterialOption[] options = Options;
        int count = 0;
        foreach (MaterialOption option in options)
        {
            if (option.Default.Type == MaterialOptionType.TextureName)
            {
                count++;
            }
        }
        textures = new MaterialTexture[count];
        for (int index = 0; index < count; index++)
        {
            textures[index] = new MaterialTexture();
        }
        for (int index = 0; index < options.Length; index++)
        {
            SetMaterialOption(index, options[index], options[index].Default);
        }
        return true;
    }

    public bool Load(UtfArchive archive, UtfEntry directory)
    {
        MaterialOption[] options = Options;
        Span<byte> data = stackalloc byte[16];
        for (int index = 0; index < options.Length; index++)
        {
            MaterialOption option = options[index];
            if ((option.Flags & MaterialOptionFlags.NotPersisted) != 0)
            {
                continue;
            }
            MaterialOptionValue value = new() { Type = option.Default.Type };
            bool loaded = true;
            switch (value.Type)
            {
                case MaterialOptionType.UInt32:
                    loaded = ReadExact(archive, directory, option.Name, data[..4]);
                    value.UInt = BinaryPrimitives.ReadUInt32LittleEndian(data);
                    break;
                case MaterialOptionType.Float:
                case MaterialOptionType.Float3:
                case MaterialOptionType.Float4:
                {
                    int count = value.Type == MaterialOptionType.Float ? 1 : value.Type == MaterialOptionType.Float3 ? 3 : 4;
                    data.Clear();
                    loaded = ReadExact(archive, directory, option.Name, data[..(count * 4)]);
                    value.Floats = new Vector4(BinaryPrimitives.ReadSingleLittleEndian(data), BinaryPrimitives.ReadSingleLittleEndian(data[4..]),
                        BinaryPrimitives.ReadSingleLittleEndian(data[8..]), BinaryPrimitives.ReadSingleLittleEndian(data[12..]));
                    break;
                }
                case MaterialOptionType.String:
                case MaterialOptionType.TextureName:
                    loaded = ReadString(archive, directory, option.Name, out value.Text);
                    break;
                case MaterialOptionType.WrapMode:
                    loaded = ReadExact(archive, directory, option.Name, data[..4]);
                    value.UInt = (uint)data[0] >> 4;
                    break;
                case MaterialOptionType.AddressMode:
                {
                    loaded = ReadExact(archive, directory, option.Name, data[..4]);
                    uint flags = BinaryPrimitives.ReadUInt32LittleEndian(data);
                    value.UInt = IsAddressV(option) ? (flags >> 2) & 3 : flags & 3;
                    break;
                }
            }
            if (loaded)
            {
                SetMaterialOption(index, option, value);
            }
        }
        return true;
    }

    public virtual bool Verify(uint maxPasses, float maxDetailLevel)
    {
        VerifyTextures();
        Apply(null);
        GraphicsResult result = pipeline.VerifyState();
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public virtual bool Update(float seconds)
    {
        foreach (MaterialTexture texture in textures)
        {
            if (texture.Reference == TextureLibrary.InvalidId)
            {
                texture.Frame.Texture = 0;
            }
            else if (!texture.StaticFrame)
            {
                GetReferenceFrame(texture, TextureLibrary.FrameCurrent);
            }
        }
        return true;
    }

    public virtual bool Apply(MaterialContext? context)
    {
        pipeline.SetMaterial(material);
        SetColorVertex(context, true);
        return true;
    }

    public virtual bool Unapply(MaterialContext? context)
    {
        SetColorVertex(context, false);
        return true;
    }

    public virtual bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags) =>
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;

    public void SetName(string name) => this.name = MaterialLibrary.LowerName(name);

    public bool GetOption(int index, out MaterialOption option)
    {
        MaterialOption[] options = Options;
        option = (uint)index < (uint)options.Length ? options[index] : default;
        return (uint)index < (uint)options.Length;
    }

    public bool GetOptionValue(int index, out MaterialOptionValue value)
    {
        value = default;
        MaterialOption[] options = Options;
        if ((uint)index >= (uint)options.Length)
        {
            return false;
        }
        value.Type = options[index].Default.Type;
        return GetOptionSlot(index).Read(ref value);
    }

    public bool SetOptionValue(int index, in MaterialOptionValue value)
    {
        MaterialOption[] options = Options;
        if ((uint)index >= (uint)options.Length || !ValidateOption(index, options[index], value))
        {
            return false;
        }
        SetMaterialOption(index, options[index], value);
        return true;
    }

    public virtual void Dispose()
    {
        foreach (MaterialTexture texture in textures)
        {
            DisconnectTexture(texture);
        }
        GC.SuppressFinalize(this);
    }

    protected virtual OptionSlot GetOptionSlot(int index) => default;

    protected virtual bool SetMaterialOption(int index, in MaterialOption option, in MaterialOptionValue value)
    {
        GetOptionSlot(index).Write(value);
        if (option.Name == "Dc")
        {
            material.Ambient = material.Diffuse;
            return true;
        }
        return option.Name != "Oc" || UpdateAlphaFlags();
    }

    protected virtual bool ValidateOption(int index, in MaterialOption option, in MaterialOptionValue value)
    {
        if (value.Type != option.Default.Type)
        {
            return false;
        }
        int components = value.Type switch
        {
            MaterialOptionType.Float => 1,
            MaterialOptionType.Float3 => 3,
            MaterialOptionType.Float4 => 4,
            _ => 0,
        };
        for (int component = 0; component < components; component++)
        {
            float given = value.Floats[component];
            if (!(option.Maximum.Floats[component] + FltEpsilon > given && option.Minimum.Floats[component] - FltEpsilon < given))
            {
                return false;
            }
        }
        return true;
    }

    protected static MaterialOption FloatOption(MaterialOptionType type, uint flags, string name, string description, Vector4 defaultValue, Vector4 minimum, Vector4 maximum) =>
        new(flags, name, description, FloatValue(type, defaultValue), FloatValue(type, minimum), FloatValue(type, maximum));

    protected static MaterialOption FloatOption(MaterialOptionType type, uint flags, string name, string description, float defaultValue, float minimum, float maximum) =>
        FloatOption(type, flags, name, description, new Vector4(defaultValue), new Vector4(minimum), new Vector4(maximum));

    protected static MaterialOption UIntOption(MaterialOptionType type, uint flags, string name, string description, uint defaultValue, uint minimum, uint maximum) =>
        new(flags, name, description, new MaterialOptionValue { Type = type, UInt = defaultValue }, new MaterialOptionValue { Type = type, UInt = minimum },
            new MaterialOptionValue { Type = type, UInt = maximum });

    protected static MaterialOption TextureNameOption(string name, string description) =>
        new(0, name, description, new MaterialOptionValue { Type = MaterialOptionType.TextureName, Text = TextureNone },
            new MaterialOptionValue { Type = MaterialOptionType.TextureName }, new MaterialOptionValue { Type = MaterialOptionType.TextureName });

    protected static MaterialOption WrapModeOption(string name, string description, uint defaultValue = WrapModeDefault) =>
        UIntOption(MaterialOptionType.WrapMode, 0, name, description, defaultValue, 0, 0);

    protected static MaterialOption AddressModeOption(uint flags, string name, string description, uint defaultValue = 0) =>
        UIntOption(MaterialOptionType.AddressMode, flags, name, description, defaultValue, 0, 0);

    private static MaterialOptionValue FloatValue(MaterialOptionType type, Vector4 values) => new()
    {
        Type = type,
        Floats = type switch
        {
            MaterialOptionType.Float => new Vector4(values.X, 0, 0, 0),
            MaterialOptionType.Float3 => new Vector4(values.X, values.Y, values.Z, 0),
            _ => values,
        },
    };

    private static bool IsAddressV(in MaterialOption option) =>
        (option.Flags & MaterialOptionFlags.AddressU) == 0 && (option.Flags & MaterialOptionFlags.AddressV) != 0;

    private static bool ReadExact(UtfArchive archive, UtfEntry directory, string fileName, Span<byte> buffer) =>
        archive.Find(fileName, directory) is UtfEntry file && !file.IsDirectory && archive.Read(file, buffer, 0) == buffer.Length;

    private static bool ReadString(UtfArchive archive, UtfEntry directory, string fileName, out string? text)
    {
        text = null;
        if (archive.Find(fileName, directory) is not UtfEntry file || file.IsDirectory)
        {
            return false;
        }
        byte[] buffer = new byte[file.Size];
        if (archive.Read(file, buffer, 0) != buffer.Length)
        {
            return false;
        }
        int end = Array.IndexOf(buffer, (byte)0);
        text = Encoding.Latin1.GetString(buffer, 0, end < 0 ? buffer.Length : end);
        return true;
    }

    protected virtual void VerifyTextures()
    {
        TextureLibrary? library = services.Textures;
        foreach (MaterialTexture texture in textures)
        {
            uint oldReference = texture.Reference;
            bool found = true;
            texture.Frame.Texture = 0;
            texture.Reference = TextureLibrary.InvalidId;
            texture.StaticFrame = true;
            if (texture.Name != null)
            {
                if (library == null || library.GetTextureIdByCrc(NameCrc.Compute(texture.Name), true, out uint id) < GraphicsResult.Ok)
                {
                    found = texture.Name == TextureNone;
                }
                else
                {
                    library.GetFrameCount(id, out uint frameCount);
                    texture.StaticFrame = frameCount == 1;
                    GraphicsResult added = library.AddReference(id, true, out texture.Reference);
                    if (added >= GraphicsResult.Ok && texture.StaticFrame)
                    {
                        GetReferenceFrame(texture, 0);
                    }
                    library.ReleaseTexture(id);
                }
            }
            if (oldReference != TextureLibrary.InvalidId)
            {
                library?.ReleaseReference(oldReference);
            }
            if (!found)
            {
                Log.Notice($"texture verify failed: {name ?? "(null)"}: {texture.Name}");
            }
        }
        UpdateAlphaFlags();
    }

    protected bool UpdateAlphaFlags()
    {
        alphaBlend = material.Diffuse.W < 1.0f;
        alphaTest = false;
        if (alphaBlend || textures.Length == 0 || textures[0].Frame.Texture == 0)
        {
            return alphaBlend;
        }
        if (services.Textures is not TextureLibrary library || library.GetPipelineTextureFormat(textures[0].Frame.Texture, out PixelFormat format) < GraphicsResult.Ok)
        {
            return alphaBlend;
        }
        (int alphaBits, bool hasAlpha) = PixelFormatAlpha[format <= PixelFormat.Dxt5 ? (int)format : 0];
        alphaTest = alphaBits == 1;
        bool compressed = format is >= PixelFormat.Dxt1 and <= PixelFormat.Dxt5;
        alphaBlend = !alphaTest && (compressed || hasAlpha);
        return alphaBlend;
    }

    protected void DisconnectTexture(MaterialTexture texture)
    {
        if (texture.Reference != TextureLibrary.InvalidId)
        {
            services.Textures?.ReleaseReference(texture.Reference);
            texture.Reference = TextureLibrary.InvalidId;
        }
    }

    private void GetReferenceFrame(MaterialTexture texture, uint frame)
    {
        if (services.Textures?.GetReferenceFrame(texture.Reference, frame, out TextureFrame found) == GraphicsResult.Ok)
        {
            texture.Frame = found;
        }
    }

    protected void SetRenderStates(ReadOnlySpan<(RenderState State, uint Value)> states) => MaterialStates.SetRenderStates(pipeline, states);

    protected void SetStageStates(uint stage, ReadOnlySpan<(StageState State, uint Value)> states) => MaterialStates.SetStageStates(pipeline, stage, states);

    protected void SetStageTexture(uint stage, MaterialTexture texture)
    {
        pipeline.SetTexture(stage, texture.Frame.Texture);
        uint set = texture.WrapMode >= WrapModeDefault ? texture.WrapMode - WrapModeDefault : 0;
        pipeline.SetStageState(stage, StageState.TextureCoordinateIndex, set);
        pipeline.SetStageState(stage, StageState.AddressU, texture.AddressU + 1);
        pipeline.SetStageState(stage, StageState.AddressV, texture.AddressV + 1);
    }

    protected void SetStageTileRate(uint stage, float tileRate)
    {
        pipeline.SetStageState(stage, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount2);
        Span<float> transform = stackalloc float[16];
        transform.Clear();
        transform[0] = tileRate;
        transform[5] = tileRate;
        PipelineAccess.SetTextureTransform(pipeline, stage, transform);
    }

    protected void ResetDetailStage()
    {
        SetStageStates(1, MaterialStates.StageDisable);
        pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        pipeline.SetStageState(1, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 1);
    }

    protected void SetColorVertex(MaterialContext? context, bool enable)
    {
        if (context?.Vertices is VertexBufferDescription vertices && !vertices.Colors.Data.IsEmpty)
        {
            pipeline.SetRenderState(RenderState.ColorVertex, enable ? 1u : 0u);
        }
    }

    protected GraphicsResult Draw(MaterialContext context, uint type, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags)
    {
        if ((flags & MaterialRenderFlags.Prebound) != 0)
        {
            uint baseIndex = context.IndexBuffer?.BaseIndex ?? 0;
            GraphicsResult drawn = pipeline.DrawSelected(type, (uint)startVertex, (uint)vertexCount, (uint)startIndex + baseIndex, (uint)indexCount);
            if (drawn >= GraphicsResult.Ok)
            {
                return drawn;
            }
        }

        ReadOnlySpan<ushort> indices = IndicesOf(context, startIndex, indexCount);
        GraphicsResult result = GraphicsResult.Failed;
        if (context.VertexBuffer is MaterialVertexBuffer buffer)
        {
            result = PipelineAccess.DrawIndexed(pipeline, type, buffer.Handle, (uint)startVertex + buffer.BaseVertex, (uint)vertexCount, indices);
        }
        if (result >= GraphicsResult.Ok || context.Vertices == null || vertexCount == 0 || indexCount == 0)
        {
            return result;
        }

        result = PipelineAccess.AcquireVertices(pipeline, context.Vertices, startVertex, vertexCount, out VertexAcquire acquired);
        if (result < GraphicsResult.Ok)
        {
            return result;
        }
        return PipelineAccess.DrawIndexed(pipeline, type, acquired.VertexBuffer, acquired.Offset, (uint)vertexCount, indices);
    }

    protected GraphicsResult DrawTwoSided(MaterialContext context, uint type, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags)
    {
        GraphicsResult result = Draw(context, type, startVertex, vertexCount, startIndex, indexCount, flags);
        if (result < GraphicsResult.Ok || context.Vertices == null)
        {
            return result;
        }
        return DrawBackFaces(context, type, startVertex, vertexCount, startIndex, indexCount);
    }

    protected GraphicsResult DrawAlphaTested(MaterialContext context, uint type, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags)
    {
        bool test = alphaTest && (flags & MaterialRenderFlags.NoAlphaTest) == 0;
        uint oldReference = 0;
        uint oldFunction = 0;
        uint oldEnable = 0;
        if (test)
        {
            pipeline.GetRenderState(RenderState.AlphaReference, out oldReference);
            pipeline.SetRenderState(RenderState.AlphaReference, 128);
            pipeline.GetRenderState(RenderState.AlphaFunction, out oldFunction);
            pipeline.SetRenderState(RenderState.AlphaFunction, D3D8Values.CompareGreater);
            pipeline.GetRenderState(RenderState.AlphaTestEnable, out oldEnable);
            pipeline.SetRenderState(RenderState.AlphaTestEnable, 1);
        }
        GraphicsResult result = Draw(context, type, startVertex, vertexCount, startIndex, indexCount, flags);
        if (test)
        {
            pipeline.SetRenderState(RenderState.AlphaReference, oldReference);
            pipeline.SetRenderState(RenderState.AlphaFunction, oldFunction);
            pipeline.SetRenderState(RenderState.AlphaTestEnable, oldEnable);
        }
        return result;
    }

    protected GraphicsResult DrawBackFaces(MaterialContext context, uint type, int startVertex, int vertexCount, int startIndex, int indexCount)
    {
        VertexBufferDescription vertices = context.Vertices!;
        GraphicsResult result = pipeline.AcquireVertexBuffer(vertices.Format, (uint)vertexCount, out VertexAcquire acquired);
        if (result < GraphicsResult.Ok)
        {
            return result;
        }
        Span<byte> copied = PipelineAccess.CopyVertices(acquired, vertices, startVertex, vertexCount);
        if ((vertices.Format & VertexFormat.Normal) != 0)
        {
            int vertexSize = MaterialVertexFormat.SizeOf(acquired.VertexFormat);
            int positionSize = vertexSize - MaterialVertexFormat.SizeOf(acquired.VertexFormat & ~0xEu);
            VertexItem normals = vertices.Normals;
            ReadOnlySpan<byte> source = normals.Data.Span;
            ReadOnlySpan<uint> sourceIndices = normals.Indices.Span;
            bool indexed = (vertices.Flags & VertexBufferDescription.Indexed) != 0;
            int sourceSize = MaterialVertexFormat.SizeOf(vertices.Format);
            for (int vertex = 0; vertex < vertexCount; vertex++)
            {
                long from;
                if (indexed)
                {
                    if (startVertex + vertex >= sourceIndices.Length)
                    {
                        continue;
                    }
                    from = (long)normals.Stride * sourceIndices[startVertex + vertex];
                }
                else
                {
                    from = (long)(startVertex + vertex) * sourceSize;
                }
                int to = vertex * vertexSize + positionSize;
                if (from + 12 > source.Length || to + 12 > copied.Length)
                {
                    continue;
                }
                for (int component = 0; component < 3; component++)
                {
                    float value = BinaryPrimitives.ReadSingleLittleEndian(source[((int)from + component * 4)..]);
                    BinaryPrimitives.WriteSingleLittleEndian(copied[(to + component * 4)..], -value);
                }
            }
        }
        pipeline.ReleaseVertexBuffer(acquired.VertexBuffer);

        pipeline.GetRenderState(RenderState.CullMode, out uint cullMode);
        pipeline.SetRenderState(RenderState.CullMode, ReversedCull[cullMode & 3]);
        result = PipelineAccess.DrawIndexed(pipeline, type, acquired.VertexBuffer, acquired.Offset, (uint)vertexCount, IndicesOf(context, startIndex, indexCount));
        pipeline.SetRenderState(RenderState.CullMode, cullMode);
        return result;
    }

    protected static ReadOnlySpan<ushort> IndicesOf(MaterialContext context, int startIndex, int indexCount)
    {
        ReadOnlySpan<ushort> indices = context.Indices.Span;
        return startIndex >= 0 && indexCount >= 0 && startIndex + indexCount <= indices.Length ? indices.Slice(startIndex, indexCount) : default;
    }

    protected readonly ref struct OptionSlot
    {
        private readonly ref uint word;
        private readonly ref float number;
        private readonly ref Vector4 color;
        private readonly ref string? text;
        private readonly ref object? component;

        public OptionSlot(ref uint value) => word = ref value;

        public OptionSlot(ref float value) => number = ref value;

        public OptionSlot(ref Vector4 value) => color = ref value;

        public OptionSlot(ref string? value) => text = ref value;

        public OptionSlot(ref object? value) => component = ref value;

        public void Write(in MaterialOptionValue value)
        {
            switch (value.Type)
            {
                case MaterialOptionType.UInt32:
                case MaterialOptionType.WrapMode:
                case MaterialOptionType.AddressMode:
                case MaterialOptionType.UInt32Ex:
                    if (!Unsafe.IsNullRef(ref word))
                    {
                        word = value.UInt;
                    }
                    break;
                case MaterialOptionType.Float:
                    if (!Unsafe.IsNullRef(ref number))
                    {
                        number = value.Floats.X;
                    }
                    break;
                case MaterialOptionType.Float3:
                case MaterialOptionType.Float4:
                    if (!Unsafe.IsNullRef(ref color))
                    {
                        color = value.Type == MaterialOptionType.Float4 ? value.Floats : new Vector4(value.Floats.X, value.Floats.Y, value.Floats.Z, color.W);
                    }
                    break;
                case MaterialOptionType.String:
                case MaterialOptionType.TextureName:
                    if (!Unsafe.IsNullRef(ref text))
                    {
                        text = value.Text;
                    }
                    break;
                case MaterialOptionType.Component:
                    if (!Unsafe.IsNullRef(ref component))
                    {
                        component = value.Component;
                    }
                    break;
            }
        }

        public bool Read(ref MaterialOptionValue value)
        {
            switch (value.Type)
            {
                case MaterialOptionType.UInt32:
                case MaterialOptionType.WrapMode:
                case MaterialOptionType.AddressMode:
                case MaterialOptionType.UInt32Ex:
                    if (Unsafe.IsNullRef(ref word))
                    {
                        return false;
                    }
                    value.UInt = word;
                    return true;
                case MaterialOptionType.Float:
                    if (Unsafe.IsNullRef(ref number))
                    {
                        return false;
                    }
                    value.Floats.X = number;
                    return true;
                case MaterialOptionType.Float3:
                case MaterialOptionType.Float4:
                    if (Unsafe.IsNullRef(ref color))
                    {
                        return false;
                    }
                    value.Floats = value.Type == MaterialOptionType.Float4 ? color : new Vector4(color.X, color.Y, color.Z, 0);
                    return true;
                case MaterialOptionType.String:
                case MaterialOptionType.TextureName:
                    if (Unsafe.IsNullRef(ref text))
                    {
                        return false;
                    }
                    value.Text = text;
                    return true;
                case MaterialOptionType.Component:
                    if (Unsafe.IsNullRef(ref component))
                    {
                        return false;
                    }
                    value.Component = component;
                    return true;
            }
            return !Unsafe.IsNullRef(ref word) || !Unsafe.IsNullRef(ref number) || !Unsafe.IsNullRef(ref color) || !Unsafe.IsNullRef(ref text) || !Unsafe.IsNullRef(ref component);
        }
    }
}
