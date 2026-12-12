namespace Liberty.Client.Common;

public class CachedWire
{
    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    private CachedWire.Part[]? _parts;
    private int _partCount;
    private int _indexCount;
    private int _vertexCount;
    private ushort[]? _indices;

    public class Part
    {
        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public void Load(int instance, uint partColor)
        {
            global::Liberty.Engine.Scene.SceneEngine engine = EngineHost.Engine;
            Color = partColor;
            Instance = instance;
            AllEdges = false;

            Transform transform = engine.GetTransform(instance);

            global::Liberty.Rendering.Meshes.VMeshWireframe? wire;
            if ((wire = RenderHost.Wires.QueryInstance(Instance)) != null)
            {
                Build(wire, transform);
            }
            else
            {
                global::Liberty.Rendering.Meshes.IMesh? mesh;
                if ((mesh = RenderHost.Renderer.QueryInstance(Instance, typeof(global::Liberty.Rendering.Meshes.IMesh)) as global::Liberty.Rendering.Meshes.IMesh) != null)
                {
                    Build(mesh, transform);
                }
            }
        }

        public void Build(global::Liberty.Rendering.Meshes.IMesh mesh, in Transform transform)
        {
            IndexCount = BuildEdges(mesh, transform);
            BuildEdges(mesh, transform);
        }

        public void CopyIndices(global::System.Span<ushort> destination, int vertexOffset)
        {
            for (int index = 0; index < IndexCount; index++)
            {
                destination[index] = (ushort)(Indices[index] + vertexOffset);
            }
        }

        public int VertexCount = 0;
        internal WireVertex[]? _vertices;
        public int IndexCount = 0;
        public ushort[]? Indices;
        public int Instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        public uint Color = 0xFFFFFFFF;
        public bool Marked = false;
        public bool Visible = true;
        public bool AllEdges = false;

        internal const float SharpEdgeAngle = 0.1f;
        internal const ushort Unmapped = 0xFFFF;

        public void Build(global::Liberty.Rendering.Meshes.VMeshWireframe? wire, in Transform transform)
        {
            global::Liberty.Engine.Meshes.VMeshData? mesh = wire.MeshData;
            global::Liberty.Engine.Meshes.VWireData? wireData = wire.Data;
            if (mesh == null || wireData == null)
            {
                return;
            }

            VertexCount = wireData.VertexCount;
            if (VertexCount == 0)
            {
                return;
            }

            uint vertexSize = VertexFormatSize.Of((global::Liberty.Graphics.VertexFormat)mesh.VertexFormat);
            _vertices = new WireVertex[VertexCount];
            IndexCount = wireData.Indices.Length;
            Indices = new ushort[IndexCount];

            global::System.ReadOnlySpan<byte> meshVertexBytes = global::System.MemoryExtensions.AsSpan(mesh.Bytes, mesh.VertexOffset);

            uint mapSize = (uint)mesh.VertexCount;
            ushort[] wireVertexOfMeshVertex = new ushort[mapSize];
            global::System.Array.Fill(wireVertexOfMeshVertex, Unmapped);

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
                    Vector point = global::System.Runtime.InteropServices.MemoryMarshal.Read<Vector>(meshVertexBytes.Slice((int)offset));
                    _vertices[mapped].Position = transform.RotateTranslate(point);
                    _vertices[mapped].Color = Color;
                }

                Indices[wireIndex] = mapped;
            }
        }

        public int BuildEdges(global::Liberty.Rendering.Meshes.IMesh mesh, in Transform transform)
        {
            int sharpEdgeIndexCount = 0;
            uint wireVertexCount = 0;
            int nextIndex = 0;
            ushort[]? wireVertexOfMeshVertex = null;
            global::System.ReadOnlySpan<Vector> points = default;

            if (IndexCount != 0 && Indices == null)
            {
                Indices = new ushort[IndexCount];
                mesh.LockFaceGroup(0);
                mesh.LockFaceGroupData(global::Liberty.Engine.Meshes.MeshElements.Edges);
                uint pointCount;
                mesh.GetFaceGroupData<Vector>(global::Liberty.Engine.Meshes.MeshElements.Edges, out points, out pointCount);
                _vertices = new WireVertex[pointCount];
                mesh.UnlockFaceGroup();
                wireVertexOfMeshVertex = new ushort[pointCount];
                global::System.Array.Fill(wireVertexOfMeshVertex, Unmapped);
            }

            uint groupCount = 0;
            groupCount = (uint)mesh.FaceGroupCount;
            for (uint group = 0; group < groupCount; group++)
            {
                if (mesh.LockFaceGroup((int)group) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    continue;
                }

                if (mesh.LockFaceGroupData(global::Liberty.Engine.Meshes.MeshElements.Edges | global::Liberty.Engine.Meshes.MeshElements.EdgeAngles) == global::Liberty.Graphics.GraphicsResult.NotFound)
                {
                    mesh.UnlockFaceGroup();
                    return 0;
                }

                mesh.LockFaceGroupIndices(global::Liberty.Engine.Meshes.MeshElements.Edges | global::Liberty.Engine.Meshes.MeshElements.EdgeAngles);

                mesh.GetFaceGroupData<float>(global::Liberty.Engine.Meshes.MeshElements.EdgeAngles, out global::System.ReadOnlySpan<float> angles, out _);
                mesh.GetFaceGroupIndices(global::Liberty.Engine.Meshes.MeshElements.EdgeAngles, out global::System.ReadOnlySpan<ushort> angleIndices, out _);
                uint edgeIndexCount;
                mesh.GetFaceGroupIndices(global::Liberty.Engine.Meshes.MeshElements.Edges, out global::System.ReadOnlySpan<ushort> edgeIndices, out edgeIndexCount);

                for (uint edge = 0; edge < edgeIndexCount / 2; edge++)
                {
                    if (!AllEdges && angles[angleIndices[(int)edge]] <= SharpEdgeAngle)
                    {
                        break;
                    }

                    if (Indices != null)
                    {
                        for (int end = 0; end < 2; end++)
                        {
                            ushort index = edgeIndices[(int)(edge * 2 + end)];
                            ushort vertex = wireVertexOfMeshVertex![index];
                            if (vertex == Unmapped)
                            {
                                vertex = (ushort)wireVertexCount++;
                                wireVertexOfMeshVertex[index] = vertex;
                                _vertices![vertex].Position = transform.RotateTranslate(points[index]);
                                _vertices[vertex].Color = Color;
                            }

                            Indices[nextIndex++] = vertex;
                        }
                    }

                    sharpEdgeIndexCount += 2;
                }

                mesh.UnlockFaceGroup();
            }

            if (_vertices != null)
            {
                VertexCount = (int)wireVertexCount;
            }

            return sharpEdgeIndexCount;
        }
    }

    public CachedWire()
    {
        _parts = null;
        _partCount = 0;
        _indexCount = 0;
        _vertexCount = 0;
        _indices = null;
    }

    public void Clear()
    {
        if (_parts != null)
        {
            for (int partIndex = 0; partIndex < _parts.Length; partIndex++)
            {
                _parts[partIndex].Delete();
            }
        }
        _parts = null;
        _partCount = 0;
        _indexCount = 0;
        _vertexCount = 0;
        _indices = null;
    }

    public void Mark(int instance, bool children)
    {
        for (int partIndex = 0; partIndex < _partCount; partIndex++)
        {
            if (_parts[partIndex].Instance == instance)
            {
                _parts[partIndex].Marked = true;
                break;
            }
        }

        if (!children)
        {
            return;
        }

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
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

    public void Show(int instance, bool children, uint color)
    {
        global::System.Action<int> show = (int target) =>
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
                    for (int vertexIndex = 0; vertexIndex < part.VertexCount; vertexIndex++)
                    {
                        part._vertices[vertexIndex].Color = color;
                    }
                }

                return;
            }
        };

        show(instance);

        if (children)
        {
            for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
                child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
            {
                show(child);
            }
        }
    }

    public void Init(int root, uint color)
    {
        if (root == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        Clear();

        Transform saved = EngineHost.Engine.GetTransform(root);
        EngineHost.Engine.SetTransform(root, Transform.Identity);
        EngineHost.Engine.UpdateInstance(root, global::Liberty.Engine.Scene.EngineFlags.None, 0);

        _partCount = 1;
        for (int child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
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

        for (int child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            _parts[partIndex].Load(child, color);
            _indexCount += _parts[partIndex].IndexCount;
            _vertexCount += _parts[partIndex].VertexCount;
            partIndex++;
        }

        EngineHost.Engine.SetTransform(root, saved);
        EngineHost.Engine.UpdateInstance(root, global::Liberty.Engine.Scene.EngineFlags.None, 0);

        if (_indexCount > MaxIndices)
        {
            GameLog.Trace("way too many indicies in the wireframe object");
            Clear();
            return;
        }

        _indices = new ushort[_indexCount];
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Transform transform)
    {
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.UnlitOpaque);
        RenderHost.Pipeline.SetTexture(0, 0);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);

        if (_vertexCount == 0)
        {
            return;
        }

        global::Liberty.Graphics.VertexBufferDescription description = new global::Liberty.Graphics.VertexBufferDescription();
        description.Flags = global::Liberty.Graphics.VertexDescriptionFlags.ArrayOfStructures;
        description.Positions = description.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
        description.Positions = description.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<WireVertex>() };
        description.Positions = description.Positions with { Indices = default };
        description.Colors = description.Colors with { Size = sizeof(uint) };
        description.Colors = description.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<WireVertex>() };
        description.Colors = description.Colors with { Indices = default };
        description.Format = WireVertexFormat;

        int vertexOffset = 0;
        uint visibleIndexCount = 0;
        global::Liberty.Graphics.VertexAcquire buffer;
        if (RenderHost.Pipeline.AcquireVertexBuffer(WireVertexFormat, (uint)_vertexCount, out buffer) < global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return;
        }
        uint vertexSize = VertexFormatSize.Of(buffer.VertexFormat);

        for (int partIndex = 0; partIndex < _partCount; partIndex++)
        {
            CachedWire.Part part = _parts[partIndex];
            if (!part.Visible)
            {
                continue;
            }

            part.CopyIndices(global::System.MemoryExtensions.AsSpan(_indices, (int)visibleIndexCount), vertexOffset);
            visibleIndexCount += (uint)part.IndexCount;

            int vertexCount = part.VertexCount;
            WireVertex[]? vertices = part._vertices;
            description.Positions = description.Positions with { Data = vertices != null ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 0) : default };
            description.Positions = description.Positions with { Count = vertexCount };
            description.Colors = description.Colors with { Data = vertices != null ? global::Liberty.Graphics.VertexItem.Bytes(vertices, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>()) : default };
            description.Colors = description.Colors with { Count = vertexCount };
            description.VertexCount = vertexCount;
            description.Copy(buffer.Locked<byte>((int)((uint)(vertexOffset + vertexCount) * vertexSize)).Slice((int)((uint)vertexOffset * vertexSize)), buffer.VertexFormat, 0, vertexCount);
            vertexOffset += vertexCount;
        }

        RenderHost.Pipeline.ReleaseVertexBuffer(buffer.VertexBuffer);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.DisabledStage);

        uint viewSpaceLights = 1;
        if (RenderHost.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint queried) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewSpaceLights = queried;
        }
        if (viewSpaceLights != 0)
        {
            Transform modelView = camera.InverseTransform * transform;
            global::Liberty.Rendering.PipelineExtensions.SetModelView(RenderHost.Pipeline, modelView);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetWorld(RenderHost.Pipeline, transform);
            global::Liberty.Rendering.PipelineExtensions.SetView(RenderHost.Pipeline, camera.InverseTransform);
        }

        RenderHost.Pipeline.DrawIndexedVertexBuffer(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, buffer.VertexBuffer, buffer.Offset, (uint)vertexOffset, _indices, visibleIndexCount);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
    }

    internal const int MaxIndices = 16000;

    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct WireVertex
    {
        public Vector Position;
        public uint Color;
    }

    internal const global::Liberty.Graphics.VertexFormat WireVertexFormat = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse;
}
