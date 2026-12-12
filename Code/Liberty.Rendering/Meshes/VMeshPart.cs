using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshPart : IMeshEdges, IMaterialHookUp, IMesh, IRenderableMesh
{
    private readonly VMeshRenderer _owner;
    private VertexBufferDescription _vertices = new();

    private int _lockedFaceGroup = -1;

    internal VMeshPart(VMeshRenderer owner, VMeshRef meshReference)
    {
        _owner = owner;
        MeshReference = meshReference;
    }

    public VMeshRef MeshReference { get; }

    public VMeshEntry? Mesh { get; private set; }

    internal int InstanceCount { get; set; }

    public bool Render(IRenderCamera camera, nint instance, MaterialRenderFlags flags, Transform? modifier, IMaterial? material)
    {
        if (Mesh is not VMeshEntry mesh)
        {
            return false;
        }

        RenderPipeline pipeline = _owner.Pipeline;
        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = _owner.Engine.GetTransform(instance);
        if ((flags & MaterialRenderFlags.KeepTransforms) == 0)
        {
            if (MaterialStates.ViewSpaceLights(pipeline))
            {
                pipeline.SetModelView(modifier is Transform modifierTransform ? worldToView * (modifierTransform * objectToWorld) : worldToView * objectToWorld);
            }
            else if (modifier != null)
            {
                pipeline.SetWorld(objectToWorld);
            }
            else
            {
                pipeline.SetWorld(objectToWorld);
                pipeline.SetView(worldToView);
            }
        }

        flags |= MaterialRenderFlags.Prebound | MaterialRenderFlags.PersistentIndices | MaterialRenderFlags.PersistentVertices;

        VMeshData data = mesh.Data;
        MaterialContext context = new()
        {
            Instance = instance,
            ObjectToWorld = objectToWorld,
            WorldToView = worldToView,
            Vertices = _vertices,
            Indices = data.Indices.AsMemory(Math.Min(MeshReference.StartIndex, data.Indices.Length)),
        };

        int startIndex = 0;
        for (int index = 0; index < MeshReference.GroupCount; index++)
        {
            int groupNumber = MeshReference.StartGroup + index;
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
        vertexBuffer = Mesh.VertexBuffer with { BaseVertex = Mesh.VertexBuffer.BaseVertex + MeshReference.StartVertex };
        if (group.SelectIndexBuffer(vertexBuffer.BaseVertex) < 0)
        {
            return false;
        }
        indexBuffer = new MaterialIndexBuffer(Mesh.IndexBuffer.Handle, Mesh.IndexBuffer.BaseIndex + MeshReference.StartIndex);
        return true;
    }

    public void HookUp()
    {
        if (Mesh == null)
        {
            if (_owner.Library.Find(MeshReference.MeshCrc) is not VMeshEntry found)
            {
                return;
            }
            found.AddReference();
            Mesh = found;
            _vertices = found.Describe(MeshReference.StartVertex, MeshReference.VertexCount);
        }
        if (_owner.Materials == null)
        {
            return;
        }

        for (int index = 0; index < MeshReference.GroupCount; index++)
        {
            int groupNumber = MeshReference.StartGroup + index;
            uint crc = Mesh.Data.Groups[groupNumber].MaterialCrc;
            if (crc != 0 && _owner.Materials.FindMaterial(crc) is IMaterial found)
            {
                Mesh.Materials[groupNumber] = found;
            }
            else
            {
                Log.Notice($" VMESH: couldnt find material {crc}");
            }
        }
    }

    internal void Cleanup()
    {
        UnlockFaceGroup();
        if (Mesh != null)
        {
            Array.Clear(Mesh.Materials, MeshReference.StartGroup, MeshReference.GroupCount);
            Mesh.Release();
            Mesh = null;
        }
    }

    public int FaceGroupCount => MeshReference.GroupCount;

    public GraphicsResult LockFaceGroup(int faceGroup)
    {
        if (_lockedFaceGroup >= 0 || (uint)faceGroup >= MeshReference.GroupCount)
        {
            return GraphicsResult.Failed;
        }
        _lockedFaceGroup = faceGroup;
        return GraphicsResult.Ok;
    }

    public void UnlockFaceGroup()
    {
        if (_lockedFaceGroup < 0)
        {
            return;
        }
        _lockedFaceGroup = -1;
    }

    public void GetFaceGroupPrimitiveType(out uint primitiveType)
    {
        primitiveType = Mesh?.Data.PrimitiveType ?? 0;
    }

    public void GetFaceGroupMaterial(out IMaterial? material)
    {
        material = null;
        if (_lockedFaceGroup < 0 || Mesh == null)
        {
            return;
        }
        material = Mesh.Materials[MeshReference.StartGroup + _lockedFaceGroup];
    }

    public GraphicsResult LockFaceGroupData(uint elements)
    {
        if (_lockedFaceGroup < 0 || Mesh == null)
        {
            return GraphicsResult.Failed;
        }
        return VMeshData.HasElement(Mesh.Data.VertexFormat, elements) ? GraphicsResult.Ok : GraphicsResult.NotFound;
    }

    public GraphicsResult GetFaceGroupData(uint element, out int offset, out int count)
    {
        offset = count = 0;
        if (_lockedFaceGroup < 0 || Mesh == null || !Mesh.Data.GetElement(element, MeshReference.StartVertex, out offset, out _, out _))
        {
            return GraphicsResult.Failed;
        }
        count = MeshReference.VertexCount;
        return GraphicsResult.Ok;
    }

    public void GetFaceGroupIndices(out ReadOnlyMemory<ushort> indices)
    {
        indices = default;
        if (_lockedFaceGroup < 0 || Mesh == null)
        {
            return;
        }
        int groupNumber = MeshReference.StartGroup + _lockedFaceGroup;
        indices = Clamped(Mesh.Data.Indices, groupNumber * 3, Mesh.Data.Groups[groupNumber].IndexCount);
    }

    void IMesh.LockFaceGroupIndices(uint elements) => LockFaceGroupData(elements);

    void IMesh.GetFaceGroupData<T>(uint element, out ReadOnlySpan<T> data, out uint count)
    {
        GraphicsResult result = GetFaceGroupData(element, out int offset, out int itemCount);
        data = result == GraphicsResult.Ok ? MemoryMarshal.Cast<byte, T>(Mesh!.Data.Bytes.AsSpan(offset)) : default;
        count = (uint)itemCount;
    }

    void IMesh.GetFaceGroupIndices(uint element, out ReadOnlySpan<ushort> indices, out uint count)
    {
        GetFaceGroupIndices(out ReadOnlyMemory<ushort> memory);
        indices = memory.Span;
        count = (uint)memory.Length;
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

    public int VertexCount => MeshReference.VertexCount;

    public int IndexCount => MeshReference.IndexCount;

    public void CopyVertices(Span<byte> destination, VertexFormat vertexFormat, int start, int count)
    {
        if (Mesh == null)
        {
            return;
        }
        _vertices.Copy(destination, vertexFormat, start, count);
    }

    public void CopyIndices(Span<ushort> destination, int count)
    {
        if (count != MeshReference.IndexCount || Mesh == null)
        {
            return;
        }
        Clamped(Mesh.Data.Indices, MeshReference.StartGroup * 3, count).Span.CopyTo(destination);
    }

    private static ReadOnlyMemory<ushort> Clamped(ushort[] indices, int start, int count)
    {
        start = Math.Min(start, indices.Length);
        return indices.AsMemory(start, Math.Min(count, indices.Length - start));
    }
}
