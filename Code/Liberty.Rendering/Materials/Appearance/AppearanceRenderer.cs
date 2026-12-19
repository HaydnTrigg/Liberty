using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Materials.Appearance;

public sealed class AppearanceRenderer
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

    private readonly MaterialServices _services;
    private readonly RenderManager _renderer;
    private readonly VMeshWire? _wires;
    private readonly BackdropCamera _cameraProxy = new();
    private readonly MaterialBase?[] _materials = new MaterialBase?[s_materialNames.Length];

    private static readonly ComponentSlot<AppearanceValue> s_values = new();

    private ShadowVertex[] _shadowVertices = [];

    public AppearanceRenderer(MaterialServices services, RenderManager renderer, VMeshWire? wires)
    {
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
                library.RemoveMaterial(DacomCrc.Compute(name));
            }
        }
    }

    public void SetValue(EngineInstance? instance, AppearanceValue value)
    {
        if (instance == null)
        {
            return;
        }
        instance.Set(s_values, value);
    }

    public bool GetValue(EngineInstance? instance, out AppearanceValue value)
    {
        value = default;
        return EngineInstance.Live(instance) is EngineInstance live && live.TryGet(s_values, out value);
    }

    public void Restore(EngineInstance? instance)
    {
        if (instance == null)
        {
            return;
        }
        instance.Clear(s_values);
    }

    public MaterialBase? GetMaterial(AppearanceMaterial type) => (uint)type < (uint)_materials.Length ? _materials[(int)type] : null;

    public void RenderBackdrop(IRenderCamera camera, EngineInstance? instance)
    {
        _cameraProxy.Begin(camera, true, false, Pipeline);
        _renderer.RenderInstance(_cameraProxy, instance, 1.0f, default, null, _materials[(int)AppearanceMaterial.Backdrop]);
        _cameraProxy.End(Pipeline);
    }

    public void RenderStarsphere(IRenderCamera camera, EngineInstance? instance)
    {
        using ScopedState<uint> ambient = new(ref Pipeline.States.Ambient, 0xFFFFFFFF);
        _cameraProxy.Begin(camera, false, true, Pipeline);
        _renderer.RenderInstance(_cameraProxy, instance, 1.0f, new RenderOptions { Lod = LodMode.Current }, null, _materials[(int)AppearanceMaterial.Starsphere]);
        _cameraProxy.End(Pipeline);
    }

    public void RenderObjectShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances) =>
        DrawShadows(camera, instances, true, false, true, true);

    public void RenderCharacterShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances) =>
        DrawShadows(camera, instances, false, true, false, false);

    public bool TryGetRootValue(EngineInstance? instance, out AppearanceValue value) => GetValue(EngineInstance.Live(instance)?.Root, out value);

    public bool TryGetAppearanceColor(EngineInstance? instance, out AppearanceColor color)
    {
        if (EngineInstance.Live(instance)?.ColorSource is IAppearanceColor source)
        {
            color = source.AppearanceColor;
            return true;
        }
        color = default;
        return false;
    }

    public VMeshWireframe? FindWireframe(EngineInstance? instance) => _wires?.QueryInstance(instance);

    public IMesh? FindMesh(EngineInstance? instance) => _renderer.InstanceMesh(instance);

    private void DrawShadows(IRenderCamera camera, ReadOnlySpan<AppearanceInstance> instances, bool useBounds, bool lift, bool grow, bool fade)
    {
        RenderPipeline pipeline = Pipeline;
        if (!pipeline.Abilities.DepthBias || instances.Length == 0)
        {
            return;
        }

        ShadowTexture shadow = new();
        shadow.Initialize(_services.Textures);
        if (shadow.Texture == PipelineTexture.None)
        {
            shadow.Release();
            return;
        }

        MaterialStates.Unlit(ref pipeline.States, true);
        pipeline.SetModelView(camera.InverseTransform);

        {
            using ScopedState<CompareFunction> zFunction = new(ref pipeline.States.ZFunction, CompareFunction.LessEqual);
            using ScopedState<CullMode> cullMode = new(ref pipeline.States.CullMode, CullMode.None);
            using ScopedState<uint> zBias = new(ref pipeline.States.ZBias, 4);
            using ScopedState<bool> zWriteEnable = new(ref pipeline.States.ZWriteEnable, false);

            pipeline.Stage(0).TextureCoordinateIndex = 0;
            pipeline.SetTexture(0, shadow.Texture);
            MaterialStates.ModulateCurrent(ref pipeline.Stage(0));
            MaterialStates.Disable(ref pipeline.Stage(1));
            DrawShadowQuads(pipeline, instances, useBounds, lift, grow, fade);
        }
        shadow.Release();
    }

    private void DrawShadowQuads(RenderPipeline pipeline, ReadOnlySpan<AppearanceInstance> instances, bool useBounds, bool lift, bool grow, bool fade)
    {
        if (_shadowVertices.Length < instances.Length * VerticesPerQuad)
        {
            _shadowVertices = new ShadowVertex[instances.Length * VerticesPerQuad];
        }
        uint written = 0;
        Span<float> box = stackalloc float[6];
        Span<Vector> corners = stackalloc Vector[4];

        foreach (AppearanceInstance shadow in instances)
        {
            EngineInstance? instance = EngineInstance.Live(shadow.Instance);
            Transform transform = instance?.Transform ?? Transform.Identity;
            Vector center = transform.Translation;

            if (!useBounds || instance == null || !_renderer.GetBoundingBox(instance.Archetype, 1.0f, box))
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
                _shadowVertices[written++] = new ShadowVertex(corners[corner], color, s_cornerMapCoordinates[corner].U, s_cornerMapCoordinates[corner].V);
            }
        }

        pipeline.Draw<ShadowVertex>(PrimitiveType.TriangleList, ShadowVertex.Format, _shadowVertices, written);
    }
}
