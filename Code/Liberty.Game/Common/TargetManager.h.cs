
namespace Liberty.Game.Common;

public partial class TargetManager : IObjInspect.SubtargetEnumerator
{
    public PilotState? state;
    public int mode;
    public float threat;
    public int forcedTargetCount;
    public uint[] forcedTargets = new uint[8];
    public Vector combat_position;
    public bool drifting;
    public float drift_time;
    public AttackWeapons weapons;
}
