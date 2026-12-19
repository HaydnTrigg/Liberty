using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class TriangleMeshInstance
{
    private readonly EngineInstance _instance;

    private readonly VertexItem? _uv0;
    private readonly byte[]? _uv0Data;
    private float _uv0Time;

    internal TriangleMeshInstance(TriangleMeshArchetype archetype, EngineInstance instance)
    {
        Archetype = archetype;
        _instance = instance;
        if (archetype.Data.Animation != null)
        {
            TriangleMeshItem animatedUv = archetype.Data.Uv0;
            _uv0Data = animatedUv.Data?.Clone() as byte[];
            _uv0 = new VertexItem(_uv0Data, animatedUv.Size, animatedUv.Size, animatedUv.Indices, animatedUv.Count);
        }
    }

    public TriangleMeshArchetype Archetype { get; internal set; }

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

    internal void Render(RenderPipeline pipeline, IRenderCamera camera, DrawOptions drawOptions, Transform? modifier, MaterialBase? material)
    {
        TriangleMeshArchetype archetype = Archetype;
        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = _instance.Transform;
        pipeline.SetObjectTransform(worldToView, objectToWorld, false, modifier);

        DrawOptions options = drawOptions with { PersistentVertices = _uv0 == null, PersistentIndices = true };
        VertexBufferDescription vertices = archetype.Vertices;
        VertexItem saved = vertices.MapCoordinates[0];
        if (_uv0 is VertexItem animated)
        {
            vertices.MapCoordinates[0] = animated;
        }

        MaterialContext context = new()
        {
            Instance = _instance,
            ObjectToWorld = objectToWorld,
            WorldToView = worldToView,
            Vertices = vertices,
        };
        foreach (TriangleMeshFaceGroup group in archetype.FaceGroups)
        {
            context.Indices = group.FaceIndices;
            MaterialBase? drawn = group.Material;
            context.Material = null;
            if (material != null)
            {
                context.Material = drawn;
                drawn = material;
            }
            if (group.FaceIndices.Length > 0 && drawn != null)
            {
                drawn.Submit(context, group.PrimitiveType, group.Data.MinVertex, group.Data.MaxVertex - group.Data.MinVertex + 1, 0, group.FaceIndices.Length, options);
            }
        }

        vertices.MapCoordinates[0] = saved;
    }
}
