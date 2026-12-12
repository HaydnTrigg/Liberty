using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriangleMeshInstance : IMeshEdges, IMaterialHookUp
{
    private readonly nint _instance;

    private readonly VertexItem? _uv0;
    private readonly byte[]? _uv0Data;
    private float _uv0Time;

    internal TriangleMeshInstance(TriangleMeshArchetype archetype, nint instance)
    {
        Archetype = LoadedArchetype = archetype;
        _instance = instance;
        if (archetype.Data.Animation != null)
        {
            TriangleMeshItem animatedUv = archetype.Data.Uv0;
            _uv0Data = animatedUv.Data?.Clone() as byte[];
            _uv0 = new VertexItem(_uv0Data, animatedUv.Size, animatedUv.Size, animatedUv.Indices, animatedUv.Count);
        }
    }

    public TriangleMeshArchetype Archetype { get; internal set; }

    internal TriangleMeshArchetype LoadedArchetype { get; set; }

    public bool HookUp() => Archetype.HookUp();

    void IMaterialHookUp.HookUp()
    {
        HookUp();
    }

    public bool TryGetEdges(int faceGroup, out MeshEdges? edges)
    {
        edges = null;
        TriangleMeshArchetype mesh = Archetype;
        if (!mesh.LockFaceGroup(faceGroup))
        {
            return false;
        }
        const uint Elements = MeshElements.Edges | MeshElements.EdgeAngles;
        if (mesh.LockFaceGroupData(Elements) != GraphicsResult.NotFound)
        {
            mesh.LockFaceGroupIndices(Elements);
            mesh.GetFaceGroupData(MeshElements.EdgeAngles, out Array? angles, out int angleCount);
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
        if (_uv0Data == null || Archetype.Data.Animation is not TriangleMeshAnimation animation)
        {
            return;
        }
        _uv0Time += seconds;
        if (_uv0Time >= animation.Duration)
        {
            _uv0Time -= animation.Duration;
        }
        float frameTime = _uv0Time * animation.Fps;
        uint wholeFrames = (uint)(long)frameTime;
        int frame = (int)(wholeFrames % (animation.FrameCount - 1));
        float fraction = frameTime - frame;
        Span<float> coordinates = MemoryMarshal.Cast<byte, float>(_uv0Data.AsSpan());
        ReadOnlySpan<float> frames = animation.Frames;
        uint[] lookup = animation.Lookup;
        int first = frame * lookup.Length * 2;
        if (animation.Interpolate)
        {
            int next = first + lookup.Length * 2;
            for (int lookupIndex = 0; lookupIndex < lookup.Length; lookupIndex++)
            {
                uint id = lookup[lookupIndex];
                if (id != uint.MaxValue)
                {
                    coordinates[(int)id * 2] = (frames[next + lookupIndex * 2] - frames[first + lookupIndex * 2]) * fraction + frames[first + lookupIndex * 2];
                    coordinates[(int)id * 2 + 1] = (frames[next + lookupIndex * 2 + 1] - frames[first + lookupIndex * 2 + 1]) * fraction + frames[first + lookupIndex * 2 + 1];
                }
            }
        }
        else if (frame != (int)(long)((_uv0Time - seconds) * animation.Fps))
        {
            for (int lookupIndex = 0; lookupIndex < lookup.Length; lookupIndex++)
            {
                uint id = lookup[lookupIndex];
                if (id != uint.MaxValue)
                {
                    coordinates[(int)id * 2] = frames[first + lookupIndex * 2];
                    coordinates[(int)id * 2 + 1] = frames[first + lookupIndex * 2 + 1];
                }
            }
        }
    }

    internal bool Render(RenderPipeline pipeline, IEngineServices engine, IRenderCamera camera, MaterialRenderFlags renderFlags, Transform? modifier, IMaterial? material)
    {
        TriangleMeshArchetype archetype = Archetype;
        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = engine.GetTransform(_instance);
        if (MaterialStates.ViewSpaceLights(pipeline))
        {
            pipeline.SetModelView(modifier is Transform modifierTransform ? worldToView * (modifierTransform * objectToWorld) : worldToView * objectToWorld);
        }
        else
        {
            pipeline.SetWorld(objectToWorld);
        }

        MaterialRenderFlags flags = renderFlags | MaterialRenderFlags.PersistentVertices | MaterialRenderFlags.PersistentIndices;
        VertexBufferDescription vertices = archetype.Vertices;
        VertexItem saved = vertices.MapCoordinates[0];
        if (_uv0 is VertexItem animated)
        {
            vertices.MapCoordinates[0] = animated;
            flags &= ~MaterialRenderFlags.PersistentVertices;
        }

        VertexAcquire acquired = default;
        if (vertices.Flags != 0 && (flags & MaterialRenderFlags.NoVertexBuffer) == 0)
        {
            pipeline.AcquireVertices(vertices, 0, vertices.VertexCount, out acquired);
        }

        MaterialContext context = new()
        {
            Instance = _instance,
            ObjectToWorld = objectToWorld,
            WorldToView = worldToView,
            Vertices = vertices,
            VertexBuffer = new MaterialVertexBuffer(acquired.VertexBuffer, acquired.Offset),
        };
        foreach (TriangleMeshFaceGroup group in archetype.FaceGroups)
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
                if (group.RenderOrder >= TriangleMeshFaceGroup.TwoSided)
                {
                    context.VertexBuffer = null;
                }
            }
        }

        vertices.MapCoordinates[0] = saved;
        return true;
    }
}
