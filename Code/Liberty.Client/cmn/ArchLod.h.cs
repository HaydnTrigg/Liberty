
namespace Liberty.Client;

public partial class LodRanges : IClone<LodRanges>
{
    public LodRanges()
    {
        crc = 0;
        minSpecLod = 1;
        next = null;
        foreach (ref float range in new global::System.Span<float>(ranges))
        {
            range = -1.0f;
        }
    }

    public float[] ranges = new float[9];
    public uint crc;
    public int minSpecLod;
    public LodRanges? next;

    public LodRanges Clone()
    {
        LodRanges copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(LodRanges other)
    {
        global::System.Array.Copy(other.ranges, ranges, ranges.Length);
        crc = other.crc;
        minSpecLod = other.minSpecLod;
        next = other.next;
    }
}

public static partial class Globals
{
    public const int MAX_LODS = 8;
}
