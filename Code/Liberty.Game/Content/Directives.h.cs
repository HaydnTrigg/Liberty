
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class NpcAvoidanceDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_AVOIDANCE;
    }

    public Pub.AI.SetFlagParams @params = new();
}

public partial class NpcIdleDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_IDLE;
    }

    public Pub.AI.DirectiveIdleOp op = new();
}

public partial class NpcGotoShipDirective : NpcGotoDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_GOTO_SHIP;
    }

    public string target_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public string pace_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcGotoSplineDirective : NpcGotoDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_GOTO_SPLINE;
    }

    public string pace_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcGotoVecDirective : NpcGotoDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_GOTO_VEC;
    }

    public string pace_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcTrailDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_TRAIL;
    }

    public Pub.AI.DirectiveTrailOp op = new();
    public string target_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcFollowObjectDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_FOLLOW;
    }

    public int report = 0;
    public string target_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public Pub.AI.DirectiveFollowOp op = new();
}

public partial class NpcGuideDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_GUIDE;
    }

    public Pub.AI.DirectiveGuideOp op = new();
    public int report = 0;
    public string object_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcGuideShipDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_GUIDE_SHIP;
    }

    public Pub.AI.DirectiveGuideOp op = new();
    public int report = 0;
    public string object_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public string guided_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcFaceDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_FACE;
    }

    public Pub.AI.DirectiveFaceOp op = new();
    public string target_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcSetLifeTimeDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_SET_LIFE_TIME;
    }

    public int life_time;
}

public partial class NpcSetPriorityDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_SET_PRIORITY;
    }

    public Pub.AI.DirectivePriority priority = (Pub.AI.DirectivePriority)0;
}

public partial class NpcStayInRangeDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_STAY_IN_RANGE;
    }

    public Pub.AI.SetZoneBehaviorParams @params = new();
    public string target_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcStayOutOfRangeDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_STAY_OUT_OF_RANGE;
    }

    public Pub.AI.SetZoneBehaviorParams @params = new();
    public string target_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
}

public partial class NpcMakeNewFormationDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_MAKE_NEW_FORMATION;
    }

    public Formation? formation;
    public List<string> members = new();
    public bool add_followers;
}

public partial class NpcFollowPlayerDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_MAKE_NEW_FORMATION;
    }

    public Formation? formation;
    public List<string> members = new();
}

public partial class NpcBreakFormationDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_BREAK_FORMATION;
    }
}

public partial class NpcCancelObjectiveDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_CANCEL_OBJECTIVE;
    }
}

public partial class NpcInstantTradelaneDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_DOCK;
    }

    public Pub.AI.DirectiveInstantTradelaneOp op = new();
}

public partial class NpcLaunchDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_LAUNCH;
    }

    public Pub.AI.DirectiveLaunchOp op = new();
}

public partial class NpcWaitForPlayerManeuverDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER;
    }

    public Pub.AI.DirectiveWaitForPlayerManeuverOp op = new();
    public string maneuver { get; set => field = CutText(value ?? "", MaxShortNameLength); } = "";
}

public partial class NpcTractorBeamDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_TRACTOR_BEAM;
    }

    public Pub.AI.DirectiveTractorBeamOp op = new();
}
