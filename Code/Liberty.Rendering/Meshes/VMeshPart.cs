using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshPart : MeshPart, IMesh
{
    private const string DirectoryName = "VMeshPart";

    private readonly VMeshLibrary _library;
    private readonly MaterialLibrary? _materials;
    private VertexBufferDescription _vertices = new();
    private int _instanceCount;

    private VMeshPart(VMeshLibrary library, MaterialLibrary? materials, VMeshRef meshReference)
    {
        _library = library;
        _materials = materials;
        MeshReference = meshReference;
        HookUp();
    }

    internal static VMeshPart? Load(UtfEntry directory, VMeshLibrary library, MaterialLibrary? materials) =>
        directory.Directory(DirectoryName) is UtfEntry partDirectory ? new VMeshPart(library, materials, VMeshRef.Read(partDirectory)) : null;

    public VMeshRef MeshReference { get; }

    public VMeshEntry? Mesh { get; private set; }

    public override Vector Centroid => MeshReference.Center;

    public override void GetBoundingBox(Span<float> box) => MeshReference.BoundingBox.CopyTo(box);

    internal override void CreateInstance(EngineInstance instance)
    {
        _instanceCount++;
        instance.GetBoundingSphere(out float radius, out _, recurse: false);
        if (radius <= 0.0f)
        {
            instance.SetBoundingSphere(MeshReference.Radius, MeshReference.Center, recurse: false);
        }
    }

    internal override void DestroyInstance(EngineInstance instance)
    {
        if (--_instanceCount <= 0 && Mesh?.Group is VMeshBufferGroup group)
        {
            group.DestroyVertexBuffer();
            group.DestroyIndexBuffer();
        }
    }

    internal override void Render(RenderPipeline pipeline, IRenderCamera camera, EngineInstance instance, RenderOptions options, Transform? modifier, MaterialBase? material)
    {
        if (Mesh is not VMeshEntry mesh)
        {
            return;
        }

        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = instance.Transform;
        pipeline.SetObjectTransform(worldToView, objectToWorld, modifier == null, modifier);

        DrawOptions drawOptions = SortedDraw(options) with { Prebound = true, PersistentIndices = true, PersistentVertices = true };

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
            MaterialBase? groupMaterial = mesh.Materials[groupNumber];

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
                    return;
                }
                context.VertexBuffer = vertexBuffer;
                context.IndexBuffer = indexBuffer;
                groupMaterial.Submit(context, data.PrimitiveType, group.StartVertex, (ushort)(group.EndVertex - group.StartVertex + 1),
                    startIndex, group.IndexCount, drawOptions);
            }

            startIndex += group.IndexCount;
        }
    }

    public bool GetBuffers(out MaterialVertexBuffer vertexBuffer, out MaterialIndexBuffer indexBuffer)
    {
        vertexBuffer = default;
        indexBuffer = default;
        if (Mesh?.Group is not VMeshBufferGroup group || !group.PrepareVertexBuffer() || !group.PrepareIndexBuffer())
        {
            return false;
        }
        vertexBuffer = Mesh.VertexBuffer with { BaseVertex = Mesh.VertexBuffer.BaseVertex + MeshReference.StartVertex };
        indexBuffer = new MaterialIndexBuffer(Mesh.IndexBuffer.Handle, Mesh.IndexBuffer.BaseIndex + MeshReference.StartIndex);
        return true;
    }

    public override void HookUp()
    {
        if (Mesh == null)
        {
            if (_library.Find(MeshReference.MeshCrc) is not VMeshEntry found)
            {
                return;
            }
            found.AddReference();
            Mesh = found;
            _vertices = found.Describe(MeshReference.StartVertex, MeshReference.VertexCount);
        }
        if (_materials == null)
        {
            return;
        }

        for (int index = 0; index < MeshReference.GroupCount; index++)
        {
            int groupNumber = MeshReference.StartGroup + index;
            uint crc = Mesh.Data.Groups[groupNumber].MaterialCrc;
            if (crc != 0 && _materials.FindMaterial(crc) is MaterialBase found)
            {
                Mesh.Materials[groupNumber] = found;
            }
            else
            {
                Log.Notice($" VMESH: couldnt find material {crc}");
            }
        }
    }

    internal override void Destroy()
    {
        if (Mesh != null)
        {
            Array.Clear(Mesh.Materials, MeshReference.StartGroup, MeshReference.GroupCount);
            Mesh.Release();
            Mesh = null;
        }
    }

    public int FaceGroupCount => MeshReference.GroupCount;

    public MeshFaceGroup FaceGroup(int faceGroup) => new(Mesh?.Data.PrimitiveType ?? default,
        (uint)faceGroup < MeshReference.GroupCount ? Mesh?.Materials[MeshReference.StartGroup + faceGroup] : null, MeshEdges.None);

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

    public void CopyIndices(Span<ushort> destination)
    {
        if (destination.Length != MeshReference.IndexCount || Mesh == null)
        {
            return;
        }
        Clamped(Mesh.Data.Indices, MeshReference.StartIndex, destination.Length).Span.CopyTo(destination);
    }

    private static ReadOnlyMemory<ushort> Clamped(ushort[] indices, int start, int count)
    {
        start = Math.Min(start, indices.Length);
        return indices.AsMemory(start, Math.Min(count, indices.Length - start));
    }
}
