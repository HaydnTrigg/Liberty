using Liberty.Engine.Cameras;
using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshRenderer(IEngineServices engine, RenderPipeline pipeline, MaterialLibrary? materials, VMeshLibrary library) : IRenderComponent
{
    private const string DirectoryName = "VMeshPart";

    private VMeshPart? current;

    internal IEngineServices Engine { get; } = engine;

    internal RenderPipeline Pipeline { get; } = pipeline;

    internal MaterialLibrary? Materials { get; } = materials;

    internal VMeshLibrary Library { get; } = library;

    public object? CreateArchetype(UtfArchive archive, UtfEntry directory)
    {
        if (MeshFile.Directory(directory, DirectoryName) is not UtfEntry partDirectory)
        {
            return null;
        }
        VMeshPart part = new(this, VMeshRef.Read(partDirectory));
        part.HookUp();
        return part;
    }

    public object? DuplicateArchetype(object archetype)
    {
        Log.Notice("VMPartArch clone: not implemented");
        return null;
    }

    public void DestroyArchetype(object archetype) => ((VMeshPart)archetype).Cleanup();

    public object? QueryArchetype(object archetype, Type type) => type.IsInstanceOfType(archetype) ? archetype : null;

    public bool CreateInstance(nint instance, object archetype)
    {
        VMeshPart part = (VMeshPart)archetype;
        part.InstanceCount++;
        Engine.GetBoundingSphere(instance, EngineFlags.DontRecurse, out float radius, out Vector center);
        if (radius <= 0.0f)
        {
            center = part.Ref.Center;
            radius = part.Ref.Radius;
            Engine.SetBoundingSphere(instance, EngineFlags.DontRecurse, radius, center);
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

    public object? QueryInstance(nint instance, object archetype, Type type) => QueryArchetype(archetype, type);

    public bool GetBoundingBox(object archetype, float lod, Span<float> box)
    {
        ((VMeshPart)archetype).Ref.BoundingBox.CopyTo(box);
        return true;
    }

    public bool GetCentroid(object archetype, float lod, out Vector centroid)
    {
        centroid = ((VMeshPart)archetype).Ref.Center;
        return true;
    }

    public bool RenderInstance(IRenderCamera camera, object archetype, nint instance, uint flags, Transform? modifier, IMaterial? material)
    {
        uint renderFlags = 0;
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
        return current?.Render(camera, instance, renderFlags, modifier, material) ?? false;
    }

    public bool SetInstanceArchetype(nint instance, object archetype)
    {
        current = (VMeshPart)archetype;
        return true;
    }
}

public sealed class VMeshPart : IMeshEdges, IMatHookUp, IMesh, IRenderableMesh
{
    public const uint KeepTransforms = 0x0200;

    private readonly VMeshRenderer owner;
    private VertexBufferDescription vertices = new();

    private int lockedFaceGroup = -1;

    internal VMeshPart(VMeshRenderer owner, VMeshRef meshRef)
    {
        this.owner = owner;
        Ref = meshRef;
    }

    public VMeshRef Ref { get; }

    public VMeshEntry? Mesh { get; private set; }

    internal int InstanceCount { get; set; }

    public bool Render(IRenderCamera camera, nint instance, uint flags, Transform? modifier, IMaterial? material)
    {
        if (Mesh is not VMeshEntry mesh)
        {
            return false;
        }

        RenderPipeline pipeline = owner.Pipeline;
        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = owner.Engine.GetTransform(instance);
        if ((flags & KeepTransforms) == 0)
        {
            if (MaterialStates.ViewSpaceLights(pipeline))
            {
                PipelineAccess.SetModelView(pipeline, modifier is Transform tr ? worldToView * (tr * objectToWorld) : worldToView * objectToWorld);
            }
            else if (modifier != null)
            {
                PipelineAccess.SetWorld(pipeline, objectToWorld);
            }
            else
            {
                PipelineAccess.SetWorld(pipeline, objectToWorld);
                PipelineAccess.SetView(pipeline, worldToView);
            }
        }

        flags |= MaterialRenderFlags.Prebound | MaterialRenderFlags.PersistentIndices | MaterialRenderFlags.PersistentVertices;

        VMeshData data = mesh.Data;
        MaterialContext context = new()
        {
            Instance = instance,
            ObjectToWorld = objectToWorld,
            WorldToView = worldToView,
            Vertices = vertices,
            Indices = data.Indices.AsMemory(Math.Min(Ref.StartIndex, data.Indices.Length)),
        };

        int startIndex = 0;
        for (int index = 0; index < Ref.GroupCount; index++)
        {
            int groupNumber = Ref.StartGroup + index;
            VMeshGroup group = data.Groups[groupNumber];
            IMaterial? groupMaterial = mesh.Materials[groupNumber];

            context.Material = null;
            if (material != null)
            {
                context.Material = groupMaterial;
                groupMaterial = material;
            }

            if (groupMaterial != null)
            {
                if (!GetBuffers(out MaterialVertexBuffer vertexBuffer, out MaterialIndexBuffer indexBuffer))
                {
                    return false;
                }
                context.VertexBuffer = vertexBuffer;
                context.IndexBuffer = indexBuffer;
                groupMaterial.Apply(context);
                groupMaterial.Render(context, data.PrimitiveType, group.StartVertex, (ushort)(group.EndVertex - group.StartVertex + 1),
                    startIndex, group.IndexCount, flags);
                groupMaterial.Unapply(context);
            }

            startIndex += group.IndexCount;
        }
        return true;
    }

    public bool GetBuffers(out MaterialVertexBuffer vertexBuffer, out MaterialIndexBuffer indexBuffer)
    {
        vertexBuffer = default;
        indexBuffer = default;
        if (Mesh?.Group is not VMeshBufferGroup group || group.SelectVertexBuffer() < 0)
        {
            return false;
        }
        vertexBuffer = Mesh.VertexBuffer with { BaseVertex = Mesh.VertexBuffer.BaseVertex + Ref.StartVertex };
        if (group.SelectIndexBuffer(vertexBuffer.BaseVertex) < 0)
        {
            return false;
        }
        indexBuffer = new MaterialIndexBuffer(Mesh.IndexBuffer.Handle, Mesh.IndexBuffer.BaseIndex + Ref.StartIndex);
        return true;
    }

    public GraphicsResult HookUp()
    {
        if (Mesh == null)
        {
            if (owner.Library.Find(Ref.MeshCrc) is not VMeshEntry found)
            {
                return GraphicsResult.Failed;
            }
            found.AddReference();
            Mesh = found;
            vertices = found.Describe(Ref.StartVertex, Ref.VertexCount);
        }
        if (owner.Materials == null)
        {
            return GraphicsResult.Failed;
        }

        bool missing = false;
        for (int index = 0; index < Ref.GroupCount; index++)
        {
            int groupNumber = Ref.StartGroup + index;
            uint crc = Mesh.Data.Groups[groupNumber].MaterialCrc;
            if (crc != 0 && owner.Materials.FindMaterial(crc) is IMaterial found)
            {
                Mesh.Materials[groupNumber] = found;
            }
            else
            {
                Log.Notice($" VMESH: couldnt find material {crc}");
                missing = true;
            }
        }
        return missing ? GraphicsResult.NotFound : GraphicsResult.Ok;
    }

    internal void Cleanup()
    {
        UnlockFaceGroup();
        if (Mesh != null)
        {
            Array.Clear(Mesh.Materials, Ref.StartGroup, Ref.GroupCount);
            Mesh.Release();
            Mesh = null;
        }
    }

    public int FaceGroupCount => Ref.GroupCount;

    public GraphicsResult LockFaceGroup(int faceGroup)
    {
        if (lockedFaceGroup >= 0 || (uint)faceGroup >= Ref.GroupCount)
        {
            return GraphicsResult.Failed;
        }
        lockedFaceGroup = faceGroup;
        return GraphicsResult.Ok;
    }

    public GraphicsResult UnlockFaceGroup()
    {
        if (lockedFaceGroup < 0)
        {
            return GraphicsResult.Failed;
        }
        lockedFaceGroup = -1;
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetFaceGroupPrimitiveType(out uint primitiveType)
    {
        primitiveType = Mesh?.Data.PrimitiveType ?? 0;
        return lockedFaceGroup < 0 || Mesh == null ? GraphicsResult.Failed : GraphicsResult.Ok;
    }

    public GraphicsResult GetFaceGroupMaterial(out IMaterial? material)
    {
        material = null;
        if (lockedFaceGroup < 0 || Mesh == null)
        {
            return GraphicsResult.Failed;
        }
        material = Mesh.Materials[Ref.StartGroup + lockedFaceGroup];
        return GraphicsResult.Ok;
    }

    public GraphicsResult LockFaceGroupData(uint elements)
    {
        if (lockedFaceGroup < 0 || Mesh == null)
        {
            return GraphicsResult.Failed;
        }
        return VMeshData.HasElement(Mesh.Data.VertexFormat, elements) ? GraphicsResult.Ok : GraphicsResult.NotFound;
    }

    public GraphicsResult GetFaceGroupData(uint element, out int offset, out int stride, out int size, out int count)
    {
        offset = stride = size = count = 0;
        if (lockedFaceGroup < 0 || Mesh == null || !Mesh.Data.GetElement(element, Ref.StartVertex, out offset, out size, out stride))
        {
            return GraphicsResult.Failed;
        }
        count = Ref.VertexCount;
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetFaceGroupIndices(out ReadOnlyMemory<ushort> indices)
    {
        indices = default;
        if (lockedFaceGroup < 0 || Mesh == null)
        {
            return GraphicsResult.Failed;
        }
        int groupNumber = Ref.StartGroup + lockedFaceGroup;
        indices = Clamped(Mesh.Data.Indices, groupNumber * 3, Mesh.Data.Groups[groupNumber].IndexCount);
        return GraphicsResult.Ok;
    }

    GraphicsResult IMesh.LockFaceGroupIndices(uint elements) => LockFaceGroupData(elements);

    GraphicsResult IMesh.GetFaceGroupData<T>(uint element, out ReadOnlySpan<T> data, out uint stride, out uint size, out uint count)
    {
        GraphicsResult result = GetFaceGroupData(element, out int offset, out int itemStride, out int itemSize, out int itemCount);
        data = result == GraphicsResult.Ok ? MemoryMarshal.Cast<byte, T>(Mesh!.Data.Bytes.AsSpan(offset)) : default;
        (stride, size, count) = ((uint)itemStride, (uint)itemSize, (uint)itemCount);
        return result;
    }

    GraphicsResult IMesh.GetFaceGroupIndices(uint element, out ReadOnlySpan<ushort> indices, out uint count)
    {
        GraphicsResult result = GetFaceGroupIndices(out ReadOnlyMemory<ushort> memory);
        indices = memory.Span;
        count = (uint)memory.Length;
        return result;
    }

    public bool TryGetEdges(int faceGroup, out MeshEdges? edges)
    {
        edges = null;
        if (LockFaceGroup(faceGroup) != GraphicsResult.Ok)
        {
            return false;
        }
        LockFaceGroupData(MeshElements.Edges | MeshElements.EdgeAngles);
        UnlockFaceGroup();
        return true;
    }

    public int VertexCount => Ref.VertexCount;

    public int IndexCount => Ref.IndexCount;

    public GraphicsResult CopyVertices(Span<byte> destination, uint vertexFormat, int start, int count)
    {
        if (Mesh == null)
        {
            return GraphicsResult.Failed;
        }
        vertices.Copy(destination, vertexFormat, start, count);
        return GraphicsResult.Ok;
    }

    public GraphicsResult CopyIndices(Span<ushort> destination, int count)
    {
        if (count != Ref.IndexCount || Mesh == null)
        {
            return GraphicsResult.Failed;
        }
        Clamped(Mesh.Data.Indices, Ref.StartGroup * 3, count).Span.CopyTo(destination);
        return GraphicsResult.Ok;
    }

    private static ReadOnlyMemory<ushort> Clamped(ushort[] indices, int start, int count)
    {
        start = Math.Min(start, indices.Length);
        return indices.AsMemory(start, Math.Min(count, indices.Length - start));
    }
}
