
namespace Liberty.Client;

public abstract partial class IGraph
{
    public enum ElemType
    {
        INTEGER = 1,
        FLOAT = 2,
        COLOR = 3,
    }

    public partial class Range
    {
        public Range(bool clamp, float low, float high)
        {
            this.clamp = clamp;
            this.low = low;
            this.high = high;
        }

        public float wrap(float t)
        {
            if (clamp)
            {
                t = t < low ? low : t;
                double high1 = high - 0.001;
                t = (float)(high1 < t ? high1 : t);
            }
            else
            {
                float length = high - low;
                double x = (t - low) / length;
                t = (float)(global::System.Math.Abs(x - global::System.Math.Floor(x)) * length);
            }
            return t;
        }

        public float normalize(float t)
        {
            return (t - low) / (high - low);
        }

        public bool clamp;
        public float low;
        public float high;
    }

    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit)]
    public partial struct Point
    {
        [global::System.Runtime.InteropServices.FieldOffset(0)]
        public float t;

        [global::System.Runtime.InteropServices.FieldOffset(4)]
        public float value;

        [global::System.Runtime.InteropServices.FieldOffset(4)]
        public uint packed;
    }

    public partial class Desc : IClone<Desc>
    {
        public IGraph.ElemType type;
        public uint count;
        public IGraph.Point[]? points;

        public Desc Clone()
        {
            Desc copy = new Desc();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Desc other)
        {
            type = other.type;
            count = other.count;
            points = other.points;
        }
    }

    public abstract string? get_name();

    public abstract IGraph.ElemType get_type();

    public abstract uint get_count();

    public abstract IGraph.Range? get_range();

    public abstract IGraph.Desc get_desc();

    public abstract void set_desc(IGraph.Desc desc);

    public abstract float get_value(float t, IGraph.Range? range);

    public abstract uint get_packed(float t, IGraph.Range? range);

    public abstract int AddRef();

    public abstract int Release();
}
