using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Engine.Components;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Meshes;

public sealed class TriangleMeshData
{
    private const int VectorSize = 12;
    private const int CoordinateSize = 8;
    private const int ColorSize = 4;

    private readonly float[] _boundingBox = new float[6];
    private Vector _centroid;
    private Vector _sphereCenter;
    private float _sphereRadius = -1.0f;
    private bool _boxValid;
    private bool _sphereValid;

    private TriangleMeshData()
    {
    }

    public bool HasGeometry { get; private set; }

    public bool HasFaceGroups { get; private set; }

    public int VertexCount { get; private set; }

    public TriangleMeshItem Points { get; private set; }

    public TriangleMeshItem Normals { get; private set; }

    public TriangleMeshItem Uv0 { get; private set; }

    public TriangleMeshItem Uv1 { get; private set; }

    public TriangleMeshItem Colors { get; private set; }

    public TriangleMeshAnimation? Animation { get; private set; }

    public IReadOnlyList<TriangleMeshFaceGroupData> FaceGroups { get; private set; } = [];

    public static TriangleMeshData? Load(UtfEntry directory, bool tristrips)
    {
        if (MeshFile.Directory(directory, "Mesh") is not UtfEntry mesh)
        {
            return null;
        }
        TriangleMeshData meshData = new();
        if (MeshFile.Directory(mesh, "Geometry") is UtfEntry geometry)
        {
            meshData.HasGeometry = true;
            byte[]? points = MeshFile.Read(geometry, "Points");
            uint[]? pointIndices = ReadArray<uint>(geometry, "Point_indices");
            meshData.VertexCount = pointIndices?.Length ?? 0;
            meshData.Points = new TriangleMeshItem(points, VectorSize, (points?.Length ?? 0) / VectorSize, pointIndices);
            meshData.Normals = meshData.LoadItem(geometry, "Vertex_normals", "Vertex_normal_indices", VectorSize);
            meshData.Uv0 = meshData.LoadItem(geometry, "UV0", "UV0_indices", CoordinateSize);
            meshData.Uv1 = meshData.LoadItem(geometry, "UV1", "UV1_indices", CoordinateSize);
            meshData.Colors = meshData.LoadItem(geometry, "Color0", "Color0_indices", ColorSize);
            if (ReadArray<uint>(geometry, "UV0_anim_lookup") is { Length: > 0 } lookup)
            {
                uint frameCount = ReadValue<uint>(geometry, "UV0_frame_count");
                float fps = ReadValue<float>(geometry, "UV0_fps");
                meshData.Animation = new TriangleMeshAnimation
                {
                    Lookup = lookup,
                    FrameCount = frameCount,
                    Frames = ReadArray<float>(geometry, "UV0_anim"),
                    Fps = fps,
                    Interpolate = ReadValue<uint>(geometry, "UV0_interpolate") != 0,
                    Duration = (float)(frameCount - 1) / fps,
                };
            }
        }
        if (MeshFile.Directory(mesh, "Face_groups") is UtfEntry groups)
        {
            meshData.HasFaceGroups = true;
            List<TriangleMeshFaceGroupData> faceGroups = [];
            if (MeshFile.Read(groups, "Count") is byte[] count && MemoryMarshal.TryRead(count, out uint groupCount))
            {
                for (uint group = 0; group < groupCount; group++)
                {
                    if (MeshFile.Directory(groups, $"Group{(int)group}") is UtfEntry folder)
                    {
                        faceGroups.Add(LoadFaceGroup(folder, tristrips));
                    }
                }
            }
            meshData.FaceGroups = faceGroups;
        }
        return meshData;
    }

    public void GetBoundingBox(Span<float> box)
    {
        if (!_boxValid)
        {
            Array.Clear(_boundingBox);
            ReadOnlySpan<Vector> points = PointSpan;
            if (points.Length != 0)
            {
                _boundingBox[0] = _boundingBox[1] = points[0].X;
                _boundingBox[2] = _boundingBox[3] = points[0].Y;
                _boundingBox[4] = _boundingBox[5] = points[0].Z;
                for (int pointIndex = 1; pointIndex < points.Length; pointIndex++)
                {
                    Bound(points[pointIndex].X, 0);
                    Bound(points[pointIndex].Y, 2);
                    Bound(points[pointIndex].Z, 4);
                }
                _boxValid = true;
            }
        }
        _boundingBox.CopyTo(box);
    }

    public void GetBoundingSphere(out Vector center, out float radius)
    {
        if (!_sphereValid)
        {
            _sphereCenter = default;
            _sphereRadius = 0.0f;
            ReadOnlySpan<Vector> points = PointSpan;
            if (points.Length != 0)
            {
                int minX = 0, maxX = 0, minY = 0, maxY = 0, minZ = 0, maxZ = 0;
                for (int pointIndex = 1; pointIndex < points.Length; pointIndex++)
                {
                    Extreme(pointIndex, points[pointIndex].X, points[minX].X, points[maxX].X, ref minX, ref maxX);
                    Extreme(pointIndex, points[pointIndex].Y, points[minY].Y, points[maxY].Y, ref minY, ref maxY);
                    Extreme(pointIndex, points[pointIndex].Z, points[minZ].Z, points[maxZ].Z, ref minZ, ref maxZ);
                }
                float spanX = points[maxX].X - points[minX].X;
                float spanY = points[maxY].Y - points[minY].Y;
                float spanZ = points[maxZ].Z - points[minZ].Z;
                float largest = spanX > spanY ? spanX : spanY;
                largest = largest > spanZ ? largest : spanZ;
                _sphereCenter = 0.5f * new Vector(points[minX].X + points[maxX].X, points[maxY].Y + points[minY].Y, points[maxZ].Z + points[minZ].Z);
                _sphereRadius = 0.5f * largest;
                float squared = _sphereRadius * _sphereRadius;
                foreach (Vector point in points)
                {
                    Vector delta = point - _sphereCenter;
                    float distanceSquared = delta.Y * delta.Y + delta.Z * delta.Z + delta.X * delta.X;
                    if (distanceSquared > squared)
                    {
                        float distance = MathF.Sqrt(distanceSquared);
                        _sphereRadius = 0.5f * (_sphereRadius + distance);
                        squared = _sphereRadius * _sphereRadius;
                        float offset = distance - _sphereRadius;
                        _sphereCenter = (_sphereRadius * _sphereCenter + offset * point) / distance;
                    }
                }
                _sphereValid = true;
            }
        }
        center = _sphereCenter;
        radius = _sphereRadius;
    }

    public Vector GetCentroid()
    {
        if (_sphereValid)
        {
            return _centroid;
        }
        _centroid = default;
        ReadOnlySpan<Vector> points = PointSpan;
        if (points.Length != 0)
        {
            for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
            {
                _centroid += points[0];
            }
            _centroid /= points.Length;
        }
        return _centroid;
    }

    private ReadOnlySpan<Vector> PointSpan => MemoryMarshal.Cast<byte, Vector>(Points.Data.AsSpan(0, Points.Count * VectorSize));

    private void Bound(float value, int maxSlot)
    {
        if (value > _boundingBox[maxSlot])
        {
            _boundingBox[maxSlot] = value;
        }
        else if (value < _boundingBox[maxSlot + 1])
        {
            _boundingBox[maxSlot + 1] = value;
        }
    }

    private static void Extreme(int index, float value, float min, float max, ref int minIndex, ref int maxIndex)
    {
        if (value < min)
        {
            minIndex = index;
        }
        else if (value > max)
        {
            maxIndex = index;
        }
    }

    private TriangleMeshItem LoadItem(UtfEntry geometry, string dataName, string indicesName, int size)
    {
        byte[]? data = MeshFile.Read(geometry, dataName);
        int count = (data?.Length ?? 0) / size;
        if (count == 0)
        {
            return default;
        }
        uint[]? indices = ReadArray<uint>(geometry, indicesName);
        if (indices != null)
        {
            VertexCount = indices.Length;
        }
        return new TriangleMeshItem(data, size, count, indices);
    }

    private static TriangleMeshFaceGroupData LoadFaceGroup(UtfEntry folder, bool tristrips)
    {
        uint materialId = 0;
        if (MeshFile.Read(folder, "Material_name") is byte[] name)
        {
            materialId = DacomCrc.Compute(name.AsSpan(0, Math.Min(name.Length, MeshFile.MaterialNameLength - 1)));
        }
        else
        {
            Log.Warning("No Material_name found");
        }
        ushort[]? faces = ReadArray<ushort>(folder, "Tristrip_indices");
        bool strip = faces != null;
        if (faces != null && !tristrips)
        {
            faces = StripToList(faces);
            strip = false;
        }
        else if (!strip)
        {
            faces = ReadArray<ushort>(folder, "Face_indices");
        }
        (int min, int max) = MakeRelative(faces);
        return new TriangleMeshFaceGroupData
        {
            MaterialId = materialId,
            Strip = strip,
            FaceIndices = faces,
            MinVertex = min,
            MaxVertex = max,
            EdgeIndices = ReadArray<ushort>(folder, "Edge_indices"),
            EdgeAngles = ReadArray<float>(folder, "Edge_angles"),
        };
    }

    private static (int Min, int Max) MakeRelative(ushort[]? indices)
    {
        if (indices == null || indices.Length == 0)
        {
            return (0, 0);
        }
        ushort first = indices[0];
        ushort last = indices[^1];
        int min = first < last ? first : last;
        int max = first < last ? last : first;
        foreach (ushort index in indices)
        {
            if (index < min)
            {
                min = index;
            }
            else if (index > max)
            {
                max = index;
            }
        }
        for (int position = 0; position < indices.Length; position++)
        {
            indices[position] -= (ushort)min;
        }
        return (min, max);
    }

    private static ushort[] StripToList(ushort[] strip)
    {
        List<ushort> list = [];
        for (int triangle = 0; triangle + 2 < strip.Length; triangle++)
        {
            ushort corner0 = strip[triangle], corner1 = strip[triangle + 1], corner2 = strip[triangle + 2];
            if (corner0 != corner1 && corner1 != corner2 && corner2 != corner0)
            {
                list.Add(corner0);
                list.Add((triangle & 1) != 0 ? corner2 : corner1);
                list.Add((triangle & 1) != 0 ? corner1 : corner2);
            }
        }
        return [.. list];
    }

    private static T[]? ReadArray<T>(UtfEntry directory, string name) where T : unmanaged
    {
        if (MeshFile.Read(directory, name) is not byte[] bytes)
        {
            return null;
        }
        ReadOnlySpan<T> items = MemoryMarshal.Cast<byte, T>(bytes);
        T[] array = GC.AllocateUninitializedArray<T>(items.Length);
        items.CopyTo(array);
        return array;
    }

    private static T ReadValue<T>(UtfEntry directory, string name) where T : unmanaged =>
        MeshFile.Read(directory, name) is byte[] bytes && MemoryMarshal.TryRead(bytes, out T value) ? value : default;
}
