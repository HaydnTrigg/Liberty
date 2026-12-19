using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Common;

public class CachedWire
{
    public virtual void Delete() => Clear();

    private CachedWire.Part[] _parts = [];
    private int _partCount;
    private int _indexCount;
    private int _vertexCount;
    private ushort[]? _indices;
    private WireVertex[] _drawnVertices = [];

    public class Part
    {
        public virtual void Delete()
        {
        }

        public void Load(EngineInstance instance, uint partColor)
        {
            Color = partColor;
            Instance = instance;
            AllEdges = false;

            Transform transform = instance.Transform;

            VMeshWireframe? wire;
            if ((wire = RenderHost.Wires.QueryInstance(Instance)) != null)
            {
                Build(wire, transform);
            }
            else
            {
                IMesh? mesh;
                if ((mesh = RenderHost.Renderer.InstanceMesh(Instance)) != null)
                {
                    Build(mesh, transform);
                }
            }
        }

        public void Build(IMesh mesh, in Transform transform)
        {
            IndexCount = BuildEdges(mesh, transform);
            BuildEdges(mesh, transform);
        }

        public void CopyIndices(Span<ushort> destination, int vertexOffset)
        {
            ReadOnlySpan<ushort> indices = Indices;
            for (int index = 0; index < IndexCount; index++)
            {
                destination[index] = (ushort)(indices[index] + vertexOffset);
            }
        }

        public int VertexCount;
        internal WireVertex[]? _vertices;
        public int IndexCount;
        public ushort[]? Indices;
        public EngineInstance? Instance;
        public uint Color = 0xFFFFFFFF;
        public bool Marked;
        public bool Visible = true;
        public bool AllEdges;

        internal const float SharpEdgeAngle = 0.1f;
        internal const ushort Unmapped = 0xFFFF;

        public void Build(VMeshWireframe wire, in Transform transform)
        {
            VMeshData? mesh = wire.MeshData;
            VWireData? wireData = wire.Data;
            if (mesh == null || wireData == null)
            {
                return;
            }

            VertexCount = wireData.VertexCount;
            if (VertexCount == 0)
            {
                return;
            }

            uint vertexSize = (uint)VertexFormatExtensions.Size(mesh.VertexFormat);
            _vertices = new WireVertex[VertexCount];
            IndexCount = wireData.Indices.Length;
            Indices = new ushort[IndexCount];

            ReadOnlySpan<byte> meshVertexBytes = MemoryExtensions.AsSpan(mesh.Bytes, mesh.VertexOffset);

            uint mapSize = (uint)mesh.VertexCount;
            ushort[] wireVertexOfMeshVertex = new ushort[mapSize];
            Array.Fill(wireVertexOfMeshVertex, Unmapped);

            ushort nextWireVertex = 0;
            ushort[] wireIndices = wireData.Indices;
            for (int wireIndex = 0; wireIndex < IndexCount; wireIndex++)
            {
                ushort index = wireIndices[wireIndex];
                ref ushort mapped = ref wireVertexOfMeshVertex[index];
                if (mapped == Unmapped)
                {
                    mapped = nextWireVertex++;
                    uint offset = (ushort)(index + wireData.StartVertex) * vertexSize;
                    Vector point = MemoryMarshal.Read<Vector>(meshVertexBytes.Slice((int)offset));
                    _vertices[mapped].Position = transform.RotateTranslate(point);
                    _vertices[mapped].Color = Color;
                }

                Indices[wireIndex] = mapped;
            }
        }

        public int BuildEdges(IMesh mesh, in Transform transform)
        {
            int sharpEdgeIndexCount = 0;
            uint wireVertexCount = 0;
            int nextIndex = 0;
            Span<ushort> wireVertexOfMeshVertex = default;
            Span<WireVertex> vertices = default;
            ReadOnlySpan<Vector> points = default;

            if (IndexCount != 0 && Indices == null)
            {
                Indices = new ushort[IndexCount];
                points = mesh.FaceGroup(0).Edges.Points.Span;
                _vertices = new WireVertex[points.Length];
                vertices = _vertices;
                wireVertexOfMeshVertex = new ushort[points.Length];
                wireVertexOfMeshVertex.Fill(Unmapped);
            }

            for (int group = 0; group < mesh.FaceGroupCount; group++)
            {
                MeshEdges edges = mesh.FaceGroup(group).Edges;
                if (edges == MeshEdges.None)
                {
                    return 0;
                }

                ReadOnlySpan<float> angles = edges.Angles.Span;
                ReadOnlySpan<ushort> edgeIndices = edges.PointIndices.Span;
                for (int edge = 0; edge < edgeIndices.Length / 2; edge++)
                {
                    if (!AllEdges && angles[edge] <= SharpEdgeAngle)
                    {
                        break;
                    }

                    if (Indices != null)
                    {
                        for (int end = 0; end < 2; end++)
                        {
                            ushort index = edgeIndices[edge * 2 + end];
                            ushort vertex = wireVertexOfMeshVertex[index];
                            if (vertex == Unmapped)
                            {
                                vertex = (ushort)wireVertexCount++;
                                wireVertexOfMeshVertex[index] = vertex;
                                vertices[vertex].Position = transform.RotateTranslate(points[index]);
                                vertices[vertex].Color = Color;
                            }

                            Indices[nextIndex++] = vertex;
                        }
                    }

                    sharpEdgeIndexCount += 2;
                }
            }

            if (_vertices != null)
            {
                VertexCount = (int)wireVertexCount;
            }

            return sharpEdgeIndexCount;
        }
    }

    public void Clear()
    {
        for (int partIndex = 0; partIndex < _parts.Length; partIndex++)
        {
            _parts[partIndex].Delete();
        }
        _parts = [];
        _partCount = 0;
        _indexCount = 0;
        _vertexCount = 0;
        _indices = null;
    }

    public void Mark(EngineInstance? instance, bool children)
    {
        for (int partIndex = 0; partIndex < _partCount; partIndex++)
        {
            if (_parts[partIndex].Instance == instance)
            {
                _parts[partIndex].Marked = true;
                break;
            }
        }

        if (!children || instance == null)
        {
            return;
        }

        foreach (EngineInstance child in instance.Descendants)
        {
            for (int partIndex = 0; partIndex < _partCount; partIndex++)
            {
                if (_parts[partIndex].Instance == child)
                {
                    _parts[partIndex].Marked = true;
                    break;
                }
            }
        }
    }

    public void HideMarked()
    {
        for (int partIndex = 1; partIndex < _partCount; partIndex++)
        {
            if (_parts[partIndex].Marked)
            {
                _parts[partIndex].Visible = false;
            }
        }
    }

    public void Show(EngineInstance? instance, bool children, uint color)
    {
        Action<EngineInstance?> show = (EngineInstance? target) =>
        {
            for (int partIndex = 0; partIndex < _partCount; partIndex++)
            {
                CachedWire.Part part = _parts[partIndex];
                if (part.Instance != target)
                {
                    continue;
                }

                part.Visible = true;
                if (color != part.Color)
                {
                    part.Color = color;
                    Span<WireVertex> vertices = part._vertices;
                    for (int vertexIndex = 0; vertexIndex < part.VertexCount; vertexIndex++)
                    {
                        vertices[vertexIndex].Color = color;
                    }
                }

                return;
            }
        };

        show(instance);

        if (children && instance != null)
        {
            foreach (EngineInstance child in instance.Descendants)
            {
                show(child);
            }
        }
    }

    public void Init(EngineInstance? root, uint color)
    {
        if (root == null)
        {
            return;
        }

        Clear();

        Transform saved = root.Transform;
        root.Transform = Transform.Identity;
        root.UpdateJoints();

        _partCount = 1;
        foreach (EngineInstance child in root.Descendants)
        {
            _partCount++;
        }

        _parts = Arrays.New<CachedWire.Part>(_partCount);
        _vertexCount = 0;
        _indexCount = 0;

        int partIndex = 0;
        _parts[partIndex].Load(root, color);
        _indexCount += _parts[partIndex].IndexCount;
        _vertexCount += _parts[partIndex].VertexCount;
        partIndex++;

        foreach (EngineInstance child in root.Descendants)
        {
            _parts[partIndex].Load(child, color);
            _indexCount += _parts[partIndex].IndexCount;
            _vertexCount += _parts[partIndex].VertexCount;
            partIndex++;
        }

        root.Transform = saved;
        root?.UpdateJoints();

        if (_indexCount > MaxIndices)
        {
            Log.Trace("way too many indicies in the wireframe object");
            Clear();
            return;
        }

        _indices = new ushort[_indexCount];
        _drawnVertices = new WireVertex[_vertexCount];
    }

    public void Draw(IRenderCamera camera, in Transform transform)
    {
        MaterialStates.Unlit(ref RenderHost.Pipeline.States, false);
        RenderHost.Pipeline.SetTexture(0, PipelineTexture.None);
        MaterialStates.VertexColor(ref RenderHost.Pipeline.States);

        if (_vertexCount == 0)
        {
            return;
        }

        int vertexOffset = 0;
        uint visibleIndexCount = 0;
        for (int partIndex = 0; partIndex < _partCount; partIndex++)
        {
            CachedWire.Part part = _parts[partIndex];
            if (!part.Visible)
            {
                continue;
            }

            part.CopyIndices(MemoryExtensions.AsSpan(_indices, (int)visibleIndexCount), vertexOffset);
            visibleIndexCount += (uint)part.IndexCount;

            Span<WireVertex> drawn = MemoryExtensions.AsSpan(_drawnVertices, vertexOffset, part.VertexCount);
            drawn.Clear();
            WireVertex[] vertices = part._vertices ?? [];
            MemoryExtensions.AsSpan(vertices, 0, Math.Min(vertices.Length, part.VertexCount)).CopyTo(drawn);
            vertexOffset += part.VertexCount;
        }

        MaterialStates.Disable(ref RenderHost.Pipeline.Stage(0));

        PipelineExtensions.SetObjectTransform(RenderHost.Pipeline, camera.InverseTransform, transform, true);

        RenderHost.Pipeline.DrawIndexed<WireVertex>(PrimitiveType.LineList, WireVertexFormat, _drawnVertices, (uint)vertexOffset, _indices, visibleIndexCount);
        RenderHost.Pipeline.States.ColorVertex = false;
    }

    internal const int MaxIndices = 16000;

    [StructLayout(LayoutKind.Sequential)]
    public struct WireVertex
    {
        public Vector Position;
        public uint Color;
    }

    internal const VertexFormat WireVertexFormat = VertexFormat.Xyz | VertexFormat.Diffuse;
}
