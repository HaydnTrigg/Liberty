global using static Liberty.Game.Common.TractorFailureCode;

namespace Liberty.Game.Common;

public enum TractorFailureCode
{
    TRACTOR_OK = 0,
    TRACTOR_NO_TARGET = 1,
    TRACTOR_OUT_OF_RANGE = 2,
    TRACTOR_NO_CARGO_ROOM = 3,
    TRACTOR_NO_BATTERY_ROOM = 4,
    TRACTOR_NO_REPAIR_KIT_ROOM = 5,
    TRACTOR_NO_AMMO_ROOM = 6,
}

public partial class TractorArm
{
    public enum Mode
    {
        MODE_OFF = 0,
        MODE_REACHING = 1,
        MODE_HOLDING = 2,
    }

    public TractorFailureCode GetErrorCode()
    {
        return errorCode;
    }

    public bool IsOn()
    {
        return (int)mode != 0;
    }

    public CLoot? GetTarget()
    {
        return target.get();
    }

    protected const float ACQUIRE_DELAY = 1.0f;
    protected const float GRAB_TOLERANCE_SQUARED = 1.0f;
    public CETractor? tractor;
    public TractorArm.Mode mode;
    public Watcher<CLoot> target = new();
    public Vector reach;
    public float holdTime;
    public TractorFailureCode errorCode;
}
