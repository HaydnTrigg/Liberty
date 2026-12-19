using System;
using System.Buffers.Binary;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class AtmosphereMaterial() : MaterialBase(MaterialTexture.Clamped())
{
    private const float Epsilon = 1.0e-7f;

    private float _fade = 1.0f;

    private float _alpha = 0.75f;

    private float _scale = 1.025f;

    private bool _enabled = true;

    public override string TypeName => "AtmosphereMaterial";

    public override bool IsTranslucent => true;

    public override bool DrawsOpacityPass => false;

    public override bool AppliesPerPrimitive => true;

    public override MaterialTexture? DiffuseTexture => Textures[0];

    public float Scale => _scale;

    protected override void Load(MaterialReader reader)
    {
        reader.Color("Ac", ref Material.Ambient);
        LoadDiffuse(reader);
        reader.Texture("Dt", Textures[0]);
        reader.Float("Fade", ref _fade);
        reader.Float("Alpha", ref _alpha);
        reader.Float("Scale", ref _scale);
    }

    protected override bool VerifyStates()
    {
        VerifyTextures();
        bool wasEnabled = _enabled;
        _enabled = true;
        Apply(null);
        _enabled = wasEnabled;
        bool result = Pipeline.VerifyState();
        if (!result)
        {
            Log.Notice($"failed to verify {Name}");
        }
        Unapply(null);
        return result;
    }

    public override void Update(float seconds)
    {
        base.Update(seconds);
        _enabled = Services.Library.Atmosphere;
    }

    public override void Apply(MaterialContext? context)
    {
        if (_enabled)
        {
            Pipeline.SetMaterial(Material);
            SetStageTexture(0, Textures[0]);
            MaterialStates.Modulate(ref Pipeline.Stage(0));
            MaterialStates.Disable(ref Pipeline.Stage(1));
            MaterialStates.Lit(ref Pipeline.States, true);
        }
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (!_enabled)
        {
            return;
        }
        if (context.Vertices is not VertexBufferDescription vertices)
        {
            return;
        }
        Span<byte> copied = PipelineExtensions.PackVertices(vertices, startVertex, vertexCount);

        int vertexSize = MaterialVertexFormat.SizeOf(vertices.Format);
        int textureCoordinateOffset = vertexSize - MaterialVertexFormat.SizeOfTextureCoordinates(vertices.Format);

        Transform scaleTransform = Transform.Identity;
        scaleTransform.Orientation.M00 = _scale;
        scaleTransform.Orientation.M11 = _scale;
        scaleTransform.Orientation.M22 = _scale;
        Transform scaledObjectToWorld = context.ObjectToWorld * scaleTransform;
        Pipeline.SetObjectTransform(context.WorldToView, scaledObjectToWorld, false);

        float radius = 1.0f;
        if (context.ComponentContext is EngineInstance instance)
        {
            instance.GetBoundingSphere(out radius, out _);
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

        if (!vertices.IsIndexed)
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
        {
            using ScopedState<CompareFunction> zFunction = new(ref Pipeline.States.ZFunction, CompareFunction.LessEqual);
            using ScopedState<bool> zWrite = new(ref Pipeline.States.ZWriteEnable, false);
            ReadOnlySpan<ushort> indices = IndicesOf(context, startIndex, indexCount);
            Pipeline.DrawIndexed<byte>(primitiveType, vertices.Format, copied, (uint)vertexCount, indices, (uint)indices.Length);
        }
        Pipeline.States.ColorVertex = false;
    }
}
