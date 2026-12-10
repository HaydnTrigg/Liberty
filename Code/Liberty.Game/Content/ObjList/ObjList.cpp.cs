
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ObjList_cpp;

public partial class NpcDirective
{
    public virtual void dump(CFile? stream)
    {
        if (name.Length != 0)
        {
            CFile.fprintf(stream!, "%s\n", name);
        }
    }
}

public static partial class Globals
{
    public static bool CreateDirective(int type, ref object? directive)
    {
        NpcDirective? result = null;

        switch (type)
        {
            case NPC_DIRECTIVE_AVOIDANCE:
                result = new NpcAvoidanceDirective();
                break;
            case NPC_DIRECTIVE_DELAY:
                result = new NpcDelayDirective();
                break;
            case NPC_DIRECTIVE_IDLE:
                result = new NpcIdleDirective();
                break;
            case NPC_DIRECTIVE_GOTO_SHIP:
                result = new NpcGotoShipDirective();
                break;
            case NPC_DIRECTIVE_GOTO_SPLINE:
                result = new NpcGotoSplineDirective();
                break;
            case NPC_DIRECTIVE_GOTO_VEC:
                result = new NpcGotoVecDirective();
                break;
            case NPC_DIRECTIVE_TRAIL:
                result = new NpcTrailDirective();
                break;
            case NPC_DIRECTIVE_FOLLOW:
                result = new NpcFollowObjectDirective();
                break;
            case NPC_DIRECTIVE_GUIDE:
                result = new NpcGuideDirective();
                break;
            case NPC_DIRECTIVE_GUIDE_SHIP:
                result = new NpcGuideShipDirective();
                break;
            case NPC_DIRECTIVE_FACE:
                result = new NpcFaceDirective();
                break;
            case NPC_DIRECTIVE_SET_LIFE_TIME:
                result = new NpcSetLifeTimeDirective();
                break;
            case NPC_DIRECTIVE_SET_PRIORITY:
                result = new NpcSetPriorityDirective();
                break;
            case NPC_DIRECTIVE_STAY_IN_RANGE:
                result = new NpcStayInRangeDirective();
                break;
            case NPC_DIRECTIVE_STAY_OUT_OF_RANGE:
                result = new NpcStayOutOfRangeDirective();
                break;
            case NPC_DIRECTIVE_MAKE_NEW_FORMATION:
                result = new NpcMakeNewFormationDirective();
                break;
            case NPC_DIRECTIVE_FOLLOW_PLAYER:
                result = new NpcFollowPlayerDirective();
                break;
            case NPC_DIRECTIVE_BREAK_FORMATION:
                result = new NpcBreakFormationDirective();
                break;
            case NPC_DIRECTIVE_CANCEL_OBJECTIVE:
                result = new NpcCancelObjectiveDirective();
                break;
            case NPC_DIRECTIVE_DOCK:
                result = new NpcDockDirective();
                break;
            case NPC_DIRECTIVE_INSTANT_TRADELANE:
                result = new NpcInstantTradelaneDirective();
                break;
            case NPC_DIRECTIVE_LAUNCH:
                result = new NpcLaunchDirective();
                break;
            case NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER:
                result = new NpcWaitForPlayerManeuverDirective();
                break;
            case NPC_DIRECTIVE_TRACTOR_BEAM:
                result = new NpcTractorBeamDirective();
                break;
        }

        directive = result;
        return result != null;
    }

    public static void ReadObjList(INI_Reader ini, RefList list, ref ID_String nickname)
    {
        nickname.id = CreateID("");

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
                continue;
            }

            foreach (DirectiveKey key in DIRECTIVE_KEYS)
            {
                if (ini.is_value(key.key))
                {
                    using ComPtr<NpcDirective> directive = new();
                    ref NpcDirective? slot = ref directive.Out();
                    object? made = slot;
                    CreateDirective(key.type, ref made);
                    slot = (NpcDirective?)made;
                    directive.ptr!.set_name(ini);
                    directive.ptr.read(ini);
                    list.add(directive.ptr);
                    break;
                }
            }
        }
    }
}

internal static partial class ObjList_cpp
{
    public partial class DirectiveKey
    {
        public string? key;
        public int type;
    }

    internal static readonly DirectiveKey[] DIRECTIVE_KEYS =
    [
        new() { key = "Avoidance", type = NPC_DIRECTIVE_AVOIDANCE },
        new() { key = "BreakFormation", type = NPC_DIRECTIVE_BREAK_FORMATION },
        new() { key = "CancelObjective", type = NPC_DIRECTIVE_CANCEL_OBJECTIVE },
        new() { key = "Delay", type = NPC_DIRECTIVE_DELAY },
        new() { key = "Idle", type = NPC_DIRECTIVE_IDLE },
        new() { key = "Dock", type = NPC_DIRECTIVE_DOCK },
        new() { key = "InstantTradelane", type = NPC_DIRECTIVE_INSTANT_TRADELANE },
        new() { key = "Follow", type = NPC_DIRECTIVE_FOLLOW },
        new() { key = "Guide", type = NPC_DIRECTIVE_GUIDE },
        new() { key = "GuideShip", type = NPC_DIRECTIVE_GUIDE_SHIP },
        new() { key = "GotoShip", type = NPC_DIRECTIVE_GOTO_SHIP },
        new() { key = "GotoSpline", type = NPC_DIRECTIVE_GOTO_SPLINE },
        new() { key = "GotoVec", type = NPC_DIRECTIVE_GOTO_VEC },
        new() { key = "Face", type = NPC_DIRECTIVE_FACE },
        new() { key = "Launch", type = NPC_DIRECTIVE_LAUNCH },
        new() { key = "MakeNewFormation", type = NPC_DIRECTIVE_MAKE_NEW_FORMATION },
        new() { key = "FollowPlayer", type = NPC_DIRECTIVE_FOLLOW_PLAYER },
        new() { key = "SetPriority", type = NPC_DIRECTIVE_SET_PRIORITY },
        new() { key = "SetLifeTime", type = NPC_DIRECTIVE_SET_LIFE_TIME },
        new() { key = "StayInRange", type = NPC_DIRECTIVE_STAY_IN_RANGE },
        new() { key = "StayOutOfRange", type = NPC_DIRECTIVE_STAY_OUT_OF_RANGE },
        new() { key = "Trail", type = NPC_DIRECTIVE_TRAIL },
        new() { key = "WaitForPlayerManeuver", type = NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER },
    ];
}
