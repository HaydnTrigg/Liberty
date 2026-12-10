
namespace Liberty.Game.Common;

public partial class ProjLaunchInfo
{
    public ProjLaunchInfo()
    {
        position = new Vector(0.0f, 0.0f, 0.0f);
        velocity = new Vector(0.0f, 0.0f, 0.0f);
        target = null;
        targetSubObj = SUBOBJ_ID_NONE;
    }

    public Vector position;
    public Matrix3 orientation;
    public Vector velocity;
    public CSimple? target;
    public ushort targetSubObj;
}
