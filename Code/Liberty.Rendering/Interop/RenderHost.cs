using System;
using Liberty.Engine.Components;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Materials.Appearance;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Interop;

public static class RenderHost
{
    private static RenderPipeline? pipeline;
    private static Func<TextureLibrary?>? textures;
    private static MaterialBatcher? batcher;
    private static MaterialAnimation? animations;
    private static VMeshLibrary? meshes;
    private static RenderManager? renderer;
    private static VMeshWire? wires;
    private static FLAppearance? appearance;

    public static void Start(RenderPipeline renderPipeline, Func<TextureLibrary?> textureLibrary)
    {
        pipeline ??= renderPipeline;
        textures ??= textureLibrary;
    }

    public static RenderPipeline Pipeline => pipeline ?? throw new InvalidOperationException("The render host has not started.");

    public static IEngineServices Engine => EngineHost.Engine ?? throw new InvalidOperationException("The engine has not been made.");

    public static MaterialBatcher Batcher
    {
        get
        {
            if (batcher == null)
            {
                batcher = new MaterialBatcher(() => Pipeline, textures ?? (() => null));
                batcher.Initialize();
                batcher.Services.Animations = Animations;
            }
            return batcher;
        }
    }

    public static MaterialAnimation Animations => animations ??= new MaterialAnimation();

    public static VMeshLibrary Meshes => meshes ??= new VMeshLibrary(Pipeline);

    public static RenderManager Renderer => renderer ??= new RenderManager(Engine,
        [new VMeshRenderer(Engine, Pipeline, Batcher, Meshes), new TriMeshRenderer(Batcher.Services, Engine), new SphereMeshRenderer(Batcher.Services, Engine)]);

    public static VMeshWire Wires => wires ??= new VMeshWire(Engine, Pipeline, Meshes);

    public static FLAppearance Appearance
    {
        get
        {
            if (appearance == null)
            {
                appearance = new FLAppearance(Engine, Batcher.Services, Renderer, Wires);
                appearance.Initialize();
            }
            return appearance;
        }
    }
}
