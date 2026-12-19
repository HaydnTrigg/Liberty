using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class ExhaustNozzleInfo
{
    public ushort SubObjectId;
    public EngineInstance? Hardpoint;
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
