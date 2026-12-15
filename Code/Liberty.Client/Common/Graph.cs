namespace Liberty.Client.Common;

public abstract class Graph
{
    public enum ElementType
    {
        None,
        Integer,
        Float,
        Color,
    }

    public class Range
    {
        public Range(bool clamp, float low, float high)
        {
            this.Clamp = clamp;
            this.Low = low;
            this.High = high;
        }

        public float Wrap(float input)
        {
            if (Clamp)
            {
                input = input < Low ? Low : input;
                double upperLimit = High - 0.001;
                input = (float)(upperLimit < input ? upperLimit : input);
            }
            else
            {
                float length = High - Low;
                double cycles = (input - Low) / length;
                input = (float)(global::System.Math.Abs(cycles - global::System.Math.Floor(cycles)) * length);
            }
            return input;
        }

        public float Normalize(float input)
        {
            return (input - Low) / (High - Low);
        }

        public bool Clamp;
        public float Low;
        public float High;
    }

    public struct Point
    {
        public float Input;

        private uint _bits;

        public float Value
        {
            readonly get => global::System.BitConverter.UInt32BitsToSingle(_bits);
            set => _bits = global::System.BitConverter.SingleToUInt32Bits(value);
        }

        public uint Packed
        {
            readonly get => _bits;
            set => _bits = value;
        }
    }

    public class CurveData
    {
        public Graph.ElementType Type;
        public uint Count;
        public Graph.Point[]? Points;

        public Graph.Point[] RequiredPoints => Points ?? throw new global::System.InvalidOperationException("The curve has no points.");
    }

    public abstract string GetName();

    public abstract void SetCurve(Graph.CurveData curve);

    public abstract float GetValue(float input, Graph.Range? range);

    public abstract uint GetPacked(float input, Graph.Range? range);

    public abstract void AddRef();

    public abstract void Release();
}
