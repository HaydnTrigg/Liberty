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
            Flags = VertexDescriptionFlags.Indexed,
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

    void IMatHookUp.HookUp()
    {
        HookUp();
    }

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
                MaterialFlags flags when (flags & MaterialFlags.TwoSided) != 0 => TriMeshFaceGroup.TwoSided,
                MaterialFlags flags when (flags & MaterialFlags.OpacityPass) == 0 => 3,
                MaterialFlags flags when (flags & (MaterialFlags.Translucent | MaterialFlags.Batched)) != 0 => 1,
                _ => 0,
            };
        }
        FaceGroups = [.. FaceGroups.OrderBy(group => group.RenderOrder)];
        return !failed;
    }

    public int VertexCount => Data.VertexCount;

    public void CopyVertices(Span<byte> destination, VertexFormat format, int start, int count) => Vertices.Copy(destination, format, start, count);

    public int IndexCount => FaceGroups.Count != 0 ? FaceGroups[0].FaceIndices.Length : 0;

    public void CopyIndices(Span<ushort> destination)
    {
        if (FaceGroups.Count == 0 || destination.Length != FaceGroups[0].FaceIndices.Length)
        {
            return;
        }
        FaceGroups[0].FaceIndices.CopyTo(destination);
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

    public void UnlockFaceGroup()
    {
        if (locked < 0)
        {
            return;
        }
        UnlockFaceGroupIndices();
        locked = -1;
    }

    public void GetFaceGroupPrimitiveType(out uint primitiveType)
    {
        primitiveType = locked >= 0 ? FaceGroups[locked].PrimitiveType : 0;
    }

    public void GetFaceGroupMaterial(out IMaterial? material)
    {
        material = locked >= 0 && FaceGroups[locked].Data.MaterialId != 0 ? FaceGroups[locked].Material : null;
    }

    public GraphicsResult LockFaceGroupData(uint elements) =>
        locked < 0 ? GraphicsResult.Failed : HasElements(FaceGroups[locked], elements) ? GraphicsResult.Ok : GraphicsResult.NotFound;

    public void LockFaceGroupIndices(uint elements)
    {
        if (locked < 0)
        {
            return;
        }
        TriMeshFaceGroup group = FaceGroups[locked];
        if (!HasElements(group, elements))
        {
            return;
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
    }

    public void UnlockFaceGroupIndices()
    {
        if (locked < 0)
        {
            return;
        }
        Array.Clear(lockedIndices);
        lockedAngleIndices = null;
        lockedElements = 0;
    }

    public void GetFaceGroupData(uint element, out Array? data, out int count)
    {
        (data, count) = (null, 0);
        if (locked < 0 || !HasElements(FaceGroups[locked], element))
        {
            return;
        }
        if (element == MeshElements.EdgeAngles)
        {
            TriMeshFaceGroupData group = FaceGroups[locked].Data;
            (data, count) = (group.EdgeAngles, (group.EdgeIndices?.Length ?? 0) / 2);
            return;
        }
        if (element != MeshElements.Edges && Array.IndexOf(IndexedElements, element) < 0)
        {
            return;
        }
        TriMeshItem elementData = ItemOf(element == MeshElements.Edges ? MeshElements.Points : element);
        (data, count) = (elementData.Data, elementData.Count);
    }

    public void GetFaceGroupIndices(uint element, out ushort[]? indices, out int count)
    {
        (indices, count) = (null, 0);
        if (locked < 0)
        {
            return;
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
    }

    GraphicsResult IMesh.LockFaceGroup(int faceGroup) => LockFaceGroup(faceGroup) ? GraphicsResult.Ok : GraphicsResult.Failed;

    void IMesh.UnlockFaceGroup()
    {
        UnlockFaceGroup();
    }

    void IMesh.GetFaceGroupPrimitiveType(out uint primitiveType)
    {
        GetFaceGroupPrimitiveType(out primitiveType);
    }

    void IMesh.GetFaceGroupMaterial(out IMaterial? material)
    {
        GetFaceGroupMaterial(out material);
    }

    void IMesh.GetFaceGroupData<T>(uint element, out ReadOnlySpan<T> data, out uint count)
    {
        GetFaceGroupData(element, out Array? array, out int itemCount);
        data = array switch
        {
            byte[] bytes => MemoryMarshal.Cast<byte, T>(bytes),
            float[] floats => MemoryMarshal.Cast<float, T>(floats),
            _ => default,
        };
        count = (uint)itemCount;
    }

    void IMesh.GetFaceGroupIndices(uint element, out ReadOnlySpan<ushort> indices, out uint count)
    {
        GetFaceGroupIndices(element, out ushort[]? array, out int itemCount);
        indices = array;
        count = (uint)itemCount;
    }

    void IRenderableMesh.CopyVertices(Span<byte> destination, VertexFormat vertexFormat, int start, int count)
    {
        CopyVertices(destination, vertexFormat, start, count);
    }

    void IRenderableMesh.CopyIndices(Span<ushort> destination, int count)
    {
        CopyIndices(destination.Slice(0, count));
    }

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

    private static VertexItem Item(TriMeshItem source) => new(source.Data, source.Size, source.Size, source.Indices, source.Count);

    private static VertexFormat VertexFormatOf(TriMeshData data)
    {
        if (!data.HasGeometry)
        {
            return VertexFormat.None;
        }
        VertexFormat format = VertexFormat.Xyz;
        format |= data.Normals.Data != null ? VertexFormat.Normal : VertexFormat.None;
        format |= data.Uv1.Data != null ? VertexFormat.Texture2 : data.Uv0.Data != null ? VertexFormat.Texture1 : VertexFormat.None;
        format |= data.Colors.Data != null ? VertexFormat.Diffuse : VertexFormat.None;
        return format;
    }
}
