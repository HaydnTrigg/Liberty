using System;
using System.Buffers.Binary;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class AtmosphereMaterial : MaterialBase
{
    private enum Option
    {
        AmbientColor,
        DiffuseColor,
        TextureName,
        TextureWrapMode,
        TextureAddressU,
        TextureAddressV,
        Fade,
        Alpha,
        Scale,
    }

    private const float Epsilon = 1.0e-7f;

    private static readonly MaterialOption[] s_optionTable =
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, ColorMax),
        TextureNameOption("Dt_name", "Fade 1D Texture Name"),
        WrapModeOption("Dt_flags", "Fade 1D Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Fade 1D Texture U Address Mode", AddressClamp),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Fade 1D Texture V Address Mode", AddressClamp),
        FloatOption(MaterialOptionType.Float, 0, "Fade", "Fade Off", 1.0f, float.MinValue, float.MaxValue),
        FloatOption(MaterialOptionType.Float, 0, "Alpha", "Alpha", 0.75f, float.MinValue, float.MaxValue),
        FloatOption(MaterialOptionType.Float, 0, "Scale", "Scale", 1.025f, float.MinValue, float.MaxValue),
    ];

    private float _fade;

    private float _alpha;

    private float _scale;

    private bool _enabled = true;

    public override string TypeName => "AtmosphereMaterial";

    public override MaterialFlags Flags => MaterialFlags.ApplyPerPrimitive | MaterialFlags.Translucent;

    protected override MaterialOption[] Options => s_optionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref Material.Ambient),
        Option.DiffuseColor => new(ref Material.Diffuse),
        Option.TextureName => new(ref Textures[0].Name),
        Option.TextureWrapMode => new(ref Textures[0].WrapMode),
        Option.TextureAddressU => new(ref Textures[0].AddressU),
        Option.TextureAddressV => new(ref Textures[0].AddressV),
        Option.Fade => new(ref _fade),
        Option.Alpha => new(ref _alpha),
        Option.Scale => new(ref _scale),
        _ => default,
    };

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        VerifyTextures();
        bool wasEnabled = _enabled;
        _enabled = true;
        Apply(null);
        _enabled = wasEnabled;
        GraphicsResult result = Pipeline.VerifyState();
        if (result != GraphicsResult.Ok)
        {
            Log.Notice($"failed to verify {Name}");
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Update(float seconds)
    {
        base.Update(seconds);
        _enabled = Services.Library.IsGlobalOptionSet(MaterialLibrary.AtmosphereOption);
        return true;
    }

    public override bool Apply(MaterialContext? context)
    {
        if (_enabled)
        {
            Pipeline.SetMaterial(Material);
            SetStageTexture(0, Textures[0]);
            SetStageStates(0, MaterialStates.StageModulate);
            SetStageStates(1, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderAlphaBlend);
        }
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (!_enabled)
        {
            return true;
        }
        if (context.Vertices is not VertexBufferDescription vertices ||
            Pipeline.AcquireVertexBuffer(vertices.Format, (uint)vertexCount, out VertexAcquire acquired) < GraphicsResult.Ok)
        {
            return false;
        }
        Span<byte> copied = PipelineExtensions.CopyVertices(acquired, vertices, startVertex, vertexCount);

        int vertexSize = MaterialVertexFormat.SizeOf(acquired.VertexFormat);
        int textureCoordinateOffset = vertexSize - MaterialVertexFormat.SizeOfTextureCoordinates(acquired.VertexFormat);

        Transform scaleTransform = Transform.Identity;
        scaleTransform.Orientation.M00 = _scale;
        scaleTransform.Orientation.M11 = _scale;
        scaleTransform.Orientation.M22 = _scale;
        Transform scaledObjectToWorld = context.ObjectToWorld * scaleTransform;
        if (MaterialStates.ViewSpaceLights(Pipeline))
        {
            Pipeline.SetModelView(context.WorldToView * scaledObjectToWorld);
        }
        else
        {
            Pipeline.SetWorld(scaledObjectToWorld);
        }

        float radius = 1.0f;
        if (context.ComponentContext is IEngineServices engine)
        {
            engine.GetBoundingSphere(context.Instance, 0, out radius, out _);
        }
        float innerRadius = radius / _scale;

        Transform objectToView = context.WorldToView * context.ObjectToWorld;
        Vector eye = objectToView.InverseRotateTranslate(new Vector(0.0f, 0.0f, 0.0f));
        float distance = eye.Magnitude();
        if (distance <= 0.0f)
        {
            distance = Epsilon;
        }
        float inverseDistance = 1.0f / distance;
        eye *= inverseDistance;
        float limb = inverseDistance * radius;

        float thickness = (_scale - 1.0f) * innerRadius;
        if (thickness <= 0.0f)
        {
            thickness = Epsilon;
        }

        float altitude = distance - radius;
        float ratio = altitude / (thickness + altitude);
        float distanceFade = ratio * ratio * ratio;
        float v = 1.0f - _alpha;
        if (distanceFade < 0.5f)
        {
            v *= 2.0f * distanceFade;
        }

        if ((vertices.Flags & VertexDescriptionFlags.Indexed) == 0)
        {
            ReadOnlySpan<byte> normals = vertices.Normals.Data.Span;
            for (int vertex = 0; vertex < vertexCount && (vertex * vertexSize + textureCoordinateOffset + 8) <= copied.Length; vertex++)
            {
                Span<byte> textureCoordinates = copied[(vertex * vertexSize + textureCoordinateOffset)..];
                BinaryPrimitives.WriteSingleLittleEndian(textureCoordinates[4..], v);
                int normalOffset = (startVertex + vertex) * 12;
                if (normalOffset + 12 > normals.Length)
                {
                    continue;
                }
                float x = BinaryPrimitives.ReadSingleLittleEndian(normals[normalOffset..]);
                float y = BinaryPrimitives.ReadSingleLittleEndian(normals[(normalOffset + 4)..]);
                float z = BinaryPrimitives.ReadSingleLittleEndian(normals[(normalOffset + 8)..]);
                float facing = eye.Z * z + eye.Y * y + eye.X * x;
                float u = facing < limb ? 0.0f : (facing - limb) / (1.0f - limb) * _fade * distanceFade;
                BinaryPrimitives.WriteSingleLittleEndian(textureCoordinates, u);
            }
        }
        Pipeline.ReleaseVertexBuffer(acquired.VertexBuffer);

        {
            using ScopedRenderState zFunction = new(Pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
            using ScopedRenderState zWrite = new(Pipeline, RenderState.ZWriteEnable, 0);
            Pipeline.DrawIndexedVertices(primitiveType, acquired.VertexBuffer, acquired.Offset, (uint)vertexCount, IndicesOf(context, startIndex, indexCount));
        }
        SetRenderStates(MaterialStates.RenderNoColorVertex);
        return true;
    }
}
