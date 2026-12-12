namespace Liberty.Game.Common;

public class ExhaustNozzleInfo
{
    public ExhaustNozzleInfo()
    {
    }

    public ushort SubObjectId;
    public int Hardpoint;
    public Matrix3 Orientation;
    public Vector Position;

    public bool GetObjectSpaceFrame(ref Transform offset)
    {
        if (SubObjectId == SubObjectIds.None)
        {
            return false;
        }
        offset.Orientation = Orientation;
        offset.Translation = Position;
        return true;
    }
}
