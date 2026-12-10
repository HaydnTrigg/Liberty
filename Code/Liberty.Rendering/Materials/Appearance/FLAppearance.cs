using Liberty.Engine.Cameras;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Liberty.Engine.Components;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Materials.Appearance;

public enum AppearanceMaterial
{
    Colorize,

    Wire,

    Wire2,

    Cloak,

    EnvironmentMap,

    Backdrop,

    Starsphere,

    Shadow,

    VisibleCounter,
}

public readonly record struct AppearanceInstance(nint Instance, float FloorHeight);

public readonly record struct AppearanceValue(nuint Bits, string? Name);

public sealed class FLAppearance : IMaterialInstances
{
    private static readonly string[] MaterialNames =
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

    private static readonly (float U, float V)[] CornerMapCoordinates = [(0.0f, 0.0f), (0.0f, 1.0f), (1.0f, 1.0f), (1.0f, 0.0f)];
    private static readonly int[] QuadCorners = [0, 1, 2, 3, 0, 2];

    private readonly IEngineServices engine;
    private readonly MaterialServices services;
    private readonly RenderManager renderer;
    private readonly VMeshWire? wires;
    private readonly FLCameraProxy cameraProxy = new();
    private readonly IMaterial?[] materials = new IMaterial?[MaterialNames.Length];

    private readonly Dictionary<nint, AppearanceValue> values = [];

    public FLAppearance(IEngineServices engine, MaterialServices services, RenderManager renderer, VMeshWire? wires)
    {
        this.engine = engine;
        this.services = services;
        this.renderer = renderer;
        this.wires = wires;
    }

    private RenderPipeline Pipeline => services.Pipeline;

    public void Initialize()
    {
        services.Instances = this;
        MaterialLibrary library = services.Library;
        for (int type = 0; type < MaterialNames.Length; type++)
        {
            string name = MaterialNames[type];
            materials[type] = library.CreateMaterial(name, name);
            if (materials[type] == null)
            {
                Log.Error($"FLMaterials: couldnt create override material {name}");
            }
            else
            {
                library.RemoveMaterial(0, DacomCrc.Compute(name));
            }
        }
        library.DefineGlobalOption(MaterialLibrary.HudAnimationOption, 1);
    }

    public void DestroyInstance(nint instance) => Restore(instance);

    public bool SetValue(nint instance, AppearanceValue value)
    {
        if (instance == -1)
        {
            return false;
        }
        values[instance] = value;
        return true;
    }

    public bool GetValue(nint instance, out AppearanceValue value)
    {
        value = default;
        return instance != -1 && values.TryGetValue(instance, out value);
    }

    public bool Restore(nint instance)
    {
        if (instance == -1)
        {
            return false;
        }
        values.Remove(instance);
        return true;
    }

    public IMaterial? GetMaterial(AppearanceMaterial type) => (uint)type < (uint)materials.Length ? materials[(int)type] : null;

    public void RenderBackdrop(IRenderCamera camera, nint instance)
    {
        cameraProxy.Begin(camera, true, false, Pipeline);
        renderer.RenderInstance(cameraProxy, instance, 1.0f, 0, null, materials[(int)AppearanceMaterial.Backdrop]);
        cameraProxy.End(Pipeline);
    }

    public void RenderStarsphere(IRenderCamera camera, nint instance)
    {
        using ScopedRenderState ambient = new(Pipeline, RenderState.Ambient, 0xFFFFFFFF);
        cameraProxy.Begin(camera, false, true, Pipeline);
        renderer.RenderInstance(cameraProxy, instance, 1.0f, RenderFlags.SameLod, null, materials[(int)AppearanceMaterial.Starsphere]);
        cameraProxy.End(Pipeline);
    }

    public void RenderObjectShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances) =>
        DrawShadows(camera, instances, true, false, true, true);

    public void RenderCharacterShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances) =>
        DrawShadows(camera, instances, false, true, false, false);

    public bool TryGetRootValue(nint instance, out AppearanceValue value) => GetValue(engine.GetRoot(instance), out value);

    public bool TryGetAppearanceColor(nint instance, out AppearanceColor color)
    {
        if (engine.GetUserObject(instance) is IAppearanceColor source)
        {
            color = source.AppearanceColor;
            return true;
        }
        color = default;
        return false;
    }

    public IWireframe? FindWireframe(nint instance) => instance == -1 ? null : wires?.QueryInstance(instance);

    public IMeshEdges? FindMeshEdges(nint instance) => instance == -1 ? null : renderer.QueryInstance(instance, typeof(IMeshEdges)) as IMeshEdges;

    private void DrawShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances, bool useBounds, bool lift, bool grow, bool fade)
    {
        RenderPipeline pipeline = Pipeline;
        pipeline.QueryAbility(DeviceAbility.DepthBias, out uint supported);
        if (supported == 0 || instances.Length == 0)
        {
            return;
        }

        ShadowTexture shadow = new();
        shadow.Initialize(services.Textures);
        if (shadow.Texture == 0)
        {
            shadow.Release();
            return;
        }

        MaterialStates.SetRenderStates(pipeline, MaterialStates.RenderUnlitAlphaBlend);
        PipelineAccess.SetModelView(pipeline, camera.InverseTransform);

        {
            using ScopedRenderState zFunction = new(pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
            using ScopedRenderState cullMode = new(pipeline, RenderState.CullMode, D3D8Values.CullNone);
            using ScopedRenderState zBias = new(pipeline, RenderState.ZBias, 4);
            using ScopedRenderState zWriteEnable = new(pipeline, RenderState.ZWriteEnable, 0);

            pipeline.SetStageState(0, StageState.TextureCoordinateIndex, 0);
            pipeline.SetTexture(0, shadow.Texture);
            MaterialStates.SetStageStates(pipeline, 0, MaterialStates.StageModulateCurrent);
            MaterialStates.SetStageStates(pipeline, 1, MaterialStates.StageDisable);
            DrawShadowQuads(pipeline, instances, useBounds, lift, grow, fade);
        }
        shadow.Release();
    }

    private void DrawShadowQuads(RenderPipeline pipeline, ReadOnlySpan<AppearanceInstance> instances, bool useBounds, bool lift, bool grow, bool fade)
    {
        if (pipeline.AcquireVertexBuffer(VertexFormat.Xyz | VertexFormat.Diffuse | 1u << VertexFormat.TextureCountShift, (uint)(instances.Length * 6), out VertexAcquire acquire) == GraphicsResult.Ok)
        {
            uint format = acquire.VertexFormat;
            int vertexSize = MaterialVertexFormat.SizeOf(format);
            int colorOffset = MaterialVertexFormat.ColorOffset(format);
            int mapOffset = MaterialVertexFormat.TexCoordOffset(format);
            Span<byte> memory = PipelineAccess.Locked<byte>(PipelineAccess.Memory(acquire), instances.Length * 6 * vertexSize);
            uint written = 0;
            Span<float> box = stackalloc float[6];
            Span<Vector> corners = stackalloc Vector[4];

            foreach (AppearanceInstance item in instances)
            {
                Transform transform = engine.GetTransform(item.Instance);
                Vector center = transform.Translation;

                nint archetype = engine.GetArchetype(item.Instance);
                if (!useBounds || archetype == -1 || !renderer.GetBoundingBox(archetype, 1.0f, box))
                {
                    box[0] = ShadowDefaultX;
                    box[1] = -ShadowDefaultX;
                    box[2] = 0.0f;
                    box[3] = ShadowDefaultBottom;
                    box[4] = ShadowDefaultZ;
                    box[5] = -ShadowDefaultZ;
                    center += transform.Orientation.GetK() * ShadowDefaultOffset;
                }

                float height = item.FloorHeight;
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

                float t = depth / ShadowMaxHeight;
                float scale = grow ? (float)(t * t * ShadowGrowFactor + ShadowGrowBase) : 1.0f;
                float alpha = ShadowAlpha;
                if (fade)
                {
                    alpha = ShadowFadeStart - t;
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

                Vector k = transform.Orientation.GetK();
                double angle = MathF.Atan2(k.X, k.Z);
                float s = (float)(Math.Sin(angle) * scale);
                float c = (float)(Math.Cos(angle) * scale);

                float width = box[0] - box[1];
                float length = box[4] - box[5];
                float cx = center.X + (float)(0.5 * width + box[1]);
                float cz = center.Z + (float)(length * 0.5 + box[5]);
                float wc = width * c;
                float ws = width * s;
                float lc = length * c;
                float ls = length * s;

                corners[0] = new Vector(cx - wc + ls, height, cz + (ws + lc));
                corners[1] = new Vector(cx - wc - ls, height, (cz + ws) - lc);
                corners[2] = new Vector(cx + wc - ls, height, (cz - ws) - lc);
                corners[3] = new Vector(cx + wc + ls, height, (cz - ws) + lc);
                foreach (int corner in QuadCorners)
                {
                    Span<byte> vertex = memory[((int)written * vertexSize)..];
                    BinaryPrimitives.WriteSingleLittleEndian(vertex, corners[corner].X);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[4..], corners[corner].Y);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[8..], corners[corner].Z);
                    BinaryPrimitives.WriteUInt32LittleEndian(vertex[colorOffset..], color);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[mapOffset..], CornerMapCoordinates[corner].U);
                    BinaryPrimitives.WriteSingleLittleEndian(vertex[(mapOffset + 4)..], CornerMapCoordinates[corner].V);
                    written++;
                }
            }

            pipeline.ReleaseVertexBuffer(acquire.VertexBuffer);
            if (written > 0)
            {
                pipeline.DrawVertexBuffer(D3D8Values.PrimitiveTriangleList, acquire.VertexBuffer, acquire.Offset, written);
            }
        }
    }
}
