using Liberty.Engine.Cameras;
using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.FileSystems;
using Liberty.Platform;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Characters;

public struct DfmPoint
{
    public Vector Position;

    public Vector Normal;
}

public struct DfmBoneWeight
{
    public int Bone;

    public float Weight;
}

public sealed class DfmUVBone
{
    public int Bone { get; init; }

    public int NumVertices { get; init; }

    public required UVBone Projection { get; init; }
}

public sealed class DfmFaceGroup
{
    public IMaterial? Material { get; set; }

    public int MinVertex { get; set; }

    public int MaxVertex { get; set; }

    public ushort[] Indices { get; set; } = [];

    public int UVBone { get; set; } = -1;

    internal int Render(IDeformableGraphics? graphics, DeformablePart part, MaterialContext context, int startIndex, UVBoneContext? uv)
    {
        int result = 0;
        if (Indices.Length != 0)
        {
            result = MaxVertex - MinVertex + 1;
            context.Extra = uv;
            graphics?.DrawFaceGroup(part, Material!, context, MinVertex, result, startIndex, Indices.Length);
        }
        return result;
    }
}

public sealed class DeformablePartArchetype : DeformableMesh
{
    private const string EyeMaterialType = "EyeMaterial";

    private uint[] pointIndices = [];
    private DfmPoint[] points = [];
    private DfmBoneWeight[] weights = [];
    private (int Count, int First)[] pointBones = [];
    private List<ushort>[] bonePoints = [];
    private byte[] pointChanged = [];
    private List<int>[] pointVertices = [];

    private float[] uvs = [];
    private uint[] uvIndices = [];

    private bool sphereValid;
    private Vector sphereCenter;
    private float sphereRadius;

    internal DeformablePartArchetype(DeformableComponent component, string name) : base(component, name)
    {
    }

    public List<DfmFaceGroup> FaceGroups { get; } = [];

    public List<DfmUVBone> UVBones { get; } = [];

    public bool Dynamic { get; internal set; }

    public int NumRendered { get; private set; }

    private static ushort[] StripToList(ushort[] strip)
    {
        List<ushort> list = [];
        for (int i = 0; i + 2 < strip.Length; i++)
        {
            if (strip[i] != strip[i + 1] && strip[i + 1] != strip[i + 2] && strip[i + 2] != strip[i])
            {
                list.Add(strip[i]);
                if ((i & 1) != 0)
                {
                    list.Add(strip[i + 2]);
                    list.Add(strip[i + 1]);
                }
                else
                {
                    list.Add(strip[i + 1]);
                    list.Add(strip[i + 2]);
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

        for (int i = 0; i < indices.Length; i++)
        {
            indices[i] -= (ushort)minVertex;
        }
    }

    private bool LoadFaceGroups(FileSystem file)
    {
        if (!file.SetCurrentDirectory("Face_groups"))
        {
            return false;
        }

        uint count = 0;
        SceneFiles.ReadValue(file, "Count", ref count);

        nint search;
        if (count != 0 && (search = file.FindFirst("Group*", out FindData found)) != FileSystem.InvalidHandle)
        {
            do
            {
                DfmFaceGroup group = new();
                FaceGroups.Add(group);

                if (file.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? groupFile) != GenResult.Ok || groupFile == null)
                {
                    Log.Warning("couldnt open dfm face group");
                }
                else if (SceneFiles.ReadArray(groupFile, "Material_name", out byte[] materialName) && materialName.Length != 0)
                {
                    string name = SceneFiles.CString(materialName);
                    IMaterial? material = Component.Graphics?.FindMaterial(name, PartName.Of(name).Crc);
                    if (material == null)
                    {
                        Log.Warning($"couldnt find material {name} for {Name}");
                    }
                    else
                    {
                        group.Material = material;

                        SceneFiles.ReadArray(groupFile, "Tristrip_indices", out ushort[] strip);
                        if (strip.Length != 0)
                        {
                            group.Indices = StripToList(strip);
                        }
                        else
                        {
                            SceneFiles.ReadArray(groupFile, "Face_indices", out ushort[] indices);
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
                groupFile?.Release();
            }
            while (FaceGroups.Count < count && file.FindNext(search, out found));

            file.FindClose(search);
        }

        file.SetCurrentDirectory("..");
        return true;
    }

    private bool LoadGeometry(FileSystem file)
    {
        if (!file.SetCurrentDirectory("Geometry"))
        {
            return false;
        }

        SceneFiles.ReadArray(file, "Point_indices", out pointIndices);

        SceneFiles.ReadArray(file, "Points", out Vector[] positions);
        SceneFiles.ReadArray(file, "Vertex_normals", out Vector[] normals);
        points = new DfmPoint[positions.Length];
        for (int i = 0; i < points.Length; i++)
        {
            points[i].Position = positions[i];
            points[i].Normal = i < normals.Length ? normals[i] : new Vector(0, 0, 0);
        }

        SceneFiles.ReadArray(file, "UV0_indices", out uvIndices);
        SceneFiles.ReadArray(file, "UV0", out uvs);

        SceneFiles.ReadArray(file, "Point_bone_count", out int[] counts);
        SceneFiles.ReadArray(file, "Bone_id_chain", out int[] ids);
        SceneFiles.ReadArray(file, "Bone_weight_chain", out float[] chain);

        weights = new DfmBoneWeight[ids.Length];
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i].Bone = ids[i];
            weights[i].Weight = i < chain.Length ? chain[i] : 0.0f;
        }

        int first = 0;
        pointBones = new (int, int)[points.Length];
        for (int i = 0; i < pointBones.Length; i++)
        {
            int left = weights.Length - first;
            int n = i < counts.Length && counts[i] > 0 ? counts[i] : 0;
            if (n > left)
            {
                n = left;
            }

            pointBones[i] = (n, first);
            first += n;
        }

        file.SetCurrentDirectory("..");
        return true;
    }

    private bool LoadUVBones(FileSystem file)
    {
        if (!file.SetCurrentDirectory("Geometry"))
        {
            return false;
        }

        SceneFiles.ReadArray(file, "UV_bone_id", out int[] ids);
        SceneFiles.ReadArray(file, "UV_vertex_count", out int[] counts);
        SceneFiles.ReadArray(file, "UV_plane_distance", out float[] distances);
        SceneFiles.ReadArray(file, "Bone_X_to_U_scale", out float[] xScales);
        SceneFiles.ReadArray(file, "Bone_Y_to_V_scale", out float[] yScales);
        SceneFiles.ReadArray(file, "Min_du", out float[] minDu);
        SceneFiles.ReadArray(file, "Max_du", out float[] maxDu);
        SceneFiles.ReadArray(file, "Min_dv", out float[] minDv);
        SceneFiles.ReadArray(file, "Max_dv", out float[] maxDv);

        static T At<T>(T[] values, int index) where T : struct => index < values.Length ? values[index] : default;

        UVBones.Clear();
        for (int i = 0; i < ids.Length; i++)
        {
            UVBones.Add(new DfmUVBone
            {
                Bone = ids[i],
                NumVertices = At(counts, i),
                Projection = new UVBone
                {
                    PlaneDistance = At(distances, i),
                    XToUScale = At(xScales, i),
                    YToVScale = At(yScales, i),
                    MinimumDu = At(minDu, i),
                    MaximumDu = At(maxDu, i),
                    MinimumDv = At(minDv, i),
                    MaximumDv = At(maxDv, i),
                },
            });
        }

        file.SetCurrentDirectory("..");
        return true;
    }

    internal bool Load(SkeletonInstance skeleton, FileSystem file)
    {
        if (!LoadFaceGroups(file) || !LoadGeometry(file) || !LoadUVBones(file))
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

        pointVertices = new List<int>[points.Length];
        for (int i = 0; i < pointVertices.Length; i++)
        {
            pointVertices[i] = [];
        }
        for (int v = 0; v < pointIndices.Length; v++)
        {
            uint point = pointIndices[v];
            if (point < points.Length)
            {
                pointVertices[point].Add(v);
            }
        }

        bonePoints = new List<ushort>[skeleton.Bones.Length];
        for (int i = 0; i < bonePoints.Length; i++)
        {
            bonePoints[i] = [];
        }
        for (int i = 0; i < points.Length; i++)
        {
            (int count, int first) = pointBones[i];
            for (int j = 0; j < count; j++)
            {
                int bone = weights[first + j].Bone;
                if (bone < 0 || bone >= bonePoints.Length)
                {
                    return false;
                }
                bonePoints[bone].Add((ushort)i);
            }
        }

        pointChanged = new byte[points.Length];
        return true;
    }

    public override int NumIndices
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

    public override int NumVertices => pointIndices.Length;

    private static bool ComputeBoundingSphere(ReadOnlySpan<Vector> ps, out Vector center, out float radius)
    {
        center = default;
        radius = 0.0f;

        if (ps.Length == 0)
        {
            return false;
        }

        int minX = 0, maxX = 0, minY = 0, maxY = 0, minZ = 0, maxZ = 0;

        for (int i = 1; i < ps.Length; i++)
        {
            if (ps[i].X < ps[minX].X)
            {
                minX = i;
            }
            else if (ps[i].X > ps[maxX].X)
            {
                maxX = i;
            }

            if (ps[i].Y < ps[minY].Y)
            {
                minY = i;
            }
            else if (ps[i].Y > ps[maxY].Y)
            {
                maxY = i;
            }

            if (ps[i].Z < ps[minZ].Z)
            {
                minZ = i;
            }
            else if (ps[i].Z > ps[maxZ].Z)
            {
                maxZ = i;
            }
        }

        float dx = ps[maxX].X - ps[minX].X;
        float dy = ps[maxY].Y - ps[minY].Y;
        float dz = ps[maxZ].Z - ps[minZ].Z;

        center = 0.5f * new Vector(ps[minX].X + ps[maxX].X, ps[maxY].Y + ps[minY].Y, ps[maxZ].Z + ps[minZ].Z);
        float larger = dx > dy ? dx : dy;
        radius = 0.5f * (larger > dz ? larger : dz);
        float radiusSquared = radius * radius;

        foreach (Vector p in ps)
        {
            Vector delta = p - center;
            float oldSquared = Vector.Dot(delta, delta);
            if (oldSquared > radiusSquared)
            {
                float old = (float)Math.Sqrt(oldSquared);
                radius = 0.5f * (radius + old);
                radiusSquared = radius * radius;
                float offset = old - radius;
                center = (radius * center + offset * p) / old;
            }
        }
        return true;
    }

    internal override bool GetBoundingSphere(out float radius, out Vector center)
    {
        if (!sphereValid)
        {
            Vector[] ps = new Vector[points.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                DfmPoint point = points[i / 2];
                ps[i] = (i & 1) == 0 ? point.Position : point.Normal;
            }
            sphereValid = ComputeBoundingSphere(ps, out sphereCenter, out sphereRadius);
        }

        center = sphereCenter;
        radius = sphereRadius;
        return true;
    }

    private static Transform Scale(in Transform src, float s)
    {
        Span<float> d = stackalloc float[Transform.FloatCount];
        src.CopyTo(d);
        for (int i = 0; i < d.Length; i++)
        {
            d[i] = s * d[i];
        }
        return Transform.From(d);
    }

    private static void AddScaled(ref Transform dst, in Transform src, float s)
    {
        Span<float> d = stackalloc float[Transform.FloatCount];
        Span<float> m = stackalloc float[Transform.FloatCount];
        dst.CopyTo(d);
        src.CopyTo(m);
        for (int i = 0; i < d.Length; i++)
        {
            d[i] += s * m[i];
        }
        dst = Transform.From(d);
    }

    internal override bool FillVertices(SkeletonInstance skeleton, DeformablePart part, bool all)
    {
        if (skeleton.Bones.Length < bonePoints.Length)
        {
            return false;
        }

        Transform rootInverse = skeleton.Bones[0].Transform.Inverse();

        for (int i = 0; i < skeleton.NextBone && i < bonePoints.Length; i++)
        {
            BoneInstance bone = skeleton.Bones[i];
            List<ushort> moved = bonePoints[i];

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
                        foreach (ushort p in moved)
                        {
                            pointChanged[p] = 1;
                        }
                    }
                }
            }
        }

        DfmVertex[]? vertices = part.LockVertices(NumVertices);
        if (vertices == null)
        {
            return false;
        }

        if (all)
        {
            for (int v = 0; v < NumVertices; v++)
            {
                DfmPoint point = points[pointIndices[v]];
                vertices[v].Position = point.Position;
                vertices[v].Normal = point.Normal;
                uint uv = uvIndices[v];
                vertices[v].U = uvs[uv * 2];
                vertices[v].V = uvs[uv * 2 + 1];
            }
        }

        for (int j = 0; j < points.Length; j++)
        {
            if (pointChanged[j] == 0)
            {
                continue;
            }
            pointChanged[j] = 0;

            (int count, int first) = pointBones[j];
            ref readonly DfmBoneWeight w0 = ref weights[first];
            Transform skin = skeleton.Bones[w0.Bone].Skin;
            DfmPoint point = points[j];
            Vector position;
            Vector normal;

            if (count == 1)
            {
                position = skin.RotateTranslate(point.Position);
                normal = skin.Orientation * point.Normal;
            }
            else
            {
                Transform blend = Scale(skin, w0.Weight);
                switch (count - 1)
                {
                    case 3:
                        AddScaled(ref blend, skeleton.Bones[weights[first + 3].Bone].Skin, weights[first + 3].Weight);
                        goto case 2;
                    case 2:
                        AddScaled(ref blend, skeleton.Bones[weights[first + 2].Bone].Skin, weights[first + 2].Weight);
                        goto case 1;
                    case 1:
                        AddScaled(ref blend, skeleton.Bones[weights[first + 1].Bone].Skin, weights[first + 1].Weight);
                        break;
                }

                position = blend.RotateTranslate(point.Position);
                normal = blend.Orientation * point.Normal;
                normal *= FastMath.InverseSquareRoot(normal.MagnitudeSquared());
            }

            foreach (int v in pointVertices[j])
            {
                vertices[v].Position = position;
                vertices[v].Normal = normal;
            }
        }

        return part.UnlockVertices(NumVertices);
    }

    internal override bool FillIndices(DeformablePart part)
    {
        ushort[]? indices = part.LockIndices(NumIndices);
        if (indices == null)
        {
            return false;
        }

        int at = 0;
        foreach (DfmFaceGroup group in FaceGroups)
        {
            foreach (ushort index in group.Indices)
            {
                indices[at++] = (ushort)(index + group.MinVertex);
            }
        }
        return part.UnlockIndices(NumIndices);
    }

    internal override bool Render(IRenderCamera camera, DeformablePart part)
    {
        IDeformableGraphics? graphics = Component.Graphics;
        SkeletonInstance skeleton = part.Skeleton!;
        Transform root = skeleton.Bones[0].Transform;
        Transform worldToView = camera.InverseTransform;

        if (graphics == null || graphics.ViewSpaceLights)
        {
            graphics?.SetModelView(worldToView * root);
        }
        else
        {
            graphics.SetWorld(Transform.Identity);
        }

        MaterialContext context = new()
        {
            Instance = skeleton.Bones[0].Index,
            ObjectToWorld = root,
            WorldToView = worldToView,
        };

        UVBoneContext uv = new() { Engine = Component.Engine };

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
                    uv.UVBone = uvBone.Projection;
                    uv.BoneTransform = bone.Transform;
                    uv.BoneInstance = bone.Index;
                    driven = true;
                }
            }

            group.Render(graphics, part, context, startIndex, driven ? uv : null);
            startIndex += group.Indices.Length;
        }

        NumRendered = (int)uv.RenderedCount;
        return true;
    }
}
