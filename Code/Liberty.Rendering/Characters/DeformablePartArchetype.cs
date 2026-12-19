using System;
using System.Collections.Generic;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public sealed class DeformablePartArchetype : DeformableMesh
{
    private const string EyeMaterialType = "EyeMaterial";

    private const int MaximumBlendedBones = 4;

    private uint[] _pointIndices = [];

    private DfmPoint[] _points = [];

    private DfmBoneWeight[] _weights = [];

    private (int Count, int First)[] _pointBones = [];

    private List<ushort>[] _bonePoints = [];

    private bool[] _pointChanged = [];

    private List<int>[] _pointVertices = [];

    private float[] _uvs = [];
    private uint[] _uvIndices = [];

    private bool _sphereValid;
    private Vector _sphereCenter;
    private float _sphereRadius;

    internal DeformablePartArchetype(DeformableComponent component, string name) : base(component, name)
    {
    }

    public List<DfmFaceGroup> FaceGroups { get; } = [];

    public List<DfmUVBone> UVBones { get; } = [];

    public bool Dynamic { get; internal set; }

    private static ushort[] StripToList(ushort[] strip)
    {
        List<ushort> list = [];
        for (int stripIndex = 0; stripIndex + 2 < strip.Length; stripIndex++)
        {
            if (strip[stripIndex] != strip[stripIndex + 1] && strip[stripIndex + 1] != strip[stripIndex + 2] && strip[stripIndex + 2] != strip[stripIndex])
            {
                list.Add(strip[stripIndex]);
                if ((stripIndex & 1) != 0)
                {
                    list.Add(strip[stripIndex + 2]);
                    list.Add(strip[stripIndex + 1]);
                }
                else
                {
                    list.Add(strip[stripIndex + 1]);
                    list.Add(strip[stripIndex + 2]);
                }
            }
        }
        return [.. list];
    }

    private static void RebaseIndices(ushort[] indices, out int minVertex, out int maxVertex)
    {
        minVertex = indices[0];
        maxVertex = indices[0];

        foreach (ushort index in indices)
        {
            if (index < minVertex)
            {
                minVertex = index;
            }
            else if (index > maxVertex)
            {
                maxVertex = index;
            }
        }

        for (int slot = 0; slot < indices.Length; slot++)
        {
            indices[slot] -= (ushort)minVertex;
        }
    }

    private bool LoadFaceGroups(UtfEntry mesh)
    {
        if (mesh.Directory("Face_groups") is not UtfEntry groups)
        {
            return false;
        }

        uint count = 0;
        groups.Read("Count", ref count);

        foreach (UtfEntry entry in groups.Children)
        {
            if (FaceGroups.Count >= count)
            {
                break;
            }
            if (!entry.Name.StartsWith("Group", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            DfmFaceGroup group = new();
            FaceGroups.Add(group);

            if (entry.OpenDirectory() is not UtfEntry groupFile)
            {
                Log.Warning("couldnt open dfm face group");
            }
            else if (groupFile.ReadArray("Material_name", out byte[] materialName) && materialName.Length != 0)
            {
                string name = UtfEntry.CString(materialName);
                MaterialBase? material = Component.Materials.FindMaterial(PartName.FromName(name).Crc);
                if (material == null)
                {
                    Log.Warning($"couldnt find material {name} for {Name}");
                }
                else
                {
                    group.Material = material;

                    groupFile.ReadArray("Tristrip_indices", out ushort[] strip);
                    if (strip.Length != 0)
                    {
                        group.Indices = StripToList(strip);
                    }
                    else
                    {
                        groupFile.ReadArray("Face_indices", out ushort[] indices);
                        group.Indices = indices;
                    }

                    if (group.Indices.Length != 0)
                    {
                        RebaseIndices(group.Indices, out int minVertex, out int maxVertex);
                        group.MinVertex = minVertex;
                        group.MaxVertex = maxVertex;
                    }
                }
            }
        }
        return true;
    }

    private bool LoadGeometry(UtfEntry mesh)
    {
        if (mesh.Directory("Geometry") is not UtfEntry geometry)
        {
            return false;
        }

        geometry.ReadArray("Point_indices", out _pointIndices);

        geometry.ReadArray("Points", out Vector[] positions);
        geometry.ReadArray("Vertex_normals", out Vector[] normals);
        _points = new DfmPoint[positions.Length];
        for (int pointIndex = 0; pointIndex < _points.Length; pointIndex++)
        {
            _points[pointIndex].Position = positions[pointIndex];
            _points[pointIndex].Normal = pointIndex < normals.Length ? normals[pointIndex] : new Vector(0, 0, 0);
        }

        geometry.ReadArray("UV0_indices", out _uvIndices);
        geometry.ReadArray("UV0", out _uvs);

        geometry.ReadArray("Point_bone_count", out int[] boneCounts);
        geometry.ReadArray("Bone_id_chain", out int[] boneIds);
        geometry.ReadArray("Bone_weight_chain", out float[] boneWeights);

        _weights = new DfmBoneWeight[boneIds.Length];
        for (int weightIndex = 0; weightIndex < _weights.Length; weightIndex++)
        {
            _weights[weightIndex].Bone = boneIds[weightIndex];
            _weights[weightIndex].Weight = weightIndex < boneWeights.Length ? boneWeights[weightIndex] : 0.0f;
        }

        int first = 0;
        _pointBones = new (int, int)[_points.Length];
        for (int pointIndex = 0; pointIndex < _pointBones.Length; pointIndex++)
        {
            int weightsLeft = _weights.Length - first;
            int boneCount = pointIndex < boneCounts.Length && boneCounts[pointIndex] > 0 ? boneCounts[pointIndex] : 0;
            if (boneCount > weightsLeft)
            {
                boneCount = weightsLeft;
            }

            _pointBones[pointIndex] = (boneCount, first);
            first += boneCount;
        }

        return true;
    }

    private bool LoadUVBones(UtfEntry mesh)
    {
        if (mesh.Directory("Geometry") is not UtfEntry geometry)
        {
            return false;
        }

        geometry.ReadArray("UV_bone_id", out int[] boneIds);
        geometry.ReadArray("UV_plane_distance", out float[] distances);
        geometry.ReadArray("Bone_X_to_U_scale", out float[] xScales);
        geometry.ReadArray("Bone_Y_to_V_scale", out float[] yScales);
        geometry.ReadArray("Min_du", out float[] minDu);
        geometry.ReadArray("Max_du", out float[] maxDu);
        geometry.ReadArray("Min_dv", out float[] minDv);
        geometry.ReadArray("Max_dv", out float[] maxDv);

        static T ValueAt<T>(T[] values, int index) where T : struct => index < values.Length ? values[index] : default;

        UVBones.Clear();
        for (int uvBoneIndex = 0; uvBoneIndex < boneIds.Length; uvBoneIndex++)
        {
            UVBones.Add(new DfmUVBone
            {
                Bone = boneIds[uvBoneIndex],
                Projection = new UVBone
                {
                    PlaneDistance = ValueAt(distances, uvBoneIndex),
                    XToUScale = ValueAt(xScales, uvBoneIndex),
                    YToVScale = ValueAt(yScales, uvBoneIndex),
                    MinimumUOffset = ValueAt(minDu, uvBoneIndex),
                    MaximumUOffset = ValueAt(maxDu, uvBoneIndex),
                    MinimumVOffset = ValueAt(minDv, uvBoneIndex),
                    MaximumVOffset = ValueAt(maxDv, uvBoneIndex),
                },
            });
        }

        return true;
    }

    internal bool Load(SkeletonInstance skeleton, UtfEntry mesh)
    {
        if (!LoadFaceGroups(mesh) || !LoadGeometry(mesh) || !LoadUVBones(mesh))
        {
            return false;
        }

        foreach (DfmFaceGroup group in FaceGroups)
        {
            if (group.Material != null && group.Material.TypeName == EyeMaterialType)
            {
                group.UVBone = 0;
            }
        }

        _pointVertices = new List<int>[_points.Length];
        for (int pointIndex = 0; pointIndex < _pointVertices.Length; pointIndex++)
        {
            _pointVertices[pointIndex] = [];
        }
        for (int vertexIndex = 0; vertexIndex < _pointIndices.Length; vertexIndex++)
        {
            uint point = _pointIndices[vertexIndex];
            if (point < _points.Length)
            {
                _pointVertices[point].Add(vertexIndex);
            }
        }

        _bonePoints = new List<ushort>[skeleton.Bones.Length];
        for (int boneIndex = 0; boneIndex < _bonePoints.Length; boneIndex++)
        {
            _bonePoints[boneIndex] = [];
        }
        for (int pointIndex = 0; pointIndex < _points.Length; pointIndex++)
        {
            (int count, int first) = _pointBones[pointIndex];
            for (int weightIndex = 0; weightIndex < count; weightIndex++)
            {
                int bone = _weights[first + weightIndex].Bone;
                if (bone < 0 || bone >= _bonePoints.Length)
                {
                    return false;
                }
                _bonePoints[bone].Add((ushort)pointIndex);
            }
        }

        _pointChanged = new bool[_points.Length];
        return true;
    }

    public override int IndexCount
    {
        get
        {
            int result = 0;
            foreach (DfmFaceGroup group in FaceGroups)
            {
                result += group.Indices.Length;
            }
            return result;
        }
    }

    public override int VertexCount => _pointIndices.Length;

    private static bool ComputeBoundingSphere(ReadOnlySpan<Vector> points, out Vector center, out float radius)
    {
        center = default;
        radius = 0.0f;

        if (points.Length == 0)
        {
            return false;
        }

        int minX = 0, maxX = 0, minY = 0, maxY = 0, minZ = 0, maxZ = 0;

        for (int pointIndex = 1; pointIndex < points.Length; pointIndex++)
        {
            if (points[pointIndex].X < points[minX].X)
            {
                minX = pointIndex;
            }
            else if (points[pointIndex].X > points[maxX].X)
            {
                maxX = pointIndex;
            }

            if (points[pointIndex].Y < points[minY].Y)
            {
                minY = pointIndex;
            }
            else if (points[pointIndex].Y > points[maxY].Y)
            {
                maxY = pointIndex;
            }

            if (points[pointIndex].Z < points[minZ].Z)
            {
                minZ = pointIndex;
            }
            else if (points[pointIndex].Z > points[maxZ].Z)
            {
                maxZ = pointIndex;
            }
        }

        float extentX = points[maxX].X - points[minX].X;
        float extentY = points[maxY].Y - points[minY].Y;
        float extentZ = points[maxZ].Z - points[minZ].Z;

        center = 0.5f * new Vector(points[minX].X + points[maxX].X, points[maxY].Y + points[minY].Y, points[maxZ].Z + points[minZ].Z);
        float larger = extentX > extentY ? extentX : extentY;
        radius = 0.5f * (larger > extentZ ? larger : extentZ);
        float radiusSquared = radius * radius;

        foreach (Vector point in points)
        {
            Vector delta = point - center;
            float distanceSquared = Vector.Dot(delta, delta);
            if (distanceSquared > radiusSquared)
            {
                float distance = (float)Math.Sqrt(distanceSquared);
                radius = 0.5f * (radius + distance);
                radiusSquared = radius * radius;
                float offset = distance - radius;
                center = (radius * center + offset * point) / distance;
            }
        }
        return true;
    }

    internal override bool GetBoundingSphere(out float radius, out Vector center)
    {
        if (!_sphereValid)
        {
            Vector[] points = new Vector[_points.Length];
            for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
            {
                DfmPoint point = _points[pointIndex / 2];
                points[pointIndex] = (pointIndex & 1) == 0 ? point.Position : point.Normal;
            }
            _sphereValid = ComputeBoundingSphere(points, out _sphereCenter, out _sphereRadius);
        }

        center = _sphereCenter;
        radius = _sphereRadius;
        return true;
    }

    private static Transform Scale(in Transform transform, float factor)
    {
        Span<float> elements = stackalloc float[Transform.FloatCount];
        transform.CopyTo(elements);
        for (int elementIndex = 0; elementIndex < elements.Length; elementIndex++)
        {
            elements[elementIndex] = factor * elements[elementIndex];
        }
        return Transform.From(elements);
    }

    private static void AddScaled(ref Transform sum, in Transform addend, float factor)
    {
        Span<float> sumElements = stackalloc float[Transform.FloatCount];
        Span<float> addendElements = stackalloc float[Transform.FloatCount];
        sum.CopyTo(sumElements);
        addend.CopyTo(addendElements);
        for (int elementIndex = 0; elementIndex < sumElements.Length; elementIndex++)
        {
            sumElements[elementIndex] += factor * addendElements[elementIndex];
        }
        sum = Transform.From(sumElements);
    }

    public override bool FillVertices(SkeletonInstance skeleton, DeformablePart part, bool all)
    {
        if (skeleton.Bones.Length < _bonePoints.Length)
        {
            return false;
        }

        Transform rootInverse = skeleton.Bones[0].Transform.Inverse();

        for (int boneIndex = 0; boneIndex < skeleton.NextBone && boneIndex < _bonePoints.Length; boneIndex++)
        {
            BoneInstance bone = skeleton.Bones[boneIndex];
            List<ushort> moved = _bonePoints[boneIndex];

            if (bone.Changed || all)
            {
                bone.Changed = false;
                if (moved.Count != 0)
                {
                    if (!Dynamic)
                    {
                        bone.Skin = Transform.Identity;
                    }
                    else
                    {
                        bone.Update(rootInverse);
                        foreach (ushort movedPointIndex in moved)
                        {
                            _pointChanged[movedPointIndex] = true;
                        }
                    }
                }
            }
        }

        DfmVertex[]? vertices = part.LockVertices(VertexCount);
        if (vertices == null)
        {
            return false;
        }

        if (all)
        {
            for (int vertexIndex = 0; vertexIndex < VertexCount; vertexIndex++)
            {
                DfmPoint point = _points[_pointIndices[vertexIndex]];
                vertices[vertexIndex].Position = point.Position;
                vertices[vertexIndex].Normal = point.Normal;
                uint uvIndex = _uvIndices[vertexIndex];
                vertices[vertexIndex].U = _uvs[uvIndex * 2];
                vertices[vertexIndex].V = _uvs[uvIndex * 2 + 1];
            }
        }

        for (int pointIndex = 0; pointIndex < _points.Length; pointIndex++)
        {
            if (!_pointChanged[pointIndex])
            {
                continue;
            }
            _pointChanged[pointIndex] = false;

            (int count, int first) = _pointBones[pointIndex];
            ref readonly DfmBoneWeight firstWeight = ref _weights[first];
            Transform skin = skeleton.Bones[firstWeight.Bone].Skin;
            DfmPoint point = _points[pointIndex];
            Vector position;
            Vector normal;

            if (count == 1)
            {
                position = skin.RotateTranslate(point.Position);
                normal = skin.Orientation * point.Normal;
            }
            else
            {
                Transform blend = Scale(skin, firstWeight.Weight);
                if (count <= MaximumBlendedBones)
                {
                    for (int other = count - 1; other >= 1; other--)
                    {
                        AddScaled(ref blend, skeleton.Bones[_weights[first + other].Bone].Skin, _weights[first + other].Weight);
                    }
                }

                position = blend.RotateTranslate(point.Position);
                normal = blend.Orientation * point.Normal;
                normal *= FastMath.InverseSquareRoot(normal.MagnitudeSquared());
            }

            foreach (int vertexIndex in _pointVertices[pointIndex])
            {
                vertices[vertexIndex].Position = position;
                vertices[vertexIndex].Normal = normal;
            }
        }

        return part.UnlockVertices(VertexCount);
    }

    internal override bool FillIndices(DeformablePart part)
    {
        ushort[]? indices = part.LockIndices(IndexCount);
        if (indices == null)
        {
            return false;
        }

        int nextIndex = 0;
        foreach (DfmFaceGroup group in FaceGroups)
        {
            foreach (ushort index in group.Indices)
            {
                indices[nextIndex++] = (ushort)(index + group.MinVertex);
            }
        }
        return part.UnlockIndices(IndexCount);
    }

    internal override void Render(IRenderCamera camera, DeformablePart part)
    {
        SkeletonInstance skeleton = part.Skeleton;
        Transform root = skeleton.Bones[0].Transform;
        Transform worldToView = camera.InverseTransform;

        RenderPipeline pipeline = Component.Pipeline;
        if (pipeline.ViewSpaceLights)
        {
            pipeline.SetModelView(worldToView * root);
        }
        else
        {
            pipeline.SetWorld(Transform.Identity);
        }

        MaterialContext context = new()
        {
            Instance = skeleton.Bones[0].Instance,
            ObjectToWorld = root,
            WorldToView = worldToView,
        };

        UVBoneContext uvContext = new();

        int startIndex = 0;
        foreach (DfmFaceGroup group in FaceGroups)
        {
            bool driven = false;
            if (group.UVBone >= 0 && group.UVBone < UVBones.Count)
            {
                DfmUVBone uvBone = UVBones[group.UVBone];
                if (uvBone.Bone >= 0 && uvBone.Bone < skeleton.Bones.Length)
                {
                    BoneInstance bone = skeleton.Bones[uvBone.Bone];
                    uvContext.UVBone = uvBone.Projection;
                    uvContext.BoneTransform = bone.Transform;
                    uvContext.BoneInstance = bone.Instance;
                    driven = true;
                }
            }

            group.Render(part, context, startIndex, driven ? uvContext : null);
            startIndex += group.Indices.Length;
        }
    }
}
