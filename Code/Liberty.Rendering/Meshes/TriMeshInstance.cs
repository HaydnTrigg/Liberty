using Liberty.Engine.Cameras;
using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriMeshInstance : IMeshEdges, IMatHookUp
{
    private readonly nint instance;

    private readonly VertexItem? uv0;
    private readonly byte[]? uv0Data;
    private float uv0Time;

    internal TriMeshInstance(TriMeshArchetype archetype, nint instance)
    {
        Archetype = LoadedArchetype = archetype;
        this.instance = instance;
        if (archetype.Data.Animation != null)
        {
            TriMeshItem item = archetype.Data.Uv0;
            uv0Data = item.Data?.Clone() as byte[];
            uv0 = new VertexItem(uv0Data, item.Size, item.Size, item.Indices, item.Count);
        }
    }

    public TriMeshArchetype Archetype { get; internal set; }

    internal TriMeshArchetype LoadedArchetype { get; set; }

    public bool HookUp() => Archetype.HookUp();

    GraphicsResult IMatHookUp.HookUp() => HookUp() ? GraphicsResult.Ok : GraphicsResult.Failed;

    public bool TryGetEdges(int faceGroup, out MeshEdges? edges)
    {
        edges = null;
        TriMeshArchetype mesh = Archetype;
        if (!mesh.LockFaceGroup(faceGroup))
        {
            return false;
        }
        const uint elements = MeshElements.Edges | MeshElements.EdgeAngles;
        if (mesh.LockFaceGroupData(elements) != GraphicsResult.NotFound)
        {
            mesh.LockFaceGroupIndices(elements);
            mesh.GetFaceGroupData(MeshElements.EdgeAngles, out Array? angles, out _, out _, out int angleCount);
            mesh.GetFaceGroupIndices(MeshElements.EdgeAngles, out ushort[]? angleIndices, out int angleIndexCount);
            mesh.GetFaceGroupIndices(MeshElements.Edges, out ushort[]? pointIndices, out int pointIndexCount);
            edges = new MeshEdges(
                ((float[]?)angles).AsMemory(0, angleCount),
                angleIndices.AsMemory(0, angleIndexCount),
                mesh.EdgePoints,
                pointIndices.AsMemory(0, pointIndexCount));
        }
        mesh.UnlockFaceGroup();
        return true;
    }

    internal void Update(float seconds)
    {
        if (uv0Data == null || Archetype.Data.Animation is not TriMeshAnimation animation)
        {
            return;
        }
        uv0Time += seconds;
        if (uv0Time >= animation.Duration)
        {
            uv0Time -= animation.Duration;
        }
        float frameTime = uv0Time * animation.Fps;
        int frame = (int)((uint)(long)frameTime % (animation.FrameCount - 1));
        float fraction = frameTime - frame;
        Span<float> uv = MemoryMarshal.Cast<byte, float>(uv0Data.AsSpan());
        ReadOnlySpan<float> frames = animation.Frames;
        uint[] lookup = animation.Lookup;
        int first = frame * lookup.Length * 2;
        if (animation.Interpolate != 0)
        {
            int next = first + lookup.Length * 2;
            for (int i = 0; i < lookup.Length; i++)
            {
                uint id = lookup[i];
                if (id != uint.MaxValue)
                {
                    uv[(int)id * 2] = (frames[next + i * 2] - frames[first + i * 2]) * fraction + frames[first + i * 2];
                    uv[(int)id * 2 + 1] = (frames[next + i * 2 + 1] - frames[first + i * 2 + 1]) * fraction + frames[first + i * 2 + 1];
                }
            }
        }
        else if (frame != (int)(long)((uv0Time - seconds) * animation.Fps))
        {
            for (int i = 0; i < lookup.Length; i++)
            {
                uint id = lookup[i];
                if (id != uint.MaxValue)
                {
                    uv[(int)id * 2] = frames[first + i * 2];
                    uv[(int)id * 2 + 1] = frames[first + i * 2 + 1];
                }
            }
        }
    }

    internal bool Render(RenderPipeline pipeline, IEngineServices engine, IRenderCamera camera, uint renderFlags, Transform? modifier, IMaterial? material)
    {
        TriMeshArchetype archetype = Archetype;
        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = engine.GetTransform(instance);
        if (MaterialStates.ViewSpaceLights(pipeline))
        {
            PipelineAccess.SetModelView(pipeline, modifier is Transform transform ? worldToView * (transform * objectToWorld) : worldToView * objectToWorld);
        }
        else
        {
            PipelineAccess.SetWorld(pipeline, objectToWorld);
        }

        uint flags = renderFlags | MaterialRenderFlags.PersistentVertices | MaterialRenderFlags.PersistentIndices;
        VertexBufferDescription vertices = archetype.Vertices;
        VertexItem saved = vertices.MapCoordinates[0];
        if (uv0 is VertexItem animated)
        {
            vertices.MapCoordinates[0] = animated;
            flags &= ~MaterialRenderFlags.PersistentVertices;
        }

        VertexAcquire acquired = default;
        if (vertices.Flags != 0 && (flags & MaterialRenderFlags.NoVertexBuffer) == 0)
        {
            PipelineAccess.AcquireVertices(pipeline, vertices, 0, vertices.VertexCount, out acquired);
        }

        MaterialContext context = new()
        {
            Instance = instance,
            ObjectToWorld = objectToWorld,
            WorldToView = worldToView,
            Vertices = vertices,
            VertexBuffer = new MaterialVertexBuffer(acquired.VertexBuffer, acquired.VertexFormat, acquired.Offset),
        };
        foreach (TriMeshFaceGroup group in archetype.FaceGroups)
        {
            context.Indices = group.FaceIndices;
            IMaterial? drawn = group.Material;
            context.Material = null;
            if (material != null)
            {
                context.Material = drawn;
                drawn = material;
            }
            if (group.FaceIndices.Length > 0 && drawn != null)
            {
                drawn.Apply(context);
                drawn.Render(context, group.PrimitiveType, group.Data.MinVertex, group.Data.MaxVertex - group.Data.MinVertex + 1, 0, group.FaceIndices.Length, flags);
                drawn.Unapply(context);
                if (group.RenderOrder >= TriMeshFaceGroup.TwoSided)
                {
                    context.VertexBuffer = null;
                }
            }
        }

        vertices.MapCoordinates[0] = saved;
        return true;
    }
}
