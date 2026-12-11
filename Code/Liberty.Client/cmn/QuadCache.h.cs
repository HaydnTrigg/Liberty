
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace Liberty.Client;

public partial struct QuadGroup
{
    public QuadGroup(uint crc)
    {
        this.crc = crc;
    }

    public QuadGroup(string? name)
    {
        crc = global::Liberty.Engine.Components.DacomCrc.Compute(name!);
    }

    public static bool operator ==(QuadGroup left, QuadGroup right)
    {
        return left.crc == right.crc;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is QuadGroup other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return (int)crc;
    }

    public static bool operator !=(QuadGroup left, QuadGroup right)
    {
        return left.crc != right.crc;
    }

    private uint crc;
}

public partial struct QuadRect
{
    public float x0;
    public float y0;
    public float x1;
    public float y1;
}

public partial class QuadImage
{
    public uint texture;
    public QuadRect uv;

    public void CopyFrom(QuadImage other)
    {
        texture = other.texture;
        uv = other.uv;
    }
}

public partial class Quad
{
    public QuadRect rect;
    public float z;
    public float rhw;
    public QuadRect uv;
    public uint color;
}

public static partial class QuadCache
{
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
    public partial struct Vertex
    {
        public void set(float x, float y, float z, float rhw, uint diffuse, float u, float v)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            this.rhw = rhw;
            this.diffuse = diffuse;
            specular = 0;
            this.u = u;
            this.v = v;
        }

        public float x;
        public float y;
        public float z;
        public float rhw;
        public uint diffuse;
        public uint specular;
        public float u;
        public float v;
    }

    public partial class Batch
    {
        public void reset()
        {
            quads.Clear();
            verts.Clear();
        }

        public void init(uint texture, int blend)
        {
            this.texture = texture;
            this.blend = blend;
            reset();
        }

        public int num_vertices()
        {
            return verts.Count + quads.Count * 4;
        }

        public Quad? add_quad()
        {
            Quad quad = new();
            quads.Add(quad);
            return quad;
        }

        public void add_quad(in QuadRect rect, in QuadRect uv, uint color)
        {
            Quad? q = add_quad();
            q.rect = rect;
            q.z = 1.0f;
            q.rhw = 1.0f;
            q.uv = uv;
            q.color = color;
        }

        public global::System.Span<QuadCache.Vertex> add_vertices(int count)
        {
            int first = verts.Count;
            CollectionsMarshal.SetCount(verts, first + count);
            global::System.Span<QuadCache.Vertex> added = CollectionsMarshal.AsSpan(verts).Slice(first, count);
            added.Clear();
            return added;
        }

        public List<Quad> quads = [];
        public List<QuadCache.Vertex> verts = [];
        public uint texture = 0;
        public int blend = 0;
    }
    public static readonly QuadGroup noGroup = new(0u);
    public static readonly QuadGroup currentGroupKey = new(0xFFFFFFFFu);
    public static QuadImage defaultImage = new() { texture = 0, uv = new QuadRect { x0 = 0.0f, y0 = 0.0f, x1 = 1.0f, y1 = 1.0f } };
}

public static partial class Globals
{
    public static QuadImage ToQuadImage(global::Liberty.Graphics.Textures.TextureFrame frame)
    {
        return new QuadImage { texture = frame.Texture, uv = new QuadRect { x0 = frame.U0, y0 = frame.V0, x1 = frame.U1, y1 = frame.V1 } };
    }
}
