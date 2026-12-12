using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshRenderer(IEngineServices engine, RenderPipeline pipeline, MaterialLibrary? materials, VMeshLibrary library) : IRenderComponent
{
    private const string DirectoryName = "VMeshPart";

    private VMeshPart? _current;

    internal IEngineServices Engine { get; } = engine;

    internal RenderPipeline Pipeline { get; } = pipeline;

    internal MaterialLibrary? Materials { get; } = materials;

    internal VMeshLibrary Library { get; } = library;

    public object? CreateArchetype(UtfEntry directory)
    {
        if (MeshFile.Directory(directory, DirectoryName) is not UtfEntry partDirectory)
        {
            return null;
        }
        VMeshPart part = new(this, VMeshRef.Read(partDirectory));
        part.HookUp();
        return part;
    }

    public void DestroyArchetype(object archetype) => ((VMeshPart)archetype).Cleanup();

    public object? QueryArchetype(object archetype, Type interfaceType) => interfaceType.IsInstanceOfType(archetype) ? archetype : null;

    public bool CreateInstance(nint instance, object archetype)
    {
        VMeshPart part = (VMeshPart)archetype;
        part.InstanceCount++;
        Engine.GetBoundingSphere(instance, EngineFlags.DontRecurse, out float radius, out _);
        if (radius <= 0.0f)
        {
            radius = part.MeshReference.Radius;
            Engine.SetBoundingSphere(instance, EngineFlags.DontRecurse, radius, part.MeshReference.Center);
        }
        return true;
    }

    public void DestroyInstance(nint instance, object archetype)
    {
        VMeshPart part = (VMeshPart)archetype;
        if (--part.InstanceCount <= 0 && part.Mesh?.Group is VMeshBufferGroup group)
        {
            group.DestroyVertexBuffer();
            group.DestroyIndexBuffer();
        }
    }

    public void UpdateInstance(nint instance, float seconds)
    {
    }

    public object? QueryInstance(nint instance, object archetype, Type interfaceType) => QueryArchetype(archetype, interfaceType);

    public bool GetBoundingBox(object archetype, Span<float> box)
    {
        ((VMeshPart)archetype).MeshReference.BoundingBox.CopyTo(box);
        return true;
    }

    public bool GetCentroid(object archetype, out Vector centroid)
    {
        centroid = ((VMeshPart)archetype).MeshReference.Center;
        return true;
    }

    public void RenderInstance(IRenderCamera camera, nint instance, RenderFlags flags, Transform? modifier, IMaterial? material)
    {
        MaterialRenderFlags renderFlags = MaterialRenderFlags.None;
        if ((flags & RenderFlags.DontSort) == 0)
        {
            renderFlags = MaterialRenderFlags.Sorted;
        }
        if ((flags & RenderFlags.DontClip) != 0)
        {
            renderFlags |= MaterialRenderFlags.DontClip;
        }
        if ((flags & RenderFlags.NoVertexBuffer) != 0)
        {
            renderFlags |= MaterialRenderFlags.NoVertexBuffer;
        }
        _current?.Render(camera, instance, renderFlags, modifier, material);
    }

    public bool SetInstanceArchetype(nint instance, object archetype)
    {
        _current = (VMeshPart)archetype;
        return true;
    }
}
