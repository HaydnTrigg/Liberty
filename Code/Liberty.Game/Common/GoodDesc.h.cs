
namespace Liberty.Game.Common;

public partial class GoodDesc : IClone<GoodDesc>
{
    public GoodDesc()
    {
        id = 0;
        count = -1;
        unknown08 = 1.0f;
        unknown0C = 1.0f;
    }

    public uint id;
    public int count;
    public float unknown08;
    public float unknown0C;

    public GoodDesc Clone()
    {
        GoodDesc copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(GoodDesc other)
    {
        id = other.id;
        count = other.count;
        unknown08 = other.unknown08;
        unknown0C = other.unknown0C;
    }
}
