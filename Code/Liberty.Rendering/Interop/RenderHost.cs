using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Components;
using Liberty.Engine.Scene;
using Liberty.Files.Profile;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Rendering.Alchemy;
using Liberty.Rendering.Characters;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Materials.Appearance;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Interop;

public static class RenderHost
{
    private static RenderPipeline? s_pipeline;
    private static TextureLibrary? s_textures;
    private static MaterialBatcher? s_batcher;
    private static MaterialAnimation? s_animations;
    private static VMeshLibrary? s_meshes;
    private static RenderManager? s_renderer;
    private static VMeshWire? s_wires;
    private static AppearanceRenderer? s_appearance;
    private static DeformableComponent? s_deformables;

    public static void Start(RenderPipeline renderPipeline)
    {
        s_pipeline ??= renderPipeline;
    }

    public static void Stop()
    {
        s_pipeline = null;
    }

    public static bool Started => s_pipeline != null;

    public static RenderPipeline Pipeline => s_pipeline ?? throw new InvalidOperationException("The render host has not started.");

    [AllowNull]
    public static TextureLibrary Textures
    {
        get => s_textures ?? throw new InvalidOperationException("The render host has no texture library.");
        set => s_textures = value;
    }

    public static TextureLibrary? FindTextures() => s_textures;

    public static AlchemyRenderer? Alchemy { get; set; }

    public static AlchemyRenderer RequiredAlchemy => Alchemy ?? throw new InvalidOperationException("Alchemy is not running.");

    public static IEngineServices Engine => EngineHost.Engine;

    public static MaterialBatcher Batcher
    {
        get
        {
            if (s_batcher == null)
            {
                s_batcher = new MaterialBatcher(() => Pipeline, FindTextures);
                s_batcher.Initialize();
                s_batcher.Services.Animations = Animations;
            }
            return s_batcher;
        }
    }

    public static MaterialAnimation Animations => s_animations ??= new MaterialAnimation();

    public static VMeshLibrary Meshes => s_meshes ??= new VMeshLibrary(Pipeline);

    public static RenderManager Renderer => s_renderer ??= new RenderManager(Engine,
        [new VMeshRenderer(Engine, Pipeline, Batcher, Meshes), new TriangleMeshRenderer(Batcher.Services, Engine), new SphereMeshRenderer(Batcher.Services, Engine)]);

    public static VMeshWire Wires => s_wires ??= new VMeshWire(Engine, Pipeline, Meshes);

    public static AppearanceRenderer Appearance
    {
        get
        {
            if (s_appearance == null)
            {
                s_appearance = new AppearanceRenderer(Engine, Batcher.Services, Renderer, Wires);
                s_appearance.Initialize();
            }
            return s_appearance;
        }
    }

    public static DeformableComponent Deformables => s_deformables ??= new DeformableComponent(ProfileFile.Dacom?.Section("Deformable")) { Graphics = new DeformableGraphics() };
}
