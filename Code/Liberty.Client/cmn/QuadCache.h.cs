
namespace Liberty.Client;

public partial struct QuadGroup : global::System.IComparable<QuadGroup>
{
    public QuadGroup(uint crc)
    {
        this.crc = crc;
    }

    public QuadGroup(string? name)
    {
        crc = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(name!));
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

    public static bool operator <(QuadGroup left, QuadGroup right)
    {
        return left.crc < right.crc;
    }

    public static bool operator >(QuadGroup left, QuadGroup right)
    {
        return right < left;
    }

    public readonly int CompareTo(QuadGroup other)
    {
        return this < other ? -1 : other < this ? 1 : 0;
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

public partial class QuadImage : IClone<QuadImage>
{
    public MsgArg texture;
    public QuadRect uv;

    public QuadImage Clone()
    {
        QuadImage copy = new();
        copy.CopyFrom(this);
        return copy;
    }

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
            quads.clear();
            verts.clear();
        }

        public void init(MsgArg texture, int blend)
        {
            this.texture = texture;
            this.blend = blend;
            reset();
        }

        public int num_vertices()
        {
            return verts.size() + quads.size() * 4;
        }

        public Quad? add_quad()
        {
            return quads.emplace_back();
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
            int first = verts.size();
            verts.resize(first + count);
            return verts.data().Slice(first, count);
        }

        public StdVector<Quad> quads = new(() => new Quad());
        public StdVector<QuadCache.Vertex> verts = new();
        public MsgArg texture = (MsgArg)0;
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
