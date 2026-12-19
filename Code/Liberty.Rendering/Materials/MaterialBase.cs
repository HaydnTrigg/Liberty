using System;
using System.Buffers.Binary;
using System.Numerics;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

public abstract class MaterialBase : IDisposable
{
    public const string TextureNone = "(None)";

    public const uint WrapModeDefault = 4;

    public const float TileRateDefault = 4.0f;

    protected MaterialBase(params MaterialTexture[] textures) => Textures = textures;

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

    protected readonly MaterialTexture[] Textures;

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

    public virtual float Opacity => 1.0f;

    public virtual MaterialTexture? DiffuseTexture => null;

    public bool IsBatched => Batcher != null;

    public MaterialBin Bin { get; private set; } = MaterialBin.None;

    internal MaterialBatcher? Batcher { get; set; }

    internal long Serial { get; set; }

    public void Initialize(MaterialServices services)
    {
        Services = services;
        Pipeline = services.Pipeline;
    }

    public void Load(UtfEntry directory)
    {
        MaterialReader reader = new(directory);
        if (IsBatched)
        {
            uint bin = (uint)MaterialBin.None;
            reader.UInt("Bin", ref bin);
            Bin = (MaterialBin)bin;
        }
        Load(reader);
    }

    protected virtual void Load(MaterialReader reader)
    {
    }

    protected void LoadDiffuse(MaterialReader reader)
    {
        if (reader.Color("Dc", ref Material.Diffuse))
        {
            Material.Ambient = Material.Diffuse;
        }
    }

    protected virtual void LoadAmbient(MaterialReader reader) => reader.Color("Ac", ref Material.Ambient);

    protected void LoadLighting(MaterialReader reader)
    {
        LoadAmbient(reader);
        LoadDiffuse(reader);
        reader.Color("Ec", ref Material.Emissive);
        reader.Color("Sc", ref Material.Specular);
        reader.Float("Sp", ref Material.Power);
        if (reader.Float("Oc", ref Material.Diffuse.W))
        {
            UpdateAlphaFlags();
        }
    }

    public void Verify()
    {
        if (VerifyStates() && IsBatched && Bin == MaterialBin.None)
        {
            Bin = IsTranslucent ? MaterialBin.Sorted : MaterialBin.Immediate;
        }
    }

    public void Submit(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (Batcher is not MaterialBatcher batcher)
        {
            Apply(context);
            Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
            Unapply(context);
            return;
        }
        float depth = 0.0f;
        if (options.Sorted)
        {
            options = options with { HasDepth = true };
            depth = -(context.WorldToView * context.ObjectToWorld.Translation).Z;
        }
        batcher.QueuePrimitive(this, context, primitiveType, startVertex, vertexCount, startIndex, indexCount, depth, options);
    }

    protected virtual bool VerifyStates()
    {
        VerifyTextures();
        Apply(null);
        bool result = Pipeline.VerifyState();
        Unapply(null);
        return result;
    }

    public virtual void Update(float seconds)
    {
        foreach (MaterialTexture texture in Textures)
        {
            if (texture.Reference == TextureReference.None)
            {
                texture.Frame.Texture = PipelineTexture.None;
            }
            else if (!texture.StaticFrame)
            {
                texture.Frame = texture.Reference.CurrentFrame;
            }
        }
    }

    public virtual void Apply(MaterialContext? context)
    {
        Pipeline.SetMaterial(Material);
        SetColorVertex(context, true);
    }

    public virtual void Unapply(MaterialContext? context)
    {
        SetColorVertex(context, false);
    }

    public virtual void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options) =>
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);

    public void SetName(string name) => _name = MaterialLibrary.LowerName(name);

    public virtual void Dispose()
    {
        foreach (MaterialTexture texture in Textures)
        {
            DisconnectTexture(texture);
        }
        GC.SuppressFinalize(this);
    }

    protected virtual void VerifyTextures()
    {
        TextureLibrary? library = Services.Textures;
        foreach (MaterialTexture texture in Textures)
        {
            TextureReference oldReference = texture.Reference;
            bool found = true;
            texture.Frame.Texture = PipelineTexture.None;
            texture.Reference = TextureReference.None;
            texture.StaticFrame = true;
            if (texture.Name != null)
            {
                texture.Reference = library?.CreateReference(DacomCrc.Compute(texture.Name)) ?? TextureReference.None;
                if (texture.Reference == TextureReference.None)
                {
                    found = texture.Name == TextureNone;
                }
                else
                {
                    texture.StaticFrame = texture.Reference.FrameCount == 1;
                    if (texture.StaticFrame)
                    {
                        texture.Frame = texture.Reference.Frame(0);
                    }
                }
            }
            oldReference.Dispose();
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
        if (AlphaBlend || Textures.Length == 0 || Textures[0].Frame.Texture == PipelineTexture.None)
        {
            return AlphaBlend;
        }
        PixelFormat format = Textures[0].Frame.Texture.Format;
        AlphaTest = format.AlphaBits() == 1;
        AlphaBlend = !AlphaTest && format.HasAlpha();
        return AlphaBlend;
    }

    protected void DisconnectTexture(MaterialTexture texture)
    {
        texture.Reference.Dispose();
        texture.Reference = TextureReference.None;
    }

    protected void SetStageTexture(uint stage, MaterialTexture texture)
    {
        Pipeline.SetTexture(stage, texture.Frame.Texture);
        uint set = texture.WrapMode >= WrapModeDefault ? texture.WrapMode - WrapModeDefault : 0;
        Pipeline.Stage(stage).TextureCoordinateIndex = set;
        Pipeline.Stage(stage).AddressU = texture.AddressU;
        Pipeline.Stage(stage).AddressV = texture.AddressV;
    }

    protected void SetStageTileRate(uint stage, float tileRate)
    {
        Pipeline.Stage(stage).TextureTransformFlags = TextureTransformFlags.Count2;
        Pipeline.SetTextureTransform(stage, new Matrix4x4 { M11 = tileRate, M22 = tileRate });
    }

    protected void ResetDetailStage()
    {
        MaterialStates.Disable(ref Pipeline.Stage(1));
        Pipeline.Stage(0).TextureTransformFlags = TextureTransformFlags.Disable;
        Pipeline.Stage(1).TextureTransformFlags = TextureTransformFlags.Disable;
        Pipeline.Stage(1).TextureCoordinateIndex = 1;
    }

    protected void SetColorVertex(MaterialContext? context, bool enable)
    {
        if (context?.Vertices is VertexBufferDescription vertices && !vertices.Colors.Data.IsEmpty)
        {
            Pipeline.States.ColorVertex = enable;
        }
    }

    protected bool Draw(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (options.Prebound && context.VertexBuffer is MaterialVertexBuffer vertexBuffer && context.IndexBuffer is MaterialIndexBuffer indexBuffer &&
            Pipeline.Draw(type, vertexBuffer.Handle, indexBuffer.Handle, vertexBuffer.BaseVertex, (uint)startIndex + indexBuffer.BaseIndex, (uint)indexCount))
        {
            return true;
        }

        ReadOnlySpan<ushort> indices = IndicesOf(context, startIndex, indexCount);
        bool result = false;
        if (context.VertexBuffer is MaterialVertexBuffer buffer)
        {
            result = Pipeline.DrawIndexedVertexBuffer(type, buffer.Handle, (uint)startVertex + buffer.BaseVertex, (uint)vertexCount, indices, (uint)indices.Length);
        }
        if (result || context.Vertices == null || vertexCount == 0 || indexCount == 0)
        {
            return result;
        }

        Pipeline.DrawIndexed<byte>(type, context.Vertices.Format, PipelineExtensions.PackVertices(context.Vertices, startVertex, vertexCount), (uint)vertexCount,
            indices, (uint)indices.Length);
        return true;
    }

    protected bool DrawTwoSided(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        bool result = Draw(context, type, startVertex, vertexCount, startIndex, indexCount, options);
        if (!result || context.Vertices == null)
        {
            return result;
        }
        return DrawBackFaces(context, type, startVertex, vertexCount, startIndex, indexCount);
    }

    protected bool DrawAlphaTested(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        bool test = AlphaTest && !options.NoAlphaTest;
        RenderStates saved = Pipeline.States;
        if (test)
        {
            Pipeline.States.AlphaReference = 128;
            Pipeline.States.AlphaFunction = CompareFunction.Greater;
            Pipeline.States.AlphaTestEnable = true;
        }
        bool result = Draw(context, type, startVertex, vertexCount, startIndex, indexCount, options);
        if (test)
        {
            Pipeline.States.AlphaReference = saved.AlphaReference;
            Pipeline.States.AlphaFunction = saved.AlphaFunction;
            Pipeline.States.AlphaTestEnable = saved.AlphaTestEnable;
        }
        return result;
    }

    protected bool DrawBackFaces(MaterialContext context, PrimitiveType type, int startVertex, int vertexCount, int startIndex, int indexCount)
    {
        VertexBufferDescription vertices = context.RequiredVertices;
        Span<byte> copied = PipelineExtensions.PackVertices(vertices, startVertex, vertexCount);
        if ((vertices.Format & VertexFormat.Normal) != 0)
        {
            int vertexSize = MaterialVertexFormat.SizeOf(vertices.Format);
            int positionSize = vertexSize - MaterialVertexFormat.SizeOf(vertices.Format & ~VertexFormat.PositionKindMask);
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

        CullMode cullMode = Pipeline.States.CullMode;
        Pipeline.States.CullMode = cullMode switch
        {
            CullMode.Clockwise => CullMode.CounterClockwise,
            CullMode.CounterClockwise => CullMode.Clockwise,
            _ => cullMode,
        };
        ReadOnlySpan<ushort> indices = IndicesOf(context, startIndex, indexCount);
        Pipeline.DrawIndexed<byte>(type, vertices.Format, copied, (uint)vertexCount, indices, (uint)indices.Length);
        Pipeline.States.CullMode = cullMode;
        return true;
    }

    protected static ReadOnlySpan<ushort> IndicesOf(MaterialContext context, int startIndex, int indexCount)
    {
        ReadOnlySpan<ushort> indices = context.Indices.Span;
        return startIndex >= 0 && indexCount >= 0 && startIndex + indexCount <= indices.Length ? indices.Slice(startIndex, indexCount) : default;
    }
}
