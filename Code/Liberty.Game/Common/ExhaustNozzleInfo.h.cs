
namespace Liberty.Game.Common;

public partial class ExhaustNozzleInfo : IClone<ExhaustNozzleInfo>
{
    public ExhaustNozzleInfo()
    {
    }

    public ushort subObjID;
    public int number;
    public int hardpoint;
    public Matrix3 orientation;
    public Vector position;

    public ExhaustNozzleInfo Clone()
    {
        ExhaustNozzleInfo copy = new ExhaustNozzleInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ExhaustNozzleInfo other)
    {
        subObjID = other.subObjID;
        number = other.number;
        hardpoint = other.hardpoint;
        orientation = other.orientation;
        position = other.position;
    }
}
