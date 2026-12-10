using Liberty.Engine.Cameras;
using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriMeshRenderer(MaterialServices services, IEngineServices engine) : IRenderComponent
{

    private readonly bool tristrips = (ProfileFile.Dacom?.Section("TriMesh")?.GetUnsigned("Tristrips", 1) ?? 1) != 0;
    private readonly Dictionary<nint, TriMeshInstance> instances = [];

    public object? CreateArchetype(UtfArchive archive, UtfEntry directory) =>
        TriMeshData.Load(directory, tristrips) is TriMeshData data ? new TriMeshArchetype(data, services.Library) : null;

    public object? DuplicateArchetype(object archetype) => ((TriMeshArchetype)archetype).Clone();

    public void DestroyArchetype(object archetype)
    {
    }

    public object? QueryArchetype(object archetype, Type type) => type.IsInstanceOfType(archetype) ? archetype : null;

    public bool CreateInstance(nint instance, object archetype)
    {
        TriMeshArchetype mesh = (TriMeshArchetype)archetype;
        if (instances.TryAdd(instance, new TriMeshInstance(mesh, instance)))
        {
            mesh.Data.GetBoundingSphere(out Vector center, out float radius);
            engine.SetBoundingSphere(instance, EngineFlags.DontRecurse, radius, center);
        }
        return true;
    }

    public void DestroyInstance(nint instance, object archetype) => instances.Remove(instance);

    public void UpdateInstance(nint instance, float seconds)
    {
        if (instances.TryGetValue(instance, out TriMeshInstance? mesh))
        {
            mesh.Update(seconds);
        }
    }

    public object? QueryInstance(nint instance, object archetype, Type type) =>
        !instances.TryGetValue(instance, out TriMeshInstance? mesh) ? null
        : type == typeof(IMesh) || type == typeof(IRenderableMesh) ? mesh.Archetype
        : type.IsInstanceOfType(mesh) ? mesh : null;

    public bool GetBoundingBox(object archetype, float lod, Span<float> box)
    {
        ((TriMeshArchetype)archetype).Data.GetBoundingBox(box);
        return true;
    }

    public bool GetCentroid(object archetype, float lod, out Vector centroid)
    {
        centroid = ((TriMeshArchetype)archetype).Data.GetCentroid();
        return true;
    }

    public bool RenderInstance(IRenderCamera camera, object archetype, nint instance, uint flags, Transform? modifier, IMaterial? material)
    {
        if (!instances.TryGetValue(instance, out TriMeshInstance? mesh))
        {
            return false;
        }
        uint renderFlags = (flags & RenderFlags.DontSort) == 0 ? MaterialRenderFlags.Sorted : 0;
        renderFlags |= (flags & RenderFlags.DontClip) != 0 ? MaterialRenderFlags.DontClip : 0;
        renderFlags |= (flags & RenderFlags.NoVertexBuffer) != 0 ? MaterialRenderFlags.NoVertexBuffer : 0;
        return mesh.Render(services.Pipeline, engine, camera, renderFlags, modifier, material);
    }

    public bool SetInstanceArchetype(nint instance, object archetype)
    {
        if (!instances.TryGetValue(instance, out TriMeshInstance? mesh) || mesh.Archetype != mesh.LoadedArchetype)
        {
            return false;
        }
        mesh.Archetype = mesh.LoadedArchetype = (TriMeshArchetype)archetype;
        return true;
    }
}
