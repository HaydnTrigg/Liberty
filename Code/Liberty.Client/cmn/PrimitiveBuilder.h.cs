global using static Liberty.Client.PBenum;

namespace Liberty.Client;

public enum PBenum
{
    PB_POINTS = 0,
    PB_LINES = 1,
    PB_LINE_LOOP = 2,
    PB_LINE_STRIP = 3,
    PB_TRIANGLES = 4,
    PB_TRIANGLE_STRIP = 5,
    PB_TRIANGLE_FAN = 6,
    PB_QUADS = 7,
    PB_QUAD_STRIP = 8,
    PB_POLYGON = 9,
}

public interface IPrimitiveVertex
{
    static abstract global::Liberty.Graphics.VertexFormat FVFVERTEXTYPEFLAGS { get; }

    Vector pos { get; set; }
    byte b { get; set; }
    byte g { get; set; }
    byte r { get; set; }
    byte a { get; set; }
    float u { get; set; }
    float v { get; set; }
}

public partial class TPrimitiveBuilder<FVFVERTEXTYPE> where FVFVERTEXTYPE : unmanaged, IPrimitiveVertex
{
    public uint type;
    public FVFVERTEXTYPE[]? vertex_buffer;
    public uint current_vertex;
    public global::Liberty.Graphics.VertexFormat fvf_vertex_flags;
    public ushort[]? index_buffer;
    public uint current_index;

    protected global::Liberty.Graphics.RenderPipeline? render_pipeline;
    protected uint block_size;
    protected uint num_vertex;
    protected uint num_index;
    protected bool insert_at_end;
    protected bool watch_quad;
    protected uint quad_vert_count;
    protected byte last_r;
    protected byte last_g;
    protected byte last_b;
    protected byte last_a;
    protected float last_s;
    protected float last_t;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
public partial struct RPVertex : IPrimitiveVertex
{
    public Vector pos;
    public byte b;
    public byte g;
    public byte r;
    public byte a;
    public float u;
    public float v;

    static global::Liberty.Graphics.VertexFormat IPrimitiveVertex.FVFVERTEXTYPEFLAGS => D3DFVF_RPVERTEX;

    Vector IPrimitiveVertex.pos { get => pos; set => pos = value; }
    byte IPrimitiveVertex.b { get => b; set => b = value; }
    byte IPrimitiveVertex.g { get => g; set => g = value; }
    byte IPrimitiveVertex.r { get => r; set => r = value; }
    byte IPrimitiveVertex.a { get => a; set => a = value; }
    float IPrimitiveVertex.u { get => u; set => u = value; }
    float IPrimitiveVertex.v { get => v; set => v = value; }
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
public partial struct MTVERTEX : IPrimitiveVertex
{
    public Vector pos;
    public byte b;
    public byte g;
    public byte r;
    public byte a;
    public float u;
    public float v;
    public float u2;
    public float v2;

    static global::Liberty.Graphics.VertexFormat IPrimitiveVertex.FVFVERTEXTYPEFLAGS => MTVERTEX_FVFFLAGS;

    Vector IPrimitiveVertex.pos { get => pos; set => pos = value; }
    byte IPrimitiveVertex.b { get => b; set => b = value; }
    byte IPrimitiveVertex.g { get => g; set => g = value; }
    byte IPrimitiveVertex.r { get => r; set => r = value; }
    byte IPrimitiveVertex.a { get => a; set => a = value; }
    float IPrimitiveVertex.u { get => u; set => u = value; }
    float IPrimitiveVertex.v { get => v; set => v = value; }
}

public partial class MTPrimitiveBuilder : TPrimitiveBuilder<MTVERTEX>
{
    public MTPrimitiveBuilder(global::Liberty.Graphics.RenderPipeline? pipeline = null, uint blocksize = 128) : base(pipeline, blocksize)
    {
        last_s2 = last_t2 = 0.0f;
    }

    public void MultiTexCoord2f(float s, float t)
    {
        last_s2 = s;
        last_t2 = t;
    }

    public new void Vertex3f(float x, float y, float z)
    {
        ref MTVERTEX v = ref NextVertex();
        v.r = last_r;
        v.g = last_g;
        v.b = last_b;
        v.a = last_a;
        v.u = last_s;
        v.v = last_t;
        v.u2 = last_s2;
        v.v2 = last_t2;
        v.pos.X = x;
        v.pos.Y = y;
        v.pos.Z = z;
        current_vertex++;
        VerifyBuffer();
    }

    public float last_s2;
    public float last_t2;
}

public partial class TPrimitiveBuilder<FVFVERTEXTYPE>
{
    public TPrimitiveBuilder(global::Liberty.Graphics.RenderPipeline? pipeline = null, uint blocksize = 128)
    {
        type = global::Liberty.Graphics.D3D8Values.PrimitivePointList;
        vertex_buffer = null;
        current_vertex = 0;
        fvf_vertex_flags = FVFVERTEXTYPE.FVFVERTEXTYPEFLAGS;
        index_buffer = null;
        current_index = 0;

        render_pipeline = pipeline;

        block_size = blocksize;
        num_vertex = 0;
        num_index = 0;
        insert_at_end = false;
        watch_quad = false;
        quad_vert_count = 0;
        last_r = last_g = last_b = last_a = 255;
        last_s = last_t = 0.0f;
    }

    protected virtual void Destruct()
    {
        if (render_pipeline != null)
        {
            render_pipeline = null;
        }

        vertex_buffer = null;
        index_buffer = null;
    }

    public void Delete() => Destruct();

    public void SetPipeline(global::Liberty.Graphics.RenderPipeline? pipeline)
    {
        if (render_pipeline != null)
        {
            render_pipeline = null;
        }
        if (pipeline != null)
        {
            render_pipeline = pipeline;
        }
    }

    public void VerifyBuffer()
    {
        if (current_vertex >= num_vertex)
        {
            FVFVERTEXTYPE[] v = new FVFVERTEXTYPE[num_vertex + block_size];
            if (vertex_buffer != null)
            {
                global::System.Array.Copy(vertex_buffer, v, num_vertex);
            }
            vertex_buffer = v;
            num_vertex += block_size;
        }
    }

    public void VerifyIndexBuffer(uint count)
    {
        if (current_index + count > num_index)
        {
            uint grow = block_size * 3;
            ushort[] i = new ushort[num_index + grow];
            if (index_buffer != null)
            {
                global::System.Array.Copy(index_buffer, i, num_index);
            }
            index_buffer = i;
            num_index += grow;
        }
    }

    public void Reset()
    {
        current_vertex = 0;
        quad_vert_count = 0;
        watch_quad = false;
        insert_at_end = false;
        current_index = 0;

        VerifyBuffer();
        VerifyIndexBuffer(1);
    }

    public void Begin(PBenum _type)
    {
        Reset();
        switch (_type)
        {
            case PB_POINTS:
                type = global::Liberty.Graphics.D3D8Values.PrimitivePointList;
                break;
            case PB_LINES:
                type = global::Liberty.Graphics.D3D8Values.PrimitiveLineList;
                break;
            case PB_LINE_LOOP:
                type = global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip;
                insert_at_end = true;
                break;
            case PB_LINE_STRIP:
                type = global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip;
                break;
            case PB_TRIANGLES:
                type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList;
                break;
            case PB_TRIANGLE_STRIP:
                type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleStrip;
                break;
            case PB_POLYGON:
            case PB_TRIANGLE_FAN:
                type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleFan;
                break;
            case PB_QUAD_STRIP:
            case PB_QUADS:
                type = global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList;
                watch_quad = true;
                break;
            default:
                break;
        }
    }

    public void Color4f(float r, float g, float b, float a)
    {
        last_r = (byte)DoubleToInt(r * 255.0);
        last_g = (byte)DoubleToInt(g * 255.0);
        last_b = (byte)DoubleToInt(b * 255.0);
        last_a = (byte)DoubleToInt(a * 255.0);
    }

    public void Color3f(float r, float g, float b)
    {
        last_r = (byte)DoubleToInt(r * 255.0);
        last_g = (byte)DoubleToInt(g * 255.0);
        last_b = (byte)DoubleToInt(b * 255.0);
        last_a = 255;
    }

    public void Color4ub(byte r, byte g, byte b, byte a)
    {
        last_r = r;
        last_g = g;
        last_b = b;
        last_a = a;
    }

    public void TexCoord2f(float s, float t)
    {
        last_s = s;
        last_t = t;
    }

    protected ref FVFVERTEXTYPE NextVertex()
    {
        if (watch_quad)
        {
            if ((quad_vert_count & 3) == 3)
            {
                current_vertex += 2;
                VerifyBuffer();
                vertex_buffer![current_vertex - 2] = vertex_buffer[current_vertex - 5];
                vertex_buffer[current_vertex - 1] = vertex_buffer[current_vertex - 3];
            }
            quad_vert_count++;
        }
        return ref vertex_buffer![current_vertex];
    }

    public ushort Vertex3f(float x, float y, float z)
    {
        ref FVFVERTEXTYPE v = ref NextVertex();
        v.r = last_r;
        v.g = last_g;
        v.b = last_b;
        v.a = last_a;
        v.u = last_s;
        v.v = last_t;
        v.pos = new Vector(x, y, z);
        current_vertex++;
        VerifyBuffer();
        return (ushort)(current_vertex - 1);
    }

    public void Vertex2f(float x, float y)
    {
        Vertex3f(x, y, 0.0f);
    }

    public void IndexTriangle(uint a, uint b, uint c)
    {
        VerifyIndexBuffer(3);
        index_buffer![current_index++] = (ushort)a;
        index_buffer[current_index++] = (ushort)b;
        index_buffer[current_index++] = (ushort)c;
    }

    public void IndexQuad(uint a, uint b, uint c, uint d)
    {
        VerifyIndexBuffer(6);
        index_buffer![current_index++] = (ushort)a;
        index_buffer[current_index++] = (ushort)b;
        index_buffer[current_index++] = (ushort)c;
        index_buffer[current_index++] = (ushort)a;
        index_buffer[current_index++] = (ushort)c;
        index_buffer[current_index++] = (ushort)d;
    }

    public void EndIndexed()
    {
        if (render_pipeline != null)
        {
            render_pipeline.DrawIndexed<FVFVERTEXTYPE>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, fvf_vertex_flags, vertex_buffer, current_vertex, index_buffer, current_index);
        }
    }

    public void End()
    {
        if (current_vertex == 0)
        {
            return;
        }

        if (insert_at_end)
        {
            vertex_buffer![current_vertex] = vertex_buffer[0];
            current_vertex++;
        }

        if (render_pipeline != null)
        {
            render_pipeline.Draw<FVFVERTEXTYPE>(type, fvf_vertex_flags, vertex_buffer, current_vertex);
        }
    }
}

public static partial class Globals
{
    public const global::Liberty.Graphics.VertexFormat D3DFVF_RPVERTEX = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Texture1;
    public const global::Liberty.Graphics.VertexFormat MTVERTEX_FVFFLAGS = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Texture2;
}
