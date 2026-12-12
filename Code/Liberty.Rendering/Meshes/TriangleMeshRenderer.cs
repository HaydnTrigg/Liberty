using System;
using System.Collections.Generic;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriangleMeshRenderer(MaterialServices services, IEngineServices engine) : IRenderComponent
{
    private readonly bool _tristrips = (ProfileFile.Dacom?.Section("TriMesh")?.GetUnsigned("Tristrips", 1) ?? 1) != 0;
    private readonly Dictionary<nint, TriangleMeshInstance> _instances = [];

    public object? CreateArchetype(UtfEntry directory) =>
        TriangleMeshData.Load(directory, _tristrips) is TriangleMeshData data ? new TriangleMeshArchetype(data, services.Library) : null;

    public void DestroyArchetype(object archetype)
    {
    }

    public object? QueryArchetype(object archetype, Type interfaceType) => interfaceType.IsInstanceOfType(archetype) ? archetype : null;

    public bool CreateInstance(nint instance, object archetype)
    {
        TriangleMeshArchetype mesh = (TriangleMeshArchetype)archetype;
        if (_instances.TryAdd(instance, new TriangleMeshInstance(mesh, instance)))
        {
            mesh.Data.GetBoundingSphere(out Vector center, out float radius);
            engine.SetBoundingSphere(instance, EngineFlags.DontRecurse, radius, center);
        }
        return true;
    }

    public void DestroyInstance(nint instance, object archetype) => _instances.Remove(instance);

    public void UpdateInstance(nint instance, float seconds)
    {
        if (_instances.TryGetValue(instance, out TriangleMeshInstance? mesh))
        {
            mesh.Update(seconds);
        }
    }

    public object? QueryInstance(nint instance, object archetype, Type interfaceType) =>
        !_instances.TryGetValue(instance, out TriangleMeshInstance? mesh) ? null
        : interfaceType == typeof(IMesh) || interfaceType == typeof(IRenderableMesh) ? mesh.Archetype
        : interfaceType.IsInstanceOfType(mesh) ? mesh : null;

    public bool GetBoundingBox(object archetype, Span<float> box)
    {
        ((TriangleMeshArchetype)archetype).Data.GetBoundingBox(box);
        return true;
    }

    public bool GetCentroid(object archetype, out Vector centroid)
    {
        centroid = ((TriangleMeshArchetype)archetype).Data.GetCentroid();
        return true;
    }

    public void RenderInstance(IRenderCamera camera, nint instance, RenderFlags flags, Transform? modifier, IMaterial? material)
    {
        if (!_instances.TryGetValue(instance, out TriangleMeshInstance? mesh))
        {
            return;
        }
        MaterialRenderFlags renderFlags = (flags & RenderFlags.DontSort) == 0 ? MaterialRenderFlags.Sorted : 0;
        renderFlags |= (flags & RenderFlags.DontClip) != 0 ? MaterialRenderFlags.DontClip : 0;
        renderFlags |= (flags & RenderFlags.NoVertexBuffer) != 0 ? MaterialRenderFlags.NoVertexBuffer : 0;
        mesh.Render(services.Pipeline, engine, camera, renderFlags, modifier, material);
    }

    public bool SetInstanceArchetype(nint instance, object archetype)
    {
        if (!_instances.TryGetValue(instance, out TriangleMeshInstance? mesh) || mesh.Archetype != mesh.LoadedArchetype)
        {
            return false;
        }
        mesh.Archetype = mesh.LoadedArchetype = (TriangleMeshArchetype)archetype;
        return true;
    }
}
