using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriangleMeshArchetype : MeshPart, IMesh
{
    private static readonly bool s_tristrips = ProfileFile.Dacom.Section("TriMesh").GetBool("Tristrips", true);
    private static readonly ComponentSlot<TriangleMeshInstance> s_instances = new();

    private readonly MaterialLibrary? _library;
    private Vector[]? _edgePoints;

    private TriangleMeshArchetype(TriangleMeshData data, MaterialLibrary library)
        : this(data, data.HasFaceGroups ? library : null, [.. data.FaceGroups.Select(group => new TriangleMeshFaceGroup(group))])
    {
        HookUp();
    }

    internal static TriangleMeshArchetype? Load(UtfEntry directory, MaterialLibrary library) =>
        TriangleMeshData.Load(directory, s_tristrips) is TriangleMeshData data ? new TriangleMeshArchetype(data, library) : null;

    internal static void UpdateInstance(EngineInstance instance, float seconds)
    {
        if (instance.TryGet(s_instances, out TriangleMeshInstance? mesh))
        {
            mesh.Update(seconds);
        }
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

    public override Vector Centroid => Data.GetCentroid();

    public override void GetBoundingBox(Span<float> box) => Data.GetBoundingBox(box);

    internal override void CreateInstance(EngineInstance instance)
    {
        if (!instance.TryGet(s_instances, out _))
        {
            instance.Set(s_instances, new TriangleMeshInstance(this, instance));
            Data.GetBoundingSphere(out Vector center, out float radius);
            instance.SetBoundingSphere(radius, center, recurse: false);
        }
    }

    internal override void DestroyInstance(EngineInstance instance) => instance.Clear(s_instances);

    internal override bool Select(EngineInstance instance)
    {
        if (!instance.TryGet(s_instances, out TriangleMeshInstance? mesh))
        {
            return false;
        }
        mesh.Archetype = this;
        return true;
    }

    internal override void HookUp(EngineInstance instance)
    {
        if (instance.TryGet(s_instances, out TriangleMeshInstance? mesh))
        {
            mesh.Archetype.HookUp();
        }
    }

    internal override IMesh? InstanceMesh(EngineInstance instance) => instance.TryGet(s_instances, out TriangleMeshInstance? mesh) ? mesh.Archetype : null;

    internal override void Render(RenderPipeline pipeline, IRenderCamera camera, EngineInstance instance, RenderOptions options, Transform? modifier, MaterialBase? material)
    {
        if (instance.TryGet(s_instances, out TriangleMeshInstance? mesh))
        {
            mesh.Render(pipeline, camera, SortedDraw(options), modifier, material);
        }
    }

    public override void HookUp()
    {
        if (_library == null)
        {
            return;
        }
        foreach (TriangleMeshFaceGroup group in FaceGroups)
        {
            group.Material = group.Data.MaterialId != 0 ? _library.FindMaterial(group.Data.MaterialId) : null;
            group.RenderOrder = group.Material switch
            {
                null => FaceGroupPass.NoMaterial,
                { IsTwoSided: true } => FaceGroupPass.TwoSided,
                { DrawsOpacityPass: false } => FaceGroupPass.NoOpacityPass,
                { IsTranslucent: true } or { IsBatched: true } => FaceGroupPass.Translucent,
                _ => FaceGroupPass.Opacity,
            };
        }
        FaceGroups = [.. FaceGroups.OrderBy(group => group.RenderOrder)];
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

    public MeshFaceGroup FaceGroup(int faceGroup)
    {
        if ((uint)faceGroup >= (uint)FaceGroups.Count)
        {
            return new MeshFaceGroup(default, null, MeshEdges.None);
        }
        TriangleMeshFaceGroup group = FaceGroups[faceGroup];
        TriangleMeshFaceGroupData data = group.Data;
        MeshEdges edges = data.EdgeIndices is ushort[] indices && data.EdgeAngles is float[] angles
            ? new MeshEdges(angles.AsMemory(0, indices.Length / 2), EdgePoints, indices)
            : MeshEdges.None;
        return new MeshFaceGroup(group.PrimitiveType, group.Material, edges);
    }

    internal Vector[] EdgePoints => _edgePoints ??= MemoryMarshal.Cast<byte, Vector>(Data.Points.Data.AsSpan(0, Data.Points.Count * 12)).ToArray();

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
