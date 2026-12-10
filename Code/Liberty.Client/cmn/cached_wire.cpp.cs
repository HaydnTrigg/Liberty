
namespace Liberty.Client;
using static Liberty.Client.cached_wire_cpp;

public partial class CachedWire
{
    public partial class Part
    {
        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public void load(int inst, uint part_color)
        {
            global::Liberty.Engine.Scene.SceneEngine engine = DALib.Engine;
            color = part_color;
            instance = inst;
            all_edges = false;

            Transform xform = engine.GetTransform(inst);

            global::Liberty.Rendering.Meshes.VMeshWireframe? wire;
            if ((wire = ClientDALib.Wires.QueryInstance(instance)) != null)
            {
                build(wire, xform);
            }
            else
            {
                global::Liberty.Rendering.Meshes.IMesh? mesh;
                if ((mesh = ClientDALib.Renderer!.QueryInstance(instance, typeof(global::Liberty.Rendering.Meshes.IMesh)) as global::Liberty.Rendering.Meshes.IMesh) != null)
                {
                    build(mesh, xform);
                }
            }
        }

        public void build(global::Liberty.Rendering.Meshes.IMesh mesh, in Transform xform)
        {
            num_indices = build_edges(mesh, xform);
            build_edges(mesh, xform);
        }

        public void copy_indices(global::System.Span<ushort> dst, int @base)
        {
            for (int j = 0; j < num_indices; j++)
            {
                dst[j] = (ushort)(indices[j] + @base);
            }
        }

        public int num_vertices = 0;
        internal WireVertex[]? vertices;
        public int num_indices = 0;
        public ushort[]? indices;
        public int instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        public uint color = 0xFFFFFFFF;
        public bool marked = false;
        public bool visible = true;
        public bool all_edges = false;
    }

    public CachedWire()
    {
        parts = null;
        num_parts = 0;
        num_indices = 0;
        num_vertices = 0;
        indices = null;
    }

    public void Clear()
    {
        if (parts != null)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].Delete();
            }
        }
        parts = null;
        num_parts = 0;
        num_indices = 0;
        num_vertices = 0;
        indices = null;
    }

    public void Mark(int inst, bool children)
    {
        for (int i = 0; i < num_parts; i++)
        {
            if (parts[i].instance == inst)
            {
                parts[i].marked = true;
                break;
            }
        }

        if (!children)
        {
            return;
        }

        for (int child = DALib.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = DALib.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            for (int i = 0; i < num_parts; i++)
            {
                if (parts[i].instance == child)
                {
                    parts[i].marked = true;
                    break;
                }
            }
        }
    }

    public void HideMarked()
    {
        for (int i = 1; i < num_parts; i++)
        {
            if (parts[i].marked)
            {
                parts[i].visible = false;
            }
        }
    }

    public bool Show(int inst, bool children, uint color)
    {
        global::System.Func<int, bool> show = (int instance) =>
        {
            for (int i = 0; i < num_parts; i++)
            {
                CachedWire.Part part = parts[i];
                if (part.instance != instance)
                {
                    continue;
                }

                part.visible = true;
                if (color != part.color)
                {
                    part.color = color;
                    for (int j = 0; j < part.num_vertices; j++)
                    {
                        part.vertices[j].color = color;
                    }
                }

                return true;
            }

            return false;
        };

        bool found = show(inst);

        if (children)
        {
            for (int child = DALib.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
                child = DALib.Engine.GetInstanceChildNext(inst, global::Liberty.Engine.Scene.EngineFlags.None, child))
            {
                if (show(child))
                {
                    found = true;
                }
            }
        }

        return found;
    }

    public bool Init(int root, uint color)
    {
        if (root == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return false;
        }

        Clear();

        Transform saved = DALib.Engine.GetTransform(root);
        DALib.Engine.SetTransform(root, Transform.Identity);
        DALib.Engine.UpdateInstance(root, global::Liberty.Engine.Scene.EngineFlags.None, 0);

        num_parts = 1;
        for (int child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            num_parts++;
        }

        parts = Arrays.New<CachedWire.Part>(num_parts);
        num_vertices = 0;
        num_indices = 0;

        int part = 0;
        parts[part].load(root, color);
        num_indices += parts[part].num_indices;
        num_vertices += parts[part].num_vertices;
        part++;

        for (int child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex); child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            parts[part].load(child, color);
            num_indices += parts[part].num_indices;
            num_vertices += parts[part].num_vertices;
            part++;
        }

        DALib.Engine.SetTransform(root, saved);
        DALib.Engine.UpdateInstance(root, global::Liberty.Engine.Scene.EngineFlags.None, 0);

        if (num_indices > MAX_WIRE_INDICES)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_TRACE_1), "%s(%d) : TRACE_1:General:%s", "Lancer/cmn/cached_wire.cpp", 412, "way too many indicies in the wireframe object");
            Clear();
            return false;
        }

        indices = new ushort[num_indices];
        return true;
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Transform xform)
    {
        set_render_states(ClientDALib.Pipeline, unlit_opaque_states);
        ClientDALib.Pipeline.SetTexture(0, 0);
        set_render_states(ClientDALib.Pipeline, vertex_color_states);

        if (num_vertices == 0)
        {
            return;
        }

        global::Liberty.Graphics.VertexBufferDescription desc = new global::Liberty.Graphics.VertexBufferDescription();
        desc.Flags = global::Liberty.Graphics.VertexBufferDescription.ArrayOfStructures;
        desc.Positions = desc.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
        desc.Positions = desc.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<WireVertex>() };
        desc.Positions = desc.Positions with { Indices = default };
        desc.Colors = desc.Colors with { Size = sizeof(uint) };
        desc.Colors = desc.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<WireVertex>() };
        desc.Colors = desc.Colors with { Indices = default };
        desc.Format = WIRE_VERTEX_FORMAT;

        int @base = 0;
        uint count = 0;
        global::Liberty.Graphics.VertexAcquire vb;
        if (ClientDALib.Pipeline.AcquireVertexBuffer(WIRE_VERTEX_FORMAT, (uint)num_vertices, out vb) < global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return;
        }
        uint vertex_size = fvf_sizeof(vb.VertexFormat);

        for (int i = 0; i < num_parts; i++)
        {
            CachedWire.Part part = parts[i];
            if (!part.visible)
            {
                continue;
            }

            part.copy_indices(global::System.MemoryExtensions.AsSpan(indices, (int)count), @base);
            count += (uint)part.num_indices;

            int n = part.num_vertices;
            WireVertex[]? v = part.vertices;
            desc.Positions = desc.Positions with { Data = v != null ? global::Liberty.Graphics.VertexItem.Bytes(v, 0) : default };
            desc.Positions = desc.Positions with { Count = n };
            desc.Colors = desc.Colors with { Data = v != null ? global::Liberty.Graphics.VertexItem.Bytes(v, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>()) : default };
            desc.Colors = desc.Colors with { Count = n };
            desc.VertexCount = n;
            desc.Copy(vb.Locked<byte>((int)((uint)(@base + n) * vertex_size)).Slice((int)((uint)@base * vertex_size)), vb.VertexFormat, 0, n);
            @base += n;
        }

        ClientDALib.Pipeline.ReleaseVertexBuffer(vb.VertexBuffer);
        set_texture_stage_states(ClientDALib.Pipeline, 0, disabled_stage_states);

        uint viewspace_lights = 1;
        if (ClientDALib.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint value) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewspace_lights = value;
        }
        if (viewspace_lights != 0)
        {
            Transform modelview = camera.InverseTransform * xform;
            global::Liberty.Rendering.PipelineExtensions.SetModelView(ClientDALib.Pipeline!, modelview);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetWorld(ClientDALib.Pipeline!, xform);
            global::Liberty.Rendering.PipelineExtensions.SetView(ClientDALib.Pipeline!, camera.InverseTransform);
        }

        ClientDALib.Pipeline.DrawIndexedVertexBuffer(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, vb.VertexBuffer, vb.Offset, (uint)@base, indices, count);
        set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
    }
}

public partial class CachedWire
{
    public partial class Part
    {
        public void build(global::Liberty.Rendering.Meshes.VMeshWireframe? wire, in Transform xform)
        {
            global::Liberty.Engine.Meshes.VMeshData? mesh = wire.MeshData;
            global::Liberty.Engine.Meshes.VWireData? data = wire.Data;
            if (mesh == null || data == null)
            {
                return;
            }

            num_vertices = data.VertexCount;
            if (num_vertices == 0)
            {
                return;
            }

            uint vertex_size = fvf_sizeof(mesh.VertexFormat);
            vertices = new WireVertex[num_vertices];
            num_indices = data.Indices.Length;
            indices = new ushort[num_indices];

            global::System.ReadOnlySpan<byte> points = global::System.MemoryExtensions.AsSpan(mesh.Bytes, mesh.VertexOffset);

            uint map_size = (uint)mesh.VertexCount;
            ushort[] map = new ushort[map_size];
            global::System.Array.Fill(map, (ushort)0xFFFF);

            ushort next = 0;
            ushort[] src = data.Indices;
            for (int i = 0; i < num_indices; i++)
            {
                ushort index = src[i];
                ref ushort mapped = ref map[index];
                if (mapped == UNMAPPED)
                {
                    mapped = next++;
                    uint offset = (ushort)(index + data.StartVertex) * vertex_size;
                    Vector point = global::System.Runtime.InteropServices.MemoryMarshal.Read<Vector>(points.Slice((int)offset));
                    vertices[mapped].pos = xform.RotateTranslate(point);
                    vertices[mapped].color = color;
                }

                indices[i] = mapped;
            }

        }

        public int build_edges(global::Liberty.Rendering.Meshes.IMesh mesh, in Transform xform)
        {
            int result = 0;
            uint count = 0;
            int next = 0;
            ushort[]? map = null;
            global::System.ReadOnlySpan<Vector> points = default;

            if (num_indices != 0 && indices == null)
            {
                indices = new ushort[num_indices];
                mesh.LockFaceGroup(0);
                mesh.LockFaceGroupData(global::Liberty.Engine.Meshes.MeshElements.Edges);
                uint stride, size, num_points;
                mesh.GetFaceGroupData<Vector>(global::Liberty.Engine.Meshes.MeshElements.Edges, out points, out stride, out size, out num_points);
                vertices = new WireVertex[num_points];
                mesh.UnlockFaceGroup();
                map = new ushort[num_points];
                global::System.Array.Fill(map, (ushort)0xFFFF);
            }

            uint num_groups = 0;
            num_groups = (uint)mesh.FaceGroupCount;
            for (uint group = 0; group < num_groups; group++)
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

                uint stride, size, num_angles;
                mesh.GetFaceGroupData<float>(global::Liberty.Engine.Meshes.MeshElements.EdgeAngles, out global::System.ReadOnlySpan<float> angles, out stride, out size, out num_angles);
                uint num_angle_indices;
                mesh.GetFaceGroupIndices(global::Liberty.Engine.Meshes.MeshElements.EdgeAngles, out global::System.ReadOnlySpan<ushort> angle_indices, out num_angle_indices);
                uint num_edge_indices;
                mesh.GetFaceGroupIndices(global::Liberty.Engine.Meshes.MeshElements.Edges, out global::System.ReadOnlySpan<ushort> edge_indices, out num_edge_indices);

                for (uint edge = 0; edge < num_edge_indices / 2; edge++)
                {
                    if (!all_edges && angles[angle_indices[(int)edge]] <= SHARP_EDGE_ANGLE)
                    {
                        break;
                    }

                    if (indices != null)
                    {
                        for (int end = 0; end < 2; end++)
                        {
                            ushort index = edge_indices[(int)(edge * 2 + end)];
                            ushort v = map![index];
                            if (v == UNMAPPED)
                            {
                                v = (ushort)count++;
                                map[index] = v;
                                vertices![v].pos = xform.RotateTranslate(points[index]);
                                vertices[v].color = color;
                            }

                            indices[next++] = v;
                        }
                    }

                    result += 2;
                }

                mesh.UnlockFaceGroup();
            }

            if (vertices != null)
            {
                num_vertices = (int)count;
            }

            return result;
        }
    }
}

internal static partial class cached_wire_cpp
{
    internal const int MAX_WIRE_INDICES = 16000;
    internal const float SHARP_EDGE_ANGLE = 0.1f;
    internal const ushort UNMAPPED = 0xFFFF;

    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
    public partial struct WireVertex
    {
        public Vector pos;
        public uint color;
    }

    internal const uint WIRE_VERTEX_FORMAT = 66;
}
