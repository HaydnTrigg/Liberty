using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

public abstract class MaterialBase : IMaterial, IDisposable
{
    public const string TextureNone = "(None)";

    public const uint WrapModeDefault = 4;

    public const float ColorMax = 10.0f;

    public const float TileRateDefault = 4.0f;

    private static readonly (int AlphaBits, bool HasAlpha)[] s_pixelFormatAlpha =
    [
        (0, false), (0, false), (0, false), (0, false), (0, false), (4, true), (1, true), (8, true), (0, false), (0, false),
        (1, true), (0, true), (0, true), (0, true), (0, true),
    ];

    private const float FltEpsilon = 1.1920929E-07f;

    private const uint FirstFrame = 0;

    private static readonly CullMode[] s_reversedCull = [default, CullMode.None, CullMode.CounterClockwise, CullMode.Clockwise];

    protected RenderPipeline Pipeline
    {
        get => field ?? throw new InvalidOperationException("The material is not initialized.");
        private set;
    }

    protected MaterialServices Services
    {
        get => field ?? throw new InvalidOperationException("The material is not initialized.");
        private set;
    }

    protected Material Material = new() { Ambient = Vector4.One, Diffuse = Vector4.One };

    protected MaterialTexture[] Textures = [];

    protected bool AlphaBlend;

    protected bool AlphaTest;

    private string? _name;

    public string Name => _name ?? "";

    public abstract string TypeName { get; }

    public virtual bool IsTranslucent => AlphaBlend;

    public virtual bool DrawsOpacityPass => true;

    public virtual bool IsTwoSided => false;

    public virtual bool AppliesPerPrimitive => false;

    public virtual uint PassCount => 1;

    public int OptionCount => Options.Length;

    protected virtual MaterialOption[] Options => [];

    public virtual bool Initialize(MaterialServices services)
    {
        this.Services = services;
        Pipeline = services.Pipeline;
        MaterialOption[] options = Options;
        int count = 0;
        foreach (MaterialOption option in options)
        {
            if (option.Default.Type == MaterialOptionType.TextureName)
            {
                count++;
            }
        }
        Textures = new MaterialTexture[count];
        for (int index = 0; index < count; index++)
        {
            Textures[index] = new MaterialTexture();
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
        Span<byte> data = new byte[16];
        for (int index = 0; index < options.Length; index++)
        {
            MaterialOption option = options[index];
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
                    value.UInt = option.IsAddressV ? (flags >> 2) & 3 : flags & 3;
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
        GraphicsResult result = Pipeline.VerifyState();
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public virtual bool Update(float seconds)
    {
        foreach (MaterialTexture texture in Textures)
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
        Pipeline.SetMaterial(Material);
        SetColorVertex(context, true);
        return true;
    }

    public virtual bool Unapply(MaterialContext? context)
    {
        SetColorVertex(context, false);
        return true;
    }

    public virtual bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options) =>
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options) >= GraphicsResult.Ok;

    public void SetName(string name) => _name = MaterialLibrary.LowerName(name);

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
        if ((uint)index >= (uint)options.Length || !ValidateOption(options[index], value))
        {
            return false;
        }
        SetMaterialOption(index, options[index], value);
        return true;
    }

    public virtual void Dispose()
    {
        foreach (MaterialTexture texture in Textures)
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
            Material.Ambient = Material.Diffuse;
            return true;
        }
        return option.Name != "Oc" || UpdateAlphaFlags();
    }

    protected virtual bool ValidateOption(in MaterialOption option, in MaterialOptionValue value)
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

    protected static MaterialOption FloatOption(MaterialOptionType type, string name, string description, Vector4 defaultValue, Vector4 minimum, Vector4 maximum) =>
        new(name, description, FloatValue(type, defaultValue), FloatValue(type, minimum), FloatValue(type, maximum));

    protected static MaterialOption FloatOption(MaterialOptionType type, string name, string description, float defaultValue, float minimum, float maximum) =>
        FloatOption(type, name, description, new Vector4(defaultValue), new Vector4(minimum), new Vector4(maximum));

    protected static MaterialOption UIntOption(MaterialOptionType type, string name, string description, uint defaultValue, uint minimum, uint maximum) =>
        new(name, description, new MaterialOptionValue { Type = type, UInt = defaultValue }, new MaterialOptionValue { Type = type, UInt = minimum },
            new MaterialOptionValue { Type = type, UInt = maximum });

    protected static MaterialOption TextureNameOption(string name, string description) =>
        new(name, description, new MaterialOptionValue { Type = MaterialOptionType.TextureName, Text = TextureNone },
            new MaterialOptionValue { Type = MaterialOptionType.TextureName }, new MaterialOptionValue { Type = MaterialOptionType.TextureName });

    protected static MaterialOption WrapModeOption(string name, string description, uint defaultValue = WrapModeDefault) =>
        UIntOption(MaterialOptionType.WrapMode, name, description, defaultValue, 0, 0);

    protected static MaterialOption AddressUOption(string name, string description, TextureAddress defaultAddress = TextureAddress.Wrap) =>
        UIntOption(MaterialOptionType.AddressMode, name, description, AddressOptionValue(defaultAddress), 0, 0);

    protected static MaterialOption AddressVOption(string name, string description, TextureAddress defaultAddress = TextureAddress.Wrap) =>
        AddressUOption(name, description, defaultAddress) with { IsAddressV = true };

    private static uint AddressOptionValue(TextureAddress address) => (uint)address - 1;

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
        TextureLibrary? library = Services.Textures;
        foreach (MaterialTexture texture in Textures)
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
                        GetReferenceFrame(texture, FirstFrame);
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
                Log.Notice($"texture verify failed: {_name ?? "(null)"}: {texture.Name}");
            }
        }
        UpdateAlphaFlags();
    }

    protected bool UpdateAlphaFlags()
    {
        AlphaBlend = Material.Diffuse.W < 1.0f;
        AlphaTest = false;
        if (AlphaBlend || Textures.Length == 0 || Textures[0].Frame.Texture == 0)
        {
            return AlphaBlend;
        }
        if (Services.Textures is not TextureLibrary library || library.GetPipelineTextureFormat(Textures[0].Frame.Texture, out PixelFormat format) < GraphicsResult.Ok)
        {
            return AlphaBlend;
        }
        (int alphaBits, bool hasAlpha) = s_pixelFormatAlpha[format <= PixelFormat.Dxt5 ? (int)format : 0];
        AlphaTest = alphaBits == 1;
        bool compressed = format is >= PixelFormat.Dxt1 and <= PixelFormat.Dxt5;
        AlphaBlend = !AlphaTest && (compressed || hasAlpha);
        return AlphaBlend;
    }

    protected void DisconnectTexture(MaterialTexture texture)
    {
        if (texture.Reference != TextureLibrary.InvalidId)
        {
            Services.Textures?.ReleaseReference(texture.Reference);
            texture.Reference = TextureLibrary.InvalidId;
        }
    }

    private void GetReferenceFrame(MaterialTexture texture, uint frame)
    {
        if (Services.Textures?.GetReferenceFrame(texture.Reference, frame, out TextureFrame found) == GraphicsResult.Ok)
        {
            texture.Frame = found;
        }
    }

    protected void SetRenderStates(ReadOnlySpan<(RenderState State, StateValue Value)> states) => MaterialStates.SetRenderStates(Pipeline, states);

    protected void SetStageStates(uint stage, ReadOnlySpan<(StageState State, StateValue Value)> states) => MaterialStates.SetStageStates(Pipeline, stage, states);

    protected void SetStageTexture(uint stage, MaterialTexture texture)
    {
        Pipeline.SetTexture(stage, texture.Frame.Texture);
        uint set = texture.WrapMode >= WrapModeDefault ? texture.WrapMode - WrapModeDefault : 0;
        Pipeline.SetTextureCoordinateIndex(stage, set);
        Pipeline.SetTextureAddressU(stage, texture.AddressU);
        Pipeline.SetTextureAddressV(stage, texture.AddressV);
    }

    protected void SetStageTileRate(uint stage, float tileRate)
    {
        Pipeline.SetTextureTransformFlags(stage, TextureTransformFlags.Count2);
        Span<float> transform = new float[16];
        transform.Clear();
        transform[0] = tileRate;
        transform[5] = tileRate;
        Pipeline.SetTextureTransform(stage, transform);
    }

    protected void ResetDetailStage()
    {
        SetStageStates(1, MaterialStates.StageDisable);
        Pipeline.SetTextureTransformFlags(0, TextureTransformFlags.Disable);
        Pipeline.SetTextureTransformFlags(1, TextureTransformFlags.Disable);
        Pipeline.SetTextureCoordinateIndex(1, 1);
    }

    protected void SetColorVertex(MaterialContext? context, bool enable)
    {
        if (context?.Vertices is VertexBufferDescription vertices && !vertices.Colors.Data.IsEmpty)
        {
            Pipeline.SetColorVertex(enable);
        }
    }

    protected GraphicsResult Draw(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (options.Prebound)
        {
            uint baseIndex = context.IndexBuffer?.BaseIndex ?? 0;
            GraphicsResult drawn = Pipeline.DrawSelected(type, (uint)startIndex + baseIndex, (uint)indexCount);
            if (drawn >= GraphicsResult.Ok)
            {
                return drawn;
            }
        }

        ReadOnlySpan<ushort> indices = IndicesOf(context, startIndex, indexCount);
        GraphicsResult result = GraphicsResult.Failed;
        if (context.VertexBuffer is MaterialVertexBuffer buffer)
        {
            result = Pipeline.DrawIndexedVertices(type, buffer.Handle, (uint)startVertex + buffer.BaseVertex, (uint)vertexCount, indices);
        }
        if (result >= GraphicsResult.Ok || context.Vertices == null || vertexCount == 0 || indexCount == 0)
        {
            return result;
        }

        result = Pipeline.AcquireVertices(context.Vertices, startVertex, vertexCount, out VertexAcquire acquired);
        if (result < GraphicsResult.Ok)
        {
            return result;
        }
        return Pipeline.DrawIndexedVertices(type, acquired.VertexBuffer, acquired.Offset, (uint)vertexCount, indices);
    }

    protected GraphicsResult DrawTwoSided(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        GraphicsResult result = Draw(context, type, startVertex, vertexCount, startIndex, indexCount, options);
        if (result < GraphicsResult.Ok || context.Vertices == null)
        {
            return result;
        }
        return DrawBackFaces(context, type, startVertex, vertexCount, startIndex, indexCount);
    }

    protected GraphicsResult DrawAlphaTested(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        bool test = AlphaTest && !options.NoAlphaTest;
        StateValue oldReference = default;
        StateValue oldFunction = default;
        StateValue oldEnable = default;
        if (test)
        {
            Pipeline.GetRenderState(RenderState.AlphaReference, out oldReference);
            Pipeline.SetAlphaReference(128);
            Pipeline.GetRenderState(RenderState.AlphaFunction, out oldFunction);
            Pipeline.SetAlphaFunction(CompareFunction.Greater);
            Pipeline.GetRenderState(RenderState.AlphaTestEnable, out oldEnable);
            Pipeline.SetAlphaTestEnable(true);
        }
        GraphicsResult result = Draw(context, type, startVertex, vertexCount, startIndex, indexCount, options);
        if (test)
        {
            Pipeline.SetRenderState(RenderState.AlphaReference, oldReference);
            Pipeline.SetRenderState(RenderState.AlphaFunction, oldFunction);
            Pipeline.SetRenderState(RenderState.AlphaTestEnable, oldEnable);
        }
        return result;
    }

    protected GraphicsResult DrawBackFaces(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount)
    {
        VertexBufferDescription vertices = context.RequiredVertices;
        GraphicsResult result = Pipeline.AcquireVertexBuffer(vertices.Format, (uint)vertexCount, out VertexAcquire acquired);
        if (result < GraphicsResult.Ok)
        {
            return result;
        }
        Span<byte> copied = PipelineExtensions.CopyVertices(acquired, vertices, startVertex, vertexCount);
        if ((vertices.Format & VertexFormat.Normal) != 0)
        {
            int vertexSize = MaterialVertexFormat.SizeOf(acquired.VertexFormat);
            int positionSize = vertexSize - MaterialVertexFormat.SizeOf(acquired.VertexFormat & ~VertexFormat.PositionKindMask);
            VertexItem normals = vertices.Normals;
            ReadOnlySpan<byte> source = normals.Data.Span;
            ReadOnlySpan<uint> sourceIndices = normals.Indices.Span;
            bool indexed = vertices.IsIndexed;
            int sourceSize = MaterialVertexFormat.SizeOf(vertices.Format);
            for (int vertex = 0; vertex < vertexCount; vertex++)
            {
                long sourceOffset;
                if (indexed)
                {
                    if (startVertex + vertex >= sourceIndices.Length)
                    {
                        continue;
                    }
                    sourceOffset = (long)normals.Stride * sourceIndices[startVertex + vertex];
                }
                else
                {
                    sourceOffset = (long)(startVertex + vertex) * sourceSize;
                }
                int copyOffset = vertex * vertexSize + positionSize;
                if (sourceOffset + 12 > source.Length || copyOffset + 12 > copied.Length)
                {
                    continue;
                }
                for (int component = 0; component < 3; component++)
                {
                    float value = BinaryPrimitives.ReadSingleLittleEndian(source[((int)sourceOffset + component * 4)..]);
                    BinaryPrimitives.WriteSingleLittleEndian(copied[(copyOffset + component * 4)..], -value);
                }
            }
        }
        Pipeline.ReleaseVertexBuffer(acquired.VertexBuffer);

        Pipeline.GetRenderState(RenderState.CullMode, out StateValue cullMode);
        Pipeline.SetCullMode(s_reversedCull[cullMode.Number & 3]);
        result = Pipeline.DrawIndexedVertices(type, acquired.VertexBuffer, acquired.Offset, (uint)vertexCount, IndicesOf(context, startIndex, indexCount));
        Pipeline.SetRenderState(RenderState.CullMode, cullMode);
        return result;
    }

    protected static ReadOnlySpan<ushort> IndicesOf(MaterialContext context, int startIndex, int indexCount)
    {
        ReadOnlySpan<ushort> indices = context.Indices.Span;
        return startIndex >= 0 && indexCount >= 0 && startIndex + indexCount <= indices.Length ? indices.Slice(startIndex, indexCount) : default;
    }

    protected readonly ref struct OptionSlot
    {
        private readonly SlotKind _kind;
        private readonly ref uint _word;
        private readonly ref float _number;
        private readonly ref Vector4 _color;
        private readonly ref string? _text;
        private readonly ref TextureAddress _address;

        public OptionSlot(ref uint value)
        {
            _word = ref value;
            _kind = SlotKind.Word;
        }

        public OptionSlot(ref TextureAddress value)
        {
            _address = ref value;
            _kind = SlotKind.Address;
        }

        public OptionSlot(ref float value)
        {
            _number = ref value;
            _kind = SlotKind.Number;
        }

        public OptionSlot(ref Vector4 value)
        {
            _color = ref value;
            _kind = SlotKind.Color;
        }

        public OptionSlot(ref string? value)
        {
            _text = ref value;
            _kind = SlotKind.Text;
        }

        private enum SlotKind
        {
            None,
            Word,
            Number,
            Color,
            Text,
            Address,
        }

        public void Write(in MaterialOptionValue value)
        {
            switch (value.Type)
            {
                case MaterialOptionType.UInt32:
                case MaterialOptionType.WrapMode:
                case MaterialOptionType.AddressMode:
                case MaterialOptionType.UInt32Ex:
                    if (_kind == SlotKind.Word)
                    {
                        _word = value.UInt;
                    }
                    else if (_kind == SlotKind.Address)
                    {
                        _address = (TextureAddress)(value.UInt + 1);
                    }
                    break;
                case MaterialOptionType.Float:
                    if (_kind == SlotKind.Number)
                    {
                        _number = value.Floats.X;
                    }
                    break;
                case MaterialOptionType.Float3:
                case MaterialOptionType.Float4:
                    if (_kind == SlotKind.Color)
                    {
                        _color = value.Type == MaterialOptionType.Float4 ? value.Floats : new Vector4(value.Floats.X, value.Floats.Y, value.Floats.Z, _color.W);
                    }
                    break;
                case MaterialOptionType.String:
                case MaterialOptionType.TextureName:
                    if (_kind == SlotKind.Text)
                    {
                        _text = value.Text;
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
                    if (_kind == SlotKind.Address)
                    {
                        value.UInt = AddressOptionValue(_address);
                        return true;
                    }
                    if (_kind != SlotKind.Word)
                    {
                        return false;
                    }
                    value.UInt = _word;
                    return true;
                case MaterialOptionType.Float:
                    if (_kind != SlotKind.Number)
                    {
                        return false;
                    }
                    value.Floats.X = _number;
                    return true;
                case MaterialOptionType.Float3:
                case MaterialOptionType.Float4:
                    if (_kind != SlotKind.Color)
                    {
                        return false;
                    }
                    value.Floats = value.Type == MaterialOptionType.Float4 ? _color : new Vector4(_color.X, _color.Y, _color.Z, 0);
                    return true;
                case MaterialOptionType.String:
                case MaterialOptionType.TextureName:
                    if (_kind != SlotKind.Text)
                    {
                        return false;
                    }
                    value.Text = _text;
                    return true;
            }
            return _kind != SlotKind.None;
        }
    }
}
