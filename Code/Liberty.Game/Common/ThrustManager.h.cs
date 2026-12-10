
namespace Liberty.Game.Common;

public partial class ThrustManager
{
    public ThrustManager()
    {
        state = null;
    }

    public PilotState? state;
    public float max_throttle;
    public Vector axis_throttle;
    public bool cruise_on;
    public bool cruise_allowed;
    public bool engine_on;
    public bool auto_level;
    public bool auto_avoidance;
    public byte[] unknown19 = new byte[3];
}
