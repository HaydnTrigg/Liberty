using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

internal sealed class TriMeshFaceGroup(TriMeshFaceGroupData data)
{
    public const int NoMaterial = 4;

    public const int TwoSided = 2;

    public TriMeshFaceGroupData Data { get; } = data;

    public IMaterial? Material { get; set; }

    public int RenderOrder { get; set; } = NoMaterial;

    public uint PrimitiveType => Data.Strip ? D3D8Values.PrimitiveTriangleStrip : D3D8Values.PrimitiveTriangleList;

    public ushort[] FaceIndices => Data.FaceIndices ?? [];
}

public sealed class TriMeshArchetype : IMatHookUp, IMesh, IRenderableMesh
{
    private const uint ExtraElements = 0xF << 14;

    private static readonly uint[] IndexedElements = [MeshElements.Points, MeshElements.Normals, MeshElements.Uv0, MeshElements.Uv1, MeshElements.Color0];

    private readonly MaterialLibrary? library;
    private readonly ushort[]?[] lockedIndices = new ushort[]?[IndexedElements.Length];
    private int locked = -1;
    private uint lockedElements;
    private ushort[]? lockedAngleIndices;
    private Vector[]? edgePoints;

    internal TriMeshArchetype(TriMeshData data, MaterialLibrary library)
        : this(data, data.HasFaceGroups ? library : null, [.. data.FaceGroups.Select(group => new TriMeshFaceGroup(group))])
    {
        HookUp();
    }

    private TriMeshArchetype(TriMeshData data, MaterialLibrary? library, List<TriMeshFaceGroup> faceGroups)
    {
        Data = data;
        this.library = library;
        FaceGroups = faceGroups;
        Vertices = new VertexBufferDescription
        {
            Flags = VertexBufferDescription.Indexed,
            Format = VertexFormatOf(data),
            VertexCount = data.VertexCount,
            Positions = Item(data.Points),
            Normals = Item(data.Normals),
            Colors = Item(data.Colors),
        };
        Vertices.MapCoordinates[0] = Item(data.Uv0);
        Vertices.MapCoordinates[1] = Item(data.Uv1);
    }

    public TriMeshData Data { get; }

    internal VertexBufferDescription Vertices { get; }

    internal List<TriMeshFaceGroup> FaceGroups { get; private set; }

    internal TriMeshArchetype Clone() =>
        new(Data.Clone(), null, [.. FaceGroups.Select(group => new TriMeshFaceGroup(group.Data) { Material = group.Material, RenderOrder = group.RenderOrder })]);

    GraphicsResult IMatHookUp.HookUp() => HookUp() ? GraphicsResult.Ok : GraphicsResult.Failed;

    public bool HookUp()
    {
        if (library == null)
        {
            return false;
        }
        bool failed = false;
        foreach (TriMeshFaceGroup group in FaceGroups)
        {
            group.Material = group.Data.MaterialId != 0 ? library.FindMaterial(group.Data.MaterialId) : null;
            failed |= group.Material == null;
            group.RenderOrder = group.Material?.Flags switch
            {
                null => TriMeshFaceGroup.NoMaterial,
                uint flags when (flags & MaterialFlags.TwoSided) != 0 => TriMeshFaceGroup.TwoSided,
                uint flags when (flags & MaterialFlags.Unknown08) == 0 => 3,
                uint flags when (flags & (MaterialFlags.Translucent | MaterialFlags.Batched)) != 0 => 1,
                _ => 0,
            };
        }
        FaceGroups = [.. FaceGroups.OrderBy(group => group.RenderOrder)];
        return !failed;
    }

    public int VertexCount => Data.VertexCount;

    public void CopyVertices(Span<byte> destination, uint format, int start, int count) => Vertices.Copy(destination, format, start, count);

    public int IndexCount => FaceGroups.Count != 0 ? FaceGroups[0].FaceIndices.Length : 0;

    public bool CopyIndices(Span<ushort> destination)
    {
        if (FaceGroups.Count == 0 || destination.Length != FaceGroups[0].FaceIndices.Length)
        {
            return false;
        }
        FaceGroups[0].FaceIndices.CopyTo(destination);
        return true;
    }

    public int FaceGroupCount => FaceGroups.Count;

    public bool LockFaceGroup(int faceGroup)
    {
        if (locked >= 0 || (uint)faceGroup >= (uint)FaceGroups.Count)
        {
            return false;
        }
        locked = faceGroup;
        return true;
    }

    public bool UnlockFaceGroup()
    {
        if (locked < 0)
        {
            return false;
        }
        UnlockFaceGroupIndices();
        locked = -1;
        return true;
    }

    public bool GetFaceGroupPrimitiveType(out uint primitiveType)
    {
        primitiveType = locked >= 0 ? FaceGroups[locked].PrimitiveType : 0;
        return locked >= 0;
    }

    public bool GetFaceGroupMaterial(out IMaterial? material)
    {
        material = locked >= 0 && FaceGroups[locked].Data.MaterialId != 0 ? FaceGroups[locked].Material : null;
        return locked >= 0;
    }

    public GraphicsResult LockFaceGroupData(uint elements) =>
        locked < 0 ? GraphicsResult.Failed : HasElements(FaceGroups[locked], elements) ? GraphicsResult.Ok : GraphicsResult.NotFound;

    public GraphicsResult LockFaceGroupIndices(uint elements)
    {
        if (locked < 0)
        {
            return GraphicsResult.Failed;
        }
        TriMeshFaceGroup group = FaceGroups[locked];
        if (!HasElements(group, elements))
        {
            return GraphicsResult.NotFound;
        }
        for (int i = 0; i < IndexedElements.Length; i++)
        {
            uint element = IndexedElements[i];
            if ((elements & element) != 0 && (lockedElements & element) == 0)
            {
                uint[] items = ItemOf(element).Indices!;
                ushort[] faces = group.FaceIndices;
                ushort[] list = GC.AllocateUninitializedArray<ushort>(faces.Length);
                for (int face = 0; face < faces.Length; face++)
                {
                    list[face] = (ushort)items[group.Data.MinVertex + faces[face]];
                }
                lockedIndices[i] = list;
                lockedElements |= element;
            }
        }
        lockedElements |= elements & MeshElements.Edges;
        if ((elements & MeshElements.EdgeAngles) != 0 && (lockedElements & MeshElements.EdgeAngles) == 0)
        {
            lockedAngleIndices = GC.AllocateUninitializedArray<ushort>((group.Data.EdgeIndices?.Length ?? 0) / 2);
            for (int i = 0; i < lockedAngleIndices.Length; i++)
            {
                lockedAngleIndices[i] = (ushort)i;
            }
            lockedElements |= MeshElements.EdgeAngles;
        }
        return (lockedElements & elements) == elements ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    public bool UnlockFaceGroupIndices()
    {
        if (locked < 0)
        {
            return false;
        }
        Array.Clear(lockedIndices);
        lockedAngleIndices = null;
        lockedElements = 0;
        return true;
    }

    public bool GetFaceGroupData(uint element, out Array? data, out int stride, out int size, out int count)
    {
        (data, stride, size, count) = (null, 0, 0, 0);
        if (locked < 0 || !HasElements(FaceGroups[locked], element))
        {
            return false;
        }
        if (element == MeshElements.EdgeAngles)
        {
            TriMeshFaceGroupData group = FaceGroups[locked].Data;
            (data, stride, size, count) = (group.EdgeAngles, sizeof(float), sizeof(float), (group.EdgeIndices?.Length ?? 0) / 2);
            return true;
        }
        if (element != MeshElements.Edges && Array.IndexOf(IndexedElements, element) < 0)
        {
            return false;
        }
        TriMeshItem item = ItemOf(element == MeshElements.Edges ? MeshElements.Points : element);
        (data, stride, size, count) = (item.Data, item.Size, item.Size, item.Count);
        return true;
    }

    public bool GetFaceGroupIndices(uint element, out ushort[]? indices, out int count)
    {
        (indices, count) = (null, 0);
        if (locked < 0)
        {
            return false;
        }
        TriMeshFaceGroup group = FaceGroups[locked];
        int index = Array.IndexOf(IndexedElements, element);
        (indices, count) = element switch
        {
            MeshElements.Edges => (group.Data.EdgeIndices, group.Data.EdgeIndices?.Length ?? 0),
            MeshElements.EdgeAngles => (lockedAngleIndices, (group.Data.EdgeIndices?.Length ?? 0) / 2),
            _ when index >= 0 => (lockedIndices[index], group.FaceIndices.Length),
            _ => (null, 0),
        };
        return element == MeshElements.Edges || element == MeshElements.EdgeAngles || index >= 0;
    }

    GraphicsResult IMesh.LockFaceGroup(int faceGroup) => LockFaceGroup(faceGroup) ? GraphicsResult.Ok : GraphicsResult.Failed;

    GraphicsResult IMesh.UnlockFaceGroup() => UnlockFaceGroup() ? GraphicsResult.Ok : GraphicsResult.Failed;

    GraphicsResult IMesh.GetFaceGroupPrimitiveType(out uint primitiveType) =>
        GetFaceGroupPrimitiveType(out primitiveType) ? GraphicsResult.Ok : GraphicsResult.Failed;

    GraphicsResult IMesh.GetFaceGroupMaterial(out IMaterial? material) =>
        GetFaceGroupMaterial(out material) ? GraphicsResult.Ok : GraphicsResult.Failed;

    GraphicsResult IMesh.GetFaceGroupData<T>(uint element, out ReadOnlySpan<T> data, out uint stride, out uint size, out uint count)
    {
        bool found = GetFaceGroupData(element, out Array? array, out int itemStride, out int itemSize, out int itemCount);
        data = array switch
        {
            byte[] bytes => MemoryMarshal.Cast<byte, T>(bytes),
            float[] floats => MemoryMarshal.Cast<float, T>(floats),
            _ => default,
        };
        (stride, size, count) = ((uint)itemStride, (uint)itemSize, (uint)itemCount);
        return found ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    GraphicsResult IMesh.GetFaceGroupIndices(uint element, out ReadOnlySpan<ushort> indices, out uint count)
    {
        bool found = GetFaceGroupIndices(element, out ushort[]? array, out int itemCount);
        indices = array;
        count = (uint)itemCount;
        return found ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    GraphicsResult IRenderableMesh.CopyVertices(Span<byte> destination, uint vertexFormat, int start, int count)
    {
        CopyVertices(destination, vertexFormat, start, count);
        return GraphicsResult.Ok;
    }

    GraphicsResult IRenderableMesh.CopyIndices(Span<ushort> destination, int count) =>
        CopyIndices(destination.Slice(0, count)) ? GraphicsResult.Ok : GraphicsResult.Failed;

    internal Vector[] EdgePoints => edgePoints ??= MemoryMarshal.Cast<byte, Vector>(Data.Points.Data.AsSpan(0, Data.Points.Count * 12)).ToArray();

    private bool HasElements(TriMeshFaceGroup group, uint elements) =>
        ((elements & MeshElements.Edges) == 0 || group.Data.EdgeIndices != null) &&
        ((elements & MeshElements.EdgeAngles) == 0 || group.Data.EdgeAngles != null) &&
        (elements & ExtraElements) == 0 &&
        Array.TrueForAll(IndexedElements, element => (elements & element) == 0 || ItemOf(element).Indices != null);

    private TriMeshItem ItemOf(uint element) => element switch
    {
        MeshElements.Points => Data.Points,
        MeshElements.Normals => Data.Normals,
        MeshElements.Uv0 => Data.Uv0,
        MeshElements.Uv1 => Data.Uv1,
        _ => Data.Colors,
    };

    private static VertexItem Item(TriMeshItem item) => new(item.Data, item.Size, item.Size, item.Indices, item.Count);

    private static uint VertexFormatOf(TriMeshData data)
    {
        if (!data.HasGeometry)
        {
            return 0;
        }
        uint format = VertexFormat.Xyz;
        format |= data.Normals.Data != null ? VertexFormat.Normal : 0;
        format |= data.Uv1.Data != null ? 2u << VertexFormat.TextureCountShift : data.Uv0.Data != null ? 1u << VertexFormat.TextureCountShift : 0;
        format |= data.Colors.Data != null ? VertexFormat.Diffuse : 0;
        return format;
    }
}
