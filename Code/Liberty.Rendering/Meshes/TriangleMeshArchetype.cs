using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriangleMeshArchetype : IMaterialHookUp, IMesh, IRenderableMesh
{
    private const uint ExtraElements = 0xF << 14;

    private static readonly uint[] s_indexedElements = [MeshElements.Points, MeshElements.Normals, MeshElements.Uv0, MeshElements.Uv1, MeshElements.Color0];

    private readonly MaterialLibrary? _library;
    private readonly ushort[]?[] _lockedIndices = new ushort[]?[s_indexedElements.Length];
    private int _locked = -1;
    private uint _lockedElements;
    private ushort[]? _lockedAngleIndices;
    private Vector[]? _edgePoints;

    internal TriangleMeshArchetype(TriangleMeshData data, MaterialLibrary library)
        : this(data, data.HasFaceGroups ? library : null, [.. data.FaceGroups.Select(group => new TriangleMeshFaceGroup(group))])
    {
        HookUp();
    }

    private TriangleMeshArchetype(TriangleMeshData data, MaterialLibrary? library, List<TriangleMeshFaceGroup> faceGroups)
    {
        Data = data;
        _library = library;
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

    public TriangleMeshData Data { get; }

    internal VertexBufferDescription Vertices { get; }

    internal List<TriangleMeshFaceGroup> FaceGroups { get; private set; }

    void IMaterialHookUp.HookUp()
    {
        HookUp();
    }

    public bool HookUp()
    {
        if (_library == null)
        {
            return false;
        }
        bool failed = false;
        foreach (TriangleMeshFaceGroup group in FaceGroups)
        {
            group.Material = group.Data.MaterialId != 0 ? _library.FindMaterial(group.Data.MaterialId) : null;
            failed |= group.Material == null;
            group.RenderOrder = group.Material?.Flags switch
            {
                null => TriangleMeshFaceGroup.NoMaterial,
                MaterialFlags flags when (flags & MaterialFlags.TwoSided) != 0 => TriangleMeshFaceGroup.TwoSided,
                MaterialFlags flags when (flags & MaterialFlags.OpacityPass) == 0 => TriangleMeshFaceGroup.NoOpacityPass,
                MaterialFlags flags when (flags & (MaterialFlags.Translucent | MaterialFlags.Batched)) != 0 => TriangleMeshFaceGroup.Translucent,
                _ => TriangleMeshFaceGroup.OpacityPass,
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
        if (_locked >= 0 || (uint)faceGroup >= (uint)FaceGroups.Count)
        {
            return false;
        }
        _locked = faceGroup;
        return true;
    }

    public void UnlockFaceGroup()
    {
        if (_locked < 0)
        {
            return;
        }
        UnlockFaceGroupIndices();
        _locked = -1;
    }

    public void GetFaceGroupPrimitiveType(out uint primitiveType)
    {
        primitiveType = _locked >= 0 ? FaceGroups[_locked].PrimitiveType : 0;
    }

    public void GetFaceGroupMaterial(out IMaterial? material)
    {
        material = _locked >= 0 && FaceGroups[_locked].Data.MaterialId != 0 ? FaceGroups[_locked].Material : null;
    }

    public GraphicsResult LockFaceGroupData(uint elements) =>
        _locked < 0 ? GraphicsResult.Failed : HasElements(FaceGroups[_locked], elements) ? GraphicsResult.Ok : GraphicsResult.NotFound;

    public void LockFaceGroupIndices(uint elements)
    {
        if (_locked < 0)
        {
            return;
        }
        TriangleMeshFaceGroup group = FaceGroups[_locked];
        if (!HasElements(group, elements))
        {
            return;
        }
        for (int elementIndex = 0; elementIndex < s_indexedElements.Length; elementIndex++)
        {
            uint element = s_indexedElements[elementIndex];
            if ((elements & element) != 0 && (_lockedElements & element) == 0)
            {
                uint[] items = ItemOf(element).Indices!;
                ushort[] faces = group.FaceIndices;
                ushort[] elementIndices = GC.AllocateUninitializedArray<ushort>(faces.Length);
                for (int face = 0; face < faces.Length; face++)
                {
                    elementIndices[face] = (ushort)items[group.Data.MinVertex + faces[face]];
                }
                _lockedIndices[elementIndex] = elementIndices;
                _lockedElements |= element;
            }
        }
        _lockedElements |= elements & MeshElements.Edges;
        if ((elements & MeshElements.EdgeAngles) != 0 && (_lockedElements & MeshElements.EdgeAngles) == 0)
        {
            _lockedAngleIndices = GC.AllocateUninitializedArray<ushort>((group.Data.EdgeIndices?.Length ?? 0) / 2);
            for (int edgeIndex = 0; edgeIndex < _lockedAngleIndices.Length; edgeIndex++)
            {
                _lockedAngleIndices[edgeIndex] = (ushort)edgeIndex;
            }
            _lockedElements |= MeshElements.EdgeAngles;
        }
    }

    public void UnlockFaceGroupIndices()
    {
        if (_locked < 0)
        {
            return;
        }
        Array.Clear(_lockedIndices);
        _lockedAngleIndices = null;
        _lockedElements = 0;
    }

    public void GetFaceGroupData(uint element, out Array? data, out int count)
    {
        (data, count) = (null, 0);
        if (_locked < 0 || !HasElements(FaceGroups[_locked], element))
        {
            return;
        }
        if (element == MeshElements.EdgeAngles)
        {
            TriangleMeshFaceGroupData group = FaceGroups[_locked].Data;
            (data, count) = (group.EdgeAngles, (group.EdgeIndices?.Length ?? 0) / 2);
            return;
        }
        if (element != MeshElements.Edges && Array.IndexOf(s_indexedElements, element) < 0)
        {
            return;
        }
        TriangleMeshItem elementData = ItemOf(element == MeshElements.Edges ? MeshElements.Points : element);
        (data, count) = (elementData.Data, elementData.Count);
    }

    public void GetFaceGroupIndices(uint element, out ushort[]? indices, out int count)
    {
        (indices, count) = (null, 0);
        if (_locked < 0)
        {
            return;
        }
        TriangleMeshFaceGroup group = FaceGroups[_locked];
        int index = Array.IndexOf(s_indexedElements, element);
        (indices, count) = element switch
        {
            MeshElements.Edges => (group.Data.EdgeIndices, group.Data.EdgeIndices?.Length ?? 0),
            MeshElements.EdgeAngles => (_lockedAngleIndices, (group.Data.EdgeIndices?.Length ?? 0) / 2),
            _ when index >= 0 => (_lockedIndices[index], group.FaceIndices.Length),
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

    internal Vector[] EdgePoints => _edgePoints ??= MemoryMarshal.Cast<byte, Vector>(Data.Points.Data.AsSpan(0, Data.Points.Count * 12)).ToArray();

    private bool HasElements(TriangleMeshFaceGroup group, uint elements) =>
        ((elements & MeshElements.Edges) == 0 || group.Data.EdgeIndices != null) &&
        ((elements & MeshElements.EdgeAngles) == 0 || group.Data.EdgeAngles != null) &&
        (elements & ExtraElements) == 0 &&
        Array.TrueForAll(s_indexedElements, element => (elements & element) == 0 || ItemOf(element).Indices != null);

    private TriangleMeshItem ItemOf(uint element) => element switch
    {
        MeshElements.Points => Data.Points,
        MeshElements.Normals => Data.Normals,
        MeshElements.Uv0 => Data.Uv0,
        MeshElements.Uv1 => Data.Uv1,
        _ => Data.Colors,
    };

    private static VertexItem Item(TriangleMeshItem source) => new(source.Data, source.Size, source.Size, source.Indices, source.Count);

    private static VertexFormat VertexFormatOf(TriangleMeshData data)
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
