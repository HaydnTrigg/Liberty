global using static Liberty.Game.Content.GcsInternal_h;

namespace Liberty.Game.Content;

public partial class GcsDockRequest : GcsLine
{
}

public partial class GcsDockHostile : GcsLine
{
}

public partial class GcsDockGranted : GcsLine
{
}

public partial class GcsDockStandby : GcsLine
{
}

public partial class GcsDockDenied : GcsLine
{
}

public partial class GcsDockCleared : GcsLine
{
}

public partial class GcsJumpGateOpen : GcsLine
{
}

public partial class GcsJumpGateDelayed : GcsLine
{
}

public partial class GcsJumpGateReady : GcsLine
{
}

public partial class GcsTradeLaneStart : GcsLine
{
}

public partial class GcsTradeLaneStop : GcsLine
{
}

public partial class GcsDockLaunch : GcsLine
{
}

public partial class GcsDockHail : GcsLine
{
}

public partial class GcsDockHailReceived : GcsLine
{
}

public partial class GcsDockHailAnswer : GcsLine
{
}

public partial class GcsDockHailAngry : GcsLine
{
}

public partial class GcsGoingTo : GcsLine
{
}

public partial class GcsPatrolHome : GcsLine
{
}

public partial class GcsPatrolWaypoints : GcsLine
{
}

public partial class GcsTradeCargo : GcsLine
{
}

public partial class GcsTradeHome : GcsLine
{
}

public partial class GcsCombatDeathSympathy : GcsLine
{
}

public partial class GcsCombatTakingLead : GcsLine
{
}

public partial class GcsCombatScream : GcsLine
{
}

public partial class GcsCombatBrag : GcsLine
{
}

public partial class GcsCombatTakingDamage : GcsLine
{
}

public partial class GcsCombatInflictingDamage : GcsLine
{
}

public partial class GcsCombatInsights : GcsLine
{
}

public partial class GcsCombatHasInsights : GcsLine
{
}

public partial class GcsCombatRejoiningForm : GcsLine
{
}

public partial class GcsCombatDisengage : GcsLine
{
}

public partial class GcsCombatAllClear : GcsLine
{
}

public partial class GcsCombatResumeTrade : GcsLine
{
}

public partial class GcsCombatResumePatrol : GcsLine
{
}

public partial class GcsCombatEngaging : GcsLine
{
}

public partial class GcsCombatNoEngaging : GcsLine
{
}

public partial class GcsCombatAskEngage : GcsLine
{
}

public partial class GcsCombatEngage : GcsLine
{
}

public partial class GcsCombatNoEngage : GcsLine
{
}

public partial class GcsCombatEnemySighted : GcsLine
{
}

public partial class GcsCombatAskForHelp : GcsLine
{
}

public partial class GcsCombatComingIn : GcsLine
{
}

public partial class GcsCombatOfferHelp : GcsLine
{
}

public partial class GcsCombatRetreat : GcsLine
{
}

public partial class GcsCombatFlee : GcsLine
{
}

public partial class GcsCombatFriendlyFire : GcsLine
{
}

public partial class GcsCombatDrift : GcsLine
{
}

public partial class GcsAcknowledge : GcsLine
{
}

public partial class GcsStationAllClear : GcsLine
{
}

public partial class GcsStationEngage : GcsLine
{
}

public partial class GcsTradeRumor : GcsLine
{
}

public partial class GcsTalkCargo : GcsLine
{
}

public partial class GcsTradeSimple : GcsLine
{
}

public partial class GcsAskStatus : GcsLine
{
}

public partial class GcsSayStatus : GcsLine
{
}

public partial class GcsPatrolRumor : GcsLine
{
}

public partial class GcsFidgetPatrol : GcsLine
{
}

public partial class GcsWaypointQuery : GcsLine
{
}

public partial class GcsWaypointAnswer : GcsLine
{
}

public partial class GcsHailBlowoff : GcsLine
{
}

public partial class GcsHailCombatBlowoff : GcsLine
{
}

public partial class GcsThisIs : GcsLine
{
}

public partial class GcsScanAnnounce : GcsLine
{
}

public partial class GcsScanNothingFound : GcsLine
{
}

public partial class GcsScanOrderDrop : GcsLine
{
}

public partial class GcsScanRefuse : GcsLine
{
}

public partial class GcsScanComply : GcsLine
{
}

public partial class GcsScanAngry : GcsLine
{
}

public partial class GcsScanHappy : GcsLine
{
}

public partial class GcsScanLootDestroyed : GcsLine
{
}

public partial class GcsStationHailEvent : GcsCommEvent
{
    public GcsStationHailEvent(SystemInfo? system) : base(system)
    {
    }

    public override int get_type()
    {
        return 1;
    }
}

public partial class GcsPlayerHailEvent : GcsEvent
{
    public GcsPlayerHailEvent(SystemInfo? system) : base(system)
    {
        player = null;
        npc = null;
    }

    public override int get_type()
    {
        return 5;
    }

    public MPlayer? player;
    public NpcShip? npc;
}

public partial class GcsCombatEvent : GcsCommEvent
{
    public GcsCombatEvent(SystemInfo? system, int kind) : base(system, 0, 0)
    {
        this.kind = kind;
        health = 0.0f;
        detail = 0;
    }

    public override int get_type()
    {
        return kind;
    }

    public int kind;
    public float health;
    public int detail;
}

public partial class GcsChatterEvent : GcsEvent
{
    public GcsChatterEvent(SystemInfo? system, NpcShip? npc) : base(system)
    {
        this.npc = npc;
        variant = 0;
    }

    public override int get_type()
    {
        return 25;
    }

    public NpcShip? npc;
    public int variant;
}

public partial class GcsDockHailSequence : GcsSequence
{
    public SystemInfo? system;
    public uint sender;
    public uint receiver;
}

public partial class GcsCombatSequence : GcsSequence
{
    public override bool is_valid()
    {
        return system != null;
    }

    public SystemInfo? system;
}

public partial class GcsPlayerHailSequence : GcsSequence
{
    public override bool is_valid()
    {
        return system != null;
    }

    public SystemInfo? system;
    public MPlayer? player;
    public NpcShip? npc;
}

public partial class GcsScanSequence : GcsSequence
{
    public override bool is_valid()
    {
        return system != null;
    }

    public SystemInfo? system;
    public uint scanner;
    public uint target;
}

public partial class GcsDockSequence : GcsSequence
{
    public SystemInfo? system;
    public uint station;
    public uint ship;
    public int number;
    public int dock_type;
    public int response;
    public bool cleared;
}

public partial class GcsTalkSequence : GcsSequence
{
    public override bool is_valid()
    {
        return system != null;
    }

    public SystemInfo? system;
    public NpcShip? npc;
    public int topic;
}

public partial class GcsLaunchSequence : GcsSequence
{
    public override bool is_valid()
    {
        return system != null;
    }

    public SystemInfo? system;
    public uint station;
    public uint ship;
    public int number;
    public int dock_type;
}

public static partial class Globals
{

    public const uint GCS_TEXT_BASE = 19000;

    public static void DrawSingleVariant()
    {
        CRuntime.rand();
    }

    public static bool InGroup(NpcDirectives? npc)
    {
        StdVector<NpcDirectives?> group = new();
        CollectFollowers(group, npc.get_leader_id());
        return group.size() > 1;
    }

    public static bool IsFormationLeader(NpcDirectives? npc)
    {
        return npc.formation_position == 0 || npc.leader == -1;
    }

    public static bool IsTalker(NpcDirectives? npc)
    {
        return npc.get_id() % 5 == 0;
    }
}

public static partial class GcsInternal_h
{
    public const int CALLSIGN_KIND = 0;
    public const int CALLSIGN_DESIGNATION = 1;
    public const int CALLSIGN_WING = 2;
    public const int CALLSIGN_NUMBER = 3;
}
