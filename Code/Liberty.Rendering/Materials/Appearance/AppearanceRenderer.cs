using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Liberty.Engine.Cameras;
using Liberty.Engine.Components;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Materials.Appearance;

public sealed class AppearanceRenderer : IMaterialInstances
{
    private static readonly string[] s_materialNames =
    [
        "ColorizeMaterial", "WireMaterial", "WireMaterial2", "CloakMaterial", "EnvMapMaterial", "BackdropMaterial",
        "StarsphereMaterial", "ShadowMaterial", "VisibleCounterMaterial",
    ];

    private const float ShadowMaxHeight = 50.0f;

    private const float ShadowAlpha = 0.6f;

    private const float ShadowFadeStart = 0.8f;

    private const float ShadowGrowFactor = 4.0f;

    private const double ShadowGrowBase = 0.8;

    private const float ShadowDefaultOffset = -0.1f;

    private const float ShadowDefaultX = 0.28f;

    private const float ShadowDefaultZ = 0.24f;

    private const float ShadowDefaultBottom = 0.05f;

    private const int VerticesPerQuad = 6;

    private static readonly (float U, float V)[] s_cornerMapCoordinates = [(0.0f, 0.0f), (0.0f, 1.0f), (1.0f, 1.0f), (1.0f, 0.0f)];

    private static readonly int[] s_quadCorners = [0, 1, 2, 3, 0, 2];

    private readonly IEngineServices _engine;
    private readonly MaterialServices _services;
    private readonly RenderManager _renderer;
    private readonly VMeshWire? _wires;
    private readonly BackdropCamera _cameraProxy = new();
    private readonly IMaterial?[] _materials = new IMaterial?[s_materialNames.Length];

    private readonly Dictionary<nint, AppearanceValue> _values = [];

    public AppearanceRenderer(IEngineServices engine, MaterialServices services, RenderManager renderer, VMeshWire? wires)
    {
        _engine = engine;
        _services = services;
        _renderer = renderer;
        _wires = wires;
    }

    private RenderPipeline Pipeline => _services.Pipeline;

    public void Initialize()
    {
        _services.Instances = this;
        MaterialLibrary library = _services.Library;
        for (int type = 0; type < s_materialNames.Length; type++)
        {
            string name = s_materialNames[type];
            _materials[type] = library.CreateMaterial(name, name);
            if (_materials[type] == null)
            {
                Log.Error($"FLMaterials: couldnt create override material {name}");
            }
            else
            {
                library.RemoveMaterial(0, DacomCrc.Compute(name));
            }
        }
        library.DefineGlobalOption(GlobalMaterialOption.HudAnimation, 1);
    }

    public void SetValue(nint instance, AppearanceValue value)
    {
        if (instance == -1)
        {
            return;
        }
        _values[instance] = value;
    }

    public bool GetValue(nint instance, out AppearanceValue value)
    {
        value = default;
        return instance != -1 && _values.TryGetValue(instance, out value);
    }

    public void Restore(nint instance)
    {
        if (instance == -1)
        {
            return;
        }
        _values.Remove(instance);
    }

    public IMaterial? GetMaterial(AppearanceMaterial type) => (uint)type < (uint)_materials.Length ? _materials[(int)type] : null;

    public void RenderBackdrop(IRenderCamera camera, nint instance)
    {
        _cameraProxy.Begin(camera, true, false, Pipeline);
        _renderer.RenderInstance(_cameraProxy, instance, 1.0f, default, null, _materials[(int)AppearanceMaterial.Backdrop]);
        _cameraProxy.End(Pipeline);
    }

    public void RenderStarsphere(IRenderCamera camera, nint instance)
    {
        using ScopedRenderState ambient = ScopedRenderState.SetAmbient(Pipeline, 0xFFFFFFFF);
        _cameraProxy.Begin(camera, false, true, Pipeline);
        _renderer.RenderInstance(_cameraProxy, instance, 1.0f, new RenderOptions { Lod = LodMode.Current }, null, _materials[(int)AppearanceMaterial.Starsphere]);
        _cameraProxy.End(Pipeline);
    }

    public void RenderObjectShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances) =>
        DrawShadows(camera, instances, true, false, true, true);

    public void RenderCharacterShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances) =>
        DrawShadows(camera, instances, false, true, false, false);

    public bool TryGetRootValue(nint instance, out AppearanceValue value) => GetValue(_engine.GetRoot(instance), out value);

    public bool TryGetAppearanceColor(nint instance, out AppearanceColor color)
    {
        if (_engine.GetUserObject(instance) is IAppearanceColor source)
        {
            color = source.AppearanceColor;
            return true;
        }
        color = default;
        return false;
    }

    public IWireframe? FindWireframe(nint instance) => instance == -1 ? null : _wires?.QueryInstance(instance);

    public IMeshEdges? FindMeshEdges(nint instance) => instance == -1 ? null : _renderer.QueryInstance(instance, typeof(IMeshEdges)) as IMeshEdges;

    private void DrawShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances, bool useBounds, bool lift, bool grow, bool fade)
    {
        RenderPipeline pipeline = Pipeline;
        pipeline.QueryAbility(DeviceAbility.DepthBias, out uint supported);
        if (supported == 0 || instances.Length == 0)
        {
            return;
        }

        ShadowTexture shadow = new();
        shadow.Initialize(_services.Textures);
        if (shadow.Texture == 0)
        {
            shadow.Release();
            return;
        }

        MaterialStates.SetRenderStates(pipeline, MaterialStates.RenderUnlitAlphaBlend);
        pipeline.SetModelView(camera.InverseTransform);

        {
            using ScopedRenderState zFunction = ScopedRenderState.SetZFunction(pipeline, CompareFunction.LessEqual);
            using ScopedRenderState cullMode = ScopedRenderState.SetCullMode(pipeline, CullMode.None);
            using ScopedRenderState zBias = ScopedRenderState.SetZBias(pipeline, 4);
            using ScopedRenderState zWriteEnable = ScopedRenderState.SetZWriteEnable(pipeline, false);

            pipeline.SetTextureCoordinateIndex(0, 0);
            pipeline.SetTexture(0, shadow.Texture);
            MaterialStates.SetStageStates(pipeline, 0, MaterialStates.StageModulateCurrent);
            MaterialStates.SetStageStates(pipeline, 1, MaterialStates.StageDisable);
            DrawShadowQuads(pipeline, instances, useBounds, lift, grow, fade);
        }
        shadow.Release();
    }

    private void DrawShadowQuads(RenderPipeline pipeline, ReadOnlySpan<AppearanceInstance> instances, bool useBounds, bool lift, bool grow, bool fade)
    {
        if (pipeline.AcquireVertexBuffer(VertexFormat.Xyz | VertexFormat.Diffuse | VertexFormat.Texture1, (uint)(instances.Length * VerticesPerQuad), out VertexAcquire acquire) == GraphicsResult.Ok)
        {
            VertexFormat format = acquire.VertexFormat;
            int vertexSize = MaterialVertexFormat.SizeOf(format);
            int colorOffset = MaterialVertexFormat.ColorOffset(format);
            int mapOffset = MaterialVertexFormat.TextureCoordinateOffset(format);
            Span<byte> memory = acquire.Data.Span[..(instances.Length * VerticesPerQuad * vertexSize)];
            uint written = 0;
            Span<float> box = new float[6];
            Span<Vector> corners = new Vector[4];

            foreach (AppearanceInstance shadow in instances)
            {
                Transform transform = _engine.GetTransform(shadow.Instance);
                Vector center = transform.Translation;

                nint archetype = _engine.GetArchetype(shadow.Instance);
                if (!useBounds || archetype == -1 || !_renderer.GetBoundingBox(archetype, 1.0f, box))
                {
                    box[0] = ShadowDefaultX;
                    box[1] = -ShadowDefaultX;
                    box[2] = 0.0f;
                    box[3] = ShadowDefaultBottom;
                    box[4] = ShadowDefaultZ;
                    box[5] = -ShadowDefaultZ;
                    center += transform.Orientation.GetK() * ShadowDefaultOffset;
                }

                float height = shadow.FloorHeight;
                if (lift)
                {
                    height += box[3];
                }
                float depth = center.Y - height;
                if (depth < 0.0f)
                {
                    depth = 0.0f;
                }
                if (depth > ShadowMaxHeight)
                {
                    continue;
                }

                float depthFraction = depth / ShadowMaxHeight;
                float scale = grow ? (float)(depthFraction * depthFraction * ShadowGrowFactor + ShadowGrowBase) : 1.0f;
                float alpha = ShadowAlpha;
                if (fade)
                {
                    alpha = ShadowFadeStart - depthFraction;
                    if (alpha < 0.0f)
                    {
                        continue;
                    }
                    if (alpha > 1.0f)
                    {
                        alpha = 1.0f;
                    }
                }
                if (!(alpha > 0.0f))
                {
                    continue;
                }

                uint color = ((uint)(int)(alpha * alpha * 255.0f) & 0xFF) << 24 | 0x00FFFFFF;

                Vector forward = transform.Orientation.GetK();
                double angle = MathF.Atan2(forward.X, forward.Z);
                float scaledSine = (float)(Math.Sin(angle) * scale);
                float scaledCosine = (float)(Math.Cos(angle) * scale);

                float width = box[0] - box[1];
                float length = box[4] - box[5];
                float centerX = center.X + (float)(0.5 * width + box[1]);
                float centerZ = center.Z + (float)(length * 0.5 + box[5]);
                float widthCosine = width * scaledCosine;
                float widthSine = width * scaledSine;
                float lengthCosine = length * scaledCosine;
                float lengthSine = length * scaledSine;

                corners[0] = new Vector(centerX - widthCosine + lengthSine, height, centerZ + (widthSine + lengthCosine));
                corners[1] = new Vector(centerX - widthCosine - lengthSine, height, (centerZ + widthSine) - lengthCosine);
                corners[2] = new Vector(centerX + widthCosine - lengthSine, height, (centerZ - widthSine) - lengthCosine);
                corners[3] = new Vector(centerX + widthCosine + lengthSine, height, (centerZ - widthSine) + lengthCosine);
                foreach (int corner in s_quadCorners)
                {
                    Span<byte> vertex = memory[((int)written * vertexSize)..];
                    BinaryPrimitives.WriteSingleLittleEndian(vertex, corners[corner].X);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[4..], corners[corner].Y);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[8..], corners[corner].Z);
                    BinaryPrimitives.WriteUInt32LittleEndian(vertex[colorOffset..], color);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[mapOffset..], s_cornerMapCoordinates[corner].U);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[(mapOffset + 4)..], s_cornerMapCoordinates[corner].V);
                    written++;
                }
            }

            pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);
            if (written > 0)
            {
                pipeline.DrawVertexBuffer(PrimitiveType.TriangleList, acquire.VertexBuffer, acquire.Offset, written);
            }
        }
    }
}
