using System;
using System.Collections.Generic;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class SphereMeshRenderer(MaterialServices services, IEngineServices engine) : IRenderComponent
{
    private readonly Dictionary<nint, SphereMeshInstance> _instances = [];

    public object? CreateArchetype(UtfEntry directory) =>
        SphereMeshData.Load(directory) is SphereMeshData data ? new SphereMeshArchetype(data, services.Library) : null;

    public void DestroyArchetype(object archetype)
    {
    }

    public object? QueryArchetype(object archetype, Type interfaceType) => interfaceType.IsInstanceOfType(archetype) ? archetype : null;

    public bool CreateInstance(nint instance, object archetype)
    {
        SphereMeshArchetype sphere = (SphereMeshArchetype)archetype;
        SphereMeshInstance created = new(sphere, instance);
        sphere.Data.GetBoundingSphere(out Vector center, out float radius);
        engine.SetBoundingSphere(instance, EngineFlags.DontRecurse, radius, center);
        _instances.TryAdd(instance, created);
        return true;
    }

    public void DestroyInstance(nint instance, object archetype) => _instances.Remove(instance);

    public void UpdateInstance(nint instance, float seconds)
    {
    }

    public object? QueryInstance(nint instance, object archetype, Type interfaceType) =>
        _instances.TryGetValue(instance, out SphereMeshInstance? sphere) && interfaceType.IsInstanceOfType(sphere) ? sphere : null;

    public bool GetBoundingBox(object archetype, Span<float> box)
    {
        ((SphereMeshArchetype)archetype).Data.GetBoundingBox(box);
        return true;
    }

    public bool GetCentroid(object archetype, out Vector centroid)
    {
        centroid = default;
        return true;
    }

    public void RenderInstance(IRenderCamera camera, nint instance, RenderFlags flags, Transform? modifier, IMaterial? material)
    {
        if (_instances.TryGetValue(instance, out SphereMeshInstance? sphere))
        {
            sphere.Render(services.Pipeline, engine, camera, material);
        }
    }

    public bool SetInstanceArchetype(nint instance, object archetype) => false;
}
