using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Engine.Components;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Meshes;

public readonly record struct TriMeshItem(byte[]? Data, int Size, int Count, uint[]? Indices);

public sealed class TriMeshFaceGroupData
{
    public uint MaterialId { get; init; }

    public bool Strip { get; init; }

    public ushort[]? FaceIndices { get; init; }

    public int MinVertex { get; init; }

    public int MaxVertex { get; init; }

    public ushort[]? EdgeIndices { get; init; }

    public float[]? EdgeAngles { get; init; }
}

public sealed class TriMeshAnimation
{
    public required uint[] Lookup { get; init; }

    public uint FrameCount { get; init; }

    public float[]? Frames { get; init; }

    public float Fps { get; init; }

    public uint Interpolate { get; init; }

    public float Duration { get; init; }
}

public sealed class TriMeshData
{
    private const int VectorSize = 12;
    private const int CoordinateSize = 8;
    private const int ColorSize = 4;

    private readonly float[] boundingBox = new float[6];
    private Vector centroid;
    private Vector sphereCenter;
    private float sphereRadius = -1.0f;
    private bool boxValid;
    private bool sphereValid;

    private TriMeshData()
    {
    }

    public bool HasGeometry { get; private set; }

    public bool HasFaceGroups { get; private set; }

    public int VertexCount { get; private set; }

    public TriMeshItem Points { get; private set; }

    public TriMeshItem Normals { get; private set; }

    public TriMeshItem Uv0 { get; private set; }

    public TriMeshItem Uv1 { get; private set; }

    public TriMeshItem Colors { get; private set; }

    public TriMeshAnimation? Animation { get; private set; }

    public IReadOnlyList<TriMeshFaceGroupData> FaceGroups { get; private set; } = [];

    public static TriMeshData? Load(UtfEntry directory, bool tristrips)
    {
        if (MeshFile.Directory(directory, "Mesh") is not UtfEntry mesh)
        {
            return null;
        }
        TriMeshData data = new();
        if (MeshFile.Directory(mesh, "Geometry") is UtfEntry geometry)
        {
            data.HasGeometry = true;
            byte[]? points = MeshFile.Read(geometry, "Points");
            uint[]? pointIndices = ReadArray<uint>(geometry, "Point_indices");
            data.VertexCount = pointIndices?.Length ?? 0;
            data.Points = new TriMeshItem(points, VectorSize, (points?.Length ?? 0) / VectorSize, pointIndices);
            data.Normals = data.LoadItem(geometry, "Vertex_normals", "Vertex_normal_indices", VectorSize);
            data.Uv0 = data.LoadItem(geometry, "UV0", "UV0_indices", CoordinateSize);
            data.Uv1 = data.LoadItem(geometry, "UV1", "UV1_indices", CoordinateSize);
            data.Colors = data.LoadItem(geometry, "Color0", "Color0_indices", ColorSize);
            if (ReadArray<uint>(geometry, "UV0_anim_lookup") is { Length: > 0 } lookup)
            {
                uint frameCount = ReadValue<uint>(geometry, "UV0_frame_count");
                float fps = ReadValue<float>(geometry, "UV0_fps");
                data.Animation = new TriMeshAnimation
                {
                    Lookup = lookup,
                    FrameCount = frameCount,
                    Frames = ReadArray<float>(geometry, "UV0_anim"),
                    Fps = fps,
                    Interpolate = ReadValue<uint>(geometry, "UV0_interpolate"),
                    Duration = (float)(frameCount - 1) / fps,
                };
            }
        }
        if (MeshFile.Directory(mesh, "Face_groups") is UtfEntry groups)
        {
            data.HasFaceGroups = true;
            List<TriMeshFaceGroupData> faceGroups = [];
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
            data.FaceGroups = faceGroups;
        }
        return data;
    }

    public TriMeshData Clone()
    {
        TriMeshData copy = (TriMeshData)MemberwiseClone();
        copy.Animation = null;
        return copy;
    }

    public void GetBoundingBox(Span<float> box)
    {
        if (!boxValid)
        {
            Array.Clear(boundingBox);
            ReadOnlySpan<Vector> points = PointSpan;
            if (points.Length != 0)
            {
                boundingBox[0] = boundingBox[1] = points[0].X;
                boundingBox[2] = boundingBox[3] = points[0].Y;
                boundingBox[4] = boundingBox[5] = points[0].Z;
                for (int i = 1; i < points.Length; i++)
                {
                    Bound(points[i].X, 0);
                    Bound(points[i].Y, 2);
                    Bound(points[i].Z, 4);
                }
                boxValid = true;
            }
        }
        boundingBox.CopyTo(box);
    }

    public void GetBoundingSphere(out Vector center, out float radius)
    {
        if (!sphereValid)
        {
            sphereCenter = default;
            sphereRadius = 0.0f;
            ReadOnlySpan<Vector> points = PointSpan;
            if (points.Length != 0)
            {
                int minX = 0, maxX = 0, minY = 0, maxY = 0, minZ = 0, maxZ = 0;
                for (int i = 1; i < points.Length; i++)
                {
                    Extreme(i, points[i].X, points[minX].X, points[maxX].X, ref minX, ref maxX);
                    Extreme(i, points[i].Y, points[minY].Y, points[maxY].Y, ref minY, ref maxY);
                    Extreme(i, points[i].Z, points[minZ].Z, points[maxZ].Z, ref minZ, ref maxZ);
                }
                float dx = points[maxX].X - points[minX].X;
                float dy = points[maxY].Y - points[minY].Y;
                float dz = points[maxZ].Z - points[minZ].Z;
                float largest = dx > dy ? dx : dy;
                largest = largest > dz ? largest : dz;
                sphereCenter = 0.5f * new Vector(points[minX].X + points[maxX].X, points[maxY].Y + points[minY].Y, points[maxZ].Z + points[minZ].Z);
                sphereRadius = 0.5f * largest;
                float squared = sphereRadius * sphereRadius;
                foreach (Vector point in points)
                {
                    Vector delta = point - sphereCenter;
                    float distanceSquared = delta.Y * delta.Y + delta.Z * delta.Z + delta.X * delta.X;
                    if (distanceSquared > squared)
                    {
                        float distance = MathF.Sqrt(distanceSquared);
                        sphereRadius = 0.5f * (sphereRadius + distance);
                        squared = sphereRadius * sphereRadius;
                        float offset = distance - sphereRadius;
                        sphereCenter = (sphereRadius * sphereCenter + offset * point) / distance;
                    }
                }
                sphereValid = true;
            }
        }
        center = sphereCenter;
        radius = sphereRadius;
    }

    public Vector GetCentroid()
    {
        if (sphereValid)
        {
            return centroid;
        }
        centroid = default;
        ReadOnlySpan<Vector> points = PointSpan;
        if (points.Length != 0)
        {
            for (int i = 0; i < points.Length; i++)
            {
                centroid += points[0];
            }
            centroid /= points.Length;
        }
        return centroid;
    }

    private ReadOnlySpan<Vector> PointSpan => MemoryMarshal.Cast<byte, Vector>(Points.Data.AsSpan(0, Points.Count * VectorSize));

    private void Bound(float value, int max)
    {
        if (value > boundingBox[max])
        {
            boundingBox[max] = value;
        }
        else if (value < boundingBox[max + 1])
        {
            boundingBox[max + 1] = value;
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

    private TriMeshItem LoadItem(UtfEntry geometry, string dataName, string indicesName, int size)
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
        return new TriMeshItem(data, size, count, indices);
    }

    private static TriMeshFaceGroupData LoadFaceGroup(UtfEntry folder, bool tristrips)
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
        if (strip && !tristrips)
        {
            faces = StripToList(faces!);
            strip = false;
        }
        else if (!strip)
        {
            faces = ReadArray<ushort>(folder, "Face_indices");
        }
        (int min, int max) = MakeRelative(faces);
        return new TriMeshFaceGroupData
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
        for (int i = 0; i < indices.Length; i++)
        {
            indices[i] -= (ushort)min;
        }
        return (min, max);
    }

    private static ushort[] StripToList(ushort[] strip)
    {
        List<ushort> list = [];
        for (int t = 0; t + 2 < strip.Length; t++)
        {
            ushort i0 = strip[t], i1 = strip[t + 1], i2 = strip[t + 2];
            if (i0 != i1 && i1 != i2 && i2 != i0)
            {
                list.Add(i0);
                list.Add((t & 1) != 0 ? i2 : i1);
                list.Add((t & 1) != 0 ? i1 : i2);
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
