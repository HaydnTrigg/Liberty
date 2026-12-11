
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

    public partial struct Point
    {
        public float t;

        private uint bits;

        public float value
        {
            readonly get => global::System.BitConverter.UInt32BitsToSingle(bits);
            set => bits = global::System.BitConverter.SingleToUInt32Bits(value);
        }

        public uint packed
        {
            readonly get => bits;
            set => bits = value;
        }
    }

    public partial class Desc
    {
        public IGraph.ElemType type;
        public uint count;
        public IGraph.Point[]? points;
    }

    public abstract string? get_name();

    public abstract void set_desc(IGraph.Desc desc);

    public abstract float get_value(float t, IGraph.Range? range);

    public abstract uint get_packed(float t, IGraph.Range? range);

    public abstract void AddRef();

    public abstract void Release();
}
