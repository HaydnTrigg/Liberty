using System;
using System.Buffers.Binary;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Meshes;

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

    private static readonly MaterialOption[] OptionTable =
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

    private float fade;
    private float alpha;
    private float scale;
    private bool enabled = true;

    public override string TypeName => "AtmosphereMaterial";

    public override uint Flags => MaterialFlags.Unknown80 | MaterialFlags.ApplyPerPrimitive | MaterialFlags.Translucent;

    protected override MaterialOption[] Options => OptionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref material.Ambient),
        Option.DiffuseColor => new(ref material.Diffuse),
        Option.TextureName => new(ref textures[0].Name),
        Option.TextureWrapMode => new(ref textures[0].WrapMode),
        Option.TextureAddressU => new(ref textures[0].AddressU),
        Option.TextureAddressV => new(ref textures[0].AddressV),
        Option.Fade => new(ref fade),
        Option.Alpha => new(ref alpha),
        Option.Scale => new(ref scale),
        _ => default,
    };

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        VerifyTextures();
        bool wasEnabled = enabled;
        enabled = true;
        Apply(null);
        enabled = wasEnabled;
        GraphicsResult result = pipeline.VerifyState();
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
        enabled = services.Library.IsGlobalOptionSet(MaterialLibrary.AtmosphereOption);
        return true;
    }

    public override bool Apply(MaterialContext? context)
    {
        if (enabled)
        {
            pipeline.SetMaterial(material);
            SetStageTexture(0, textures[0]);
            SetStageStates(0, MaterialStates.StageModulate);
            SetStageStates(1, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderAlphaBlend);
        }
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags)
    {
        if (!enabled)
        {
            return true;
        }
        if (context.Vertices is not VertexBufferDescription vertices ||
            pipeline.AcquireVertexBuffer(vertices.Format, (uint)vertexCount, out VertexAcquire acquired) < GraphicsResult.Ok)
        {
            return false;
        }
        Span<byte> copied = PipelineAccess.CopyVertices(acquired, vertices, startVertex, vertexCount);

        int vertexSize = MaterialVertexFormat.SizeOf(acquired.VertexFormat);
        int texCoords = vertexSize - MaterialVertexFormat.SizeOfTexCoords(acquired.VertexFormat);

        Transform scaleTransform = Transform.Identity;
        scaleTransform.Orientation.M00 = scale;
        scaleTransform.Orientation.M11 = scale;
        scaleTransform.Orientation.M22 = scale;
        Transform scaledObjectToWorld = context.ObjectToWorld * scaleTransform;
        if (MaterialStates.ViewSpaceLights(pipeline))
        {
            PipelineAccess.SetModelView(pipeline, context.WorldToView * scaledObjectToWorld);
        }
        else
        {
            PipelineAccess.SetWorld(pipeline, scaledObjectToWorld);
        }

        float radius = 1.0f;
        if (context.Extra is IEngineServices engine)
        {
            engine.GetBoundingSphere(context.Instance, 0, out radius, out _);
        }
        float innerRadius = radius / scale;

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

        float thickness = (scale - 1.0f) * innerRadius;
        if (thickness <= 0.0f)
        {
            thickness = Epsilon;
        }

        float altitude = distance - radius;
        float ratio = altitude / (thickness + altitude);
        float distanceFade = ratio * ratio * ratio;
        float v = 1.0f - alpha;
        if (distanceFade < 0.5f)
        {
            v *= 2.0f * distanceFade;
        }

        if ((vertices.Flags & VertexBufferDescription.Indexed) == 0)
        {
            ReadOnlySpan<byte> normals = vertices.Normals.Data.Span;
            for (int vertex = 0; vertex < vertexCount && (vertex * vertexSize + texCoords + 8) <= copied.Length; vertex++)
            {
                Span<byte> uv = copied[(vertex * vertexSize + texCoords)..];
                BinaryPrimitives.WriteSingleLittleEndian(uv[4..], v);
                int from = (startVertex + vertex) * 12;
                if (from + 12 > normals.Length)
                {
                    continue;
                }
                float x = BinaryPrimitives.ReadSingleLittleEndian(normals[from..]);
                float y = BinaryPrimitives.ReadSingleLittleEndian(normals[(from + 4)..]);
                float z = BinaryPrimitives.ReadSingleLittleEndian(normals[(from + 8)..]);
                float facing = eye.Z * z + eye.Y * y + eye.X * x;
                float u = facing < limb ? 0.0f : (facing - limb) / (1.0f - limb) * fade * distanceFade;
                BinaryPrimitives.WriteSingleLittleEndian(uv, u);
            }
        }
        pipeline.ReleaseVertexBuffer(acquired.VertexBuffer);

        {
            using ScopedRenderState zFunction = new(pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
            using ScopedRenderState zWrite = new(pipeline, RenderState.ZWriteEnable, 0);
            PipelineAccess.DrawIndexed(pipeline, primitiveType, acquired.VertexBuffer, acquired.Offset, (uint)vertexCount, IndicesOf(context, startIndex, indexCount));
        }
        SetRenderStates(MaterialStates.RenderNoColorVertex);
        return true;
    }
}
