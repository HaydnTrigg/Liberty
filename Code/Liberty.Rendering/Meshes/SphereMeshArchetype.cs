using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Materials.Shading;

namespace Liberty.Rendering.Meshes;

public sealed class SphereMeshArchetype : MeshPart
{
    private const int AtmosphereSide = 6;

    private static readonly ComponentSlot<SphereMeshInstance> s_instances = new();

    private readonly MaterialLibrary? _library;

    private SphereMeshArchetype(SphereMeshData data, MaterialLibrary library)
    {
        Data = data;
        Materials = new MaterialBase?[data.SideMaterialIds.Length];
        if (Materials.Length == 0)
        {
            return;
        }
        _library = library;
        HookUp();
        if (Materials.Length > AtmosphereSide && Materials[AtmosphereSide] is AtmosphereMaterial atmosphere)
        {
            data.AtmosphereScale = atmosphere.Scale;
        }
    }

    internal static SphereMeshArchetype? Load(UtfEntry directory, MaterialLibrary library) =>
        SphereMeshData.Load(directory) is SphereMeshData data ? new SphereMeshArchetype(data, library) : null;

    public static SphereMeshInstance? Instance(EngineInstance? instance) =>
        EngineInstance.Live(instance) is EngineInstance live && live.TryGet(s_instances, out SphereMeshInstance? sphere) ? sphere : null;

    public SphereMeshData Data { get; }

    internal MaterialBase?[] Materials { get; }

    public override Vector Centroid => default;

    public override void GetBoundingBox(Span<float> box) => Data.GetBoundingBox(box);

    public override void HookUp()
    {
        if (_library == null)
        {
            return;
        }
        for (int side = 0; side < Materials.Length; side++)
        {
            Materials[side] = _library.FindMaterial(Data.SideMaterialIds[side]);
        }
    }

    internal override void CreateInstance(EngineInstance instance)
    {
        SphereMeshInstance created = new(this, instance);
        Data.GetBoundingSphere(out Vector center, out float radius);
        instance.SetBoundingSphere(radius, center, recurse: false);
        if (!instance.TryGet(s_instances, out _))
        {
            instance.Set(s_instances, created);
        }
    }

    internal override void DestroyInstance(EngineInstance instance) => instance.Clear(s_instances);

    internal override bool Select(EngineInstance instance) => false;

    internal override void HookUp(EngineInstance instance)
    {
        if (instance.TryGet(s_instances, out SphereMeshInstance? sphere))
        {
            sphere.HookUp();
        }
    }

    internal override void Render(RenderPipeline pipeline, IRenderCamera camera, EngineInstance instance, RenderOptions options, Transform? modifier, MaterialBase? material)
    {
        if (instance.TryGet(s_instances, out SphereMeshInstance? sphere))
        {
            sphere.Render(pipeline, camera, material);
        }
    }
}
