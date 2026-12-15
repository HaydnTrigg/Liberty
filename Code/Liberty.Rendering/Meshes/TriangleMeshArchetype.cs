using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriangleMeshArchetype : IMaterialHookUp, IMesh, IRenderableMesh
{
    private readonly MaterialLibrary? _library;
    private int _locked = -1;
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
            IsIndexed = true,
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
            group.RenderOrder = group.Material switch
            {
                null => FaceGroupPass.NoMaterial,
                { IsTwoSided: true } => FaceGroupPass.TwoSided,
                { DrawsOpacityPass: false } => FaceGroupPass.NoOpacityPass,
                { IsTranslucent: true } or BatchedMaterial => FaceGroupPass.Translucent,
                _ => FaceGroupPass.Opacity,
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
        _lockedAngleIndices = null;
        _locked = -1;
    }

    public void GetFaceGroupPrimitiveType(out PrimitiveType primitiveType)
    {
        primitiveType = _locked >= 0 ? FaceGroups[_locked].PrimitiveType : default;
    }

    public void GetFaceGroupMaterial(out IMaterial? material)
    {
        material = _locked >= 0 && FaceGroups[_locked].Data.MaterialId != 0 ? FaceGroups[_locked].Material : null;
    }

    public GraphicsResult LockFaceGroupData(bool angles) =>
        _locked < 0 ? GraphicsResult.Failed : HasEdges(FaceGroups[_locked], angles) ? GraphicsResult.Ok : GraphicsResult.NotFound;

    public void LockFaceGroupIndices()
    {
        if (_locked < 0 || _lockedAngleIndices != null || !HasEdges(FaceGroups[_locked], angles: true))
        {
            return;
        }
        _lockedAngleIndices = GC.AllocateUninitializedArray<ushort>((FaceGroups[_locked].Data.EdgeIndices?.Length ?? 0) / 2);
        for (int edgeIndex = 0; edgeIndex < _lockedAngleIndices.Length; edgeIndex++)
        {
            _lockedAngleIndices[edgeIndex] = (ushort)edgeIndex;
        }
    }

    public void GetFaceGroupData(MeshElement element, out Array? data, out int count)
    {
        (data, count) = (null, 0);
        if (_locked < 0)
        {
            return;
        }
        TriangleMeshFaceGroupData group = FaceGroups[_locked].Data;
        if (element == MeshElement.EdgeAngles && group.EdgeAngles != null)
        {
            (data, count) = (group.EdgeAngles, (group.EdgeIndices?.Length ?? 0) / 2);
        }
        else if (element == MeshElement.Edges && group.EdgeIndices != null)
        {
            (data, count) = (Data.Points.Data, Data.Points.Count);
        }
    }

    public void GetFaceGroupIndices(MeshElement element, out ushort[]? indices, out int count)
    {
        (indices, count) = (null, 0);
        if (_locked < 0)
        {
            return;
        }
        TriangleMeshFaceGroup group = FaceGroups[_locked];
        (indices, count) = element switch
        {
            MeshElement.Edges => (group.Data.EdgeIndices, group.Data.EdgeIndices?.Length ?? 0),
            MeshElement.EdgeAngles => (_lockedAngleIndices, (group.Data.EdgeIndices?.Length ?? 0) / 2),
            _ => (null, 0),
        };
    }

    GraphicsResult IMesh.LockFaceGroup(int faceGroup) => LockFaceGroup(faceGroup) ? GraphicsResult.Ok : GraphicsResult.Failed;

    void IMesh.UnlockFaceGroup()
    {
        UnlockFaceGroup();
    }

    void IMesh.GetFaceGroupPrimitiveType(out PrimitiveType primitiveType)
    {
        GetFaceGroupPrimitiveType(out primitiveType);
    }

    void IMesh.GetFaceGroupMaterial(out IMaterial? material)
    {
        GetFaceGroupMaterial(out material);
    }

    void IMesh.GetFaceGroupData<T>(MeshElement element, out ReadOnlySpan<T> data, out uint count)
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

    void IMesh.GetFaceGroupIndices(MeshElement element, out ReadOnlySpan<ushort> indices, out uint count)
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

    private static bool HasEdges(TriangleMeshFaceGroup group, bool angles) =>
        group.Data.EdgeIndices != null && (!angles || group.Data.EdgeAngles != null);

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
