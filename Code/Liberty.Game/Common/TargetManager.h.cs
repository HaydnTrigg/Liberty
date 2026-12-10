
namespace Liberty.Game.Common;

public partial class TargetManager : IObjInspect.SubtargetEnumerator
{
    public partial struct ScanCounts
    {
        public ScanCounts()
        {
            clear();
        }

        public void clear()
        {
            hostile = 0;
            enemies = 0;
            candidates = 0;
            target_is_player = false;
            player_attackers = 0;
            player_crowded = false;
            player_dropped = false;
        }

        public int hostile;
        public int enemies;
        public int candidates;
        public bool target_is_player;
        public int player_attackers;
        public bool player_crowded;
        public bool player_dropped;
    }

    public PilotState? state;
    public int mode;
    public float threat;
    public float subtarget_distance;
    public ushort subtarget;
    public int forcedTargetCount;
    public uint[] forcedTargets = new uint[8];
    public Vector combat_position;
    public bool drifting;
    public float drift_time;
    public uint weapons;
    public TargetManager.ScanCounts counts = new();
}
