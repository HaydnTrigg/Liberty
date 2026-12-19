using System;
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
    private static Services? s_services;
    private static DeformableComponent? s_deformables;

    public static void Start(RenderPipeline pipeline, TextureLibrary textures)
    {
        VMeshLibrary meshes = new(pipeline);
        MaterialAnimation animations = new();
        MaterialLibrary materials = new(pipeline, textures);
        materials.Initialize();
        materials.Services.Animations = animations;
        RenderManager renderer = new(pipeline,
            [directory => VMeshPart.Load(directory, meshes, materials), directory => TriangleMeshArchetype.Load(directory, materials),
                directory => SphereMeshArchetype.Load(directory, materials)]);
        VMeshWire wires = new(pipeline, meshes);
        AppearanceRenderer appearance = new(materials.Services, renderer, wires);
        appearance.Initialize();
        AlchemyRenderer alchemy = new(AlchemyOptions.Read(ProfileFile.Dacom.Section("Alchemy")), pipeline, textures);
        s_services = new Services(pipeline, textures, meshes, animations, materials, renderer, wires, appearance, alchemy);
    }

    public static void Stop()
    {
        s_services = null;
        s_deformables = null;
    }

    public static bool Started => s_services != null;

    public static RenderPipeline Pipeline => Current.Pipeline;

    public static TextureLibrary Textures => Current.Textures;

    public static VMeshLibrary Meshes => Current.Meshes;

    public static MaterialAnimation Animations => Current.Animations;

    public static MaterialLibrary Materials => Current.Materials;

    public static MaterialBatcher Batcher => Current.Materials.Batcher;

    public static RenderManager Renderer => Current.Renderer;

    public static VMeshWire Wires => Current.Wires;

    public static AppearanceRenderer Appearance => Current.Appearance;

    public static AlchemyRenderer Alchemy => Current.Alchemy;

    public static DeformableComponent Deformables => s_deformables ?? throw new InvalidOperationException("The deformables have not been made.");

    public static DeformableComponent CreateDeformables(SceneEngine engine) =>
        s_deformables = new DeformableComponent(ProfileFile.Dacom.Section("Deformable"), engine, Renderer, Pipeline, Materials);

    private static Services Current => s_services ?? throw new InvalidOperationException("The render host has not started.");

    private sealed record Services(RenderPipeline Pipeline, TextureLibrary Textures, VMeshLibrary Meshes, MaterialAnimation Animations, MaterialLibrary Materials,
        RenderManager Renderer, VMeshWire Wires, AppearanceRenderer Appearance, AlchemyRenderer Alchemy);
}
