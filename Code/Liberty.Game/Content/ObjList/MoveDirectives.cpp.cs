
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MoveDirectives_cpp;

public partial class NpcGotoDirective
{
    public void set_target(uint target, float range, float thrust)
    {
        op.gotoType = 0;
        op.target = target;
        op.range = range;
        op.keepMoving = false;
        op.thrust = thrust;
    }

    public void set_target(in Vector position, float range, float thrust, uint pace, bool no_cruise, bool cruise)
    {
        op.gotoType = 1;
        op.position = position;
        op.range = range;
        op.thrust = thrust;
        op.keepMoving = false;
        if (!IsNullID(pace))
        {
            op.paceObject = pace;
        }
        op.noCruise = no_cruise;
        op.forceCruise = cruise;
    }
}

public partial class NpcGotoShipDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (IsNamedObjectMissing(npc, target_name, ref op.target) || IsNamedObjectMissing(npc, pace_name, ref op.paceObject))
        {
            npc!.next_directive();
            return true;
        }

        SetDefaultPriority(op, npc);
        DelayShipEvents(npc);
        return npc!.submit_directive(op);
    }

    public override void read(INI_Reader ini)
    {
        target = 1;
        ReadGotoKind(ini.get_value_string(0), op);

        op.gotoType = 0;
        target_name = ini.get_value_string(1);
        op.range = ini.get_value_float(2);
        op.keepMoving = CRuntime.StrICmp(ini.get_value_string(3), "true") == 0;
        if (!ini.is_value_empty(4))
        {
            op.thrust = (float)ini.get_value_int(4);
        }
        string pace = pace_name;
        ReadGotoPace(ini, 5, ref pace, op, ref target);
        pace_name = pace;
    }
}

public partial class NpcGotoVecDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        return ExecuteGotoPosition(npc, pace_name, op);
    }

    public override void read(INI_Reader ini)
    {
        target = 1;
        ReadGotoKind(ini.get_value_string(0), op);

        op.gotoType = 1;
        op.position.X = (float)ini.get_value_int(1);
        op.position.Y = (float)ini.get_value_int(2);
        op.position.Z = (float)ini.get_value_int(3);
        op.range = (float)ini.get_value_int(4);
        op.keepMoving = ini.get_value_bool(5);
        if (!ini.is_value_empty(6))
        {
            op.thrust = (float)ini.get_value_int(6);
        }
        string pace = pace_name;
        ReadGotoPace(ini, 7, ref pace, op, ref target);
        pace_name = pace;
    }
}

public partial class NpcGotoSplineDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        return ExecuteGotoPosition(npc, pace_name, op);
    }

    public override void read(INI_Reader ini)
    {
        target = 1;
        ReadGotoKind(ini.get_value_string(0), op);

        op.gotoType = 2;
        {
            float z = ini.get_value_float(3);
            float y = ini.get_value_float(2);
            float x = ini.get_value_float(1);
            op.spline.points[2] = new Vector(x, y, z);
        }
        {
            float z = ini.get_value_float(6);
            float y = ini.get_value_float(5);
            float x = ini.get_value_float(4);
            op.spline.points[0] = new Vector(x, y, z);
        }
        {
            float z = ini.get_value_float(9);
            float y = ini.get_value_float(8);
            float x = ini.get_value_float(7);
            op.spline.points[1] = new Vector(x, y, z);
        }
        {
            float z = ini.get_value_float(12);
            float y = ini.get_value_float(11);
            float x = ini.get_value_float(10);
            op.spline.points[3] = new Vector(x, y, z);
        }
        op.range = ini.get_value_float(13);
        op.keepMoving = ini.get_value_bool(14);
        if (!ini.is_value_empty(15))
        {
            op.thrust = (float)ini.get_value_int(15);
        }
        string pace = pace_name;
        ReadGotoPace(ini, 16, ref pace, op, ref target);
        pace_name = pace;
    }
}

public partial class NpcGuideDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (IsNamedObjectMissing(npc, object_name, ref op.gotoOp.paceObject))
        {
            npc!.next_directive();
            return true;
        }

        op.followOp.target = op.gotoOp.paceObject;
        SetDefaultPriority(op, npc);
        DelayShipEvents(npc);
        return npc!.submit_directive(op);
    }

    public void setup(uint guided, in Vector offset, in Vector position, float range, bool no_cruise, bool cruise, bool lead, bool keep_moving)
    {
        op.gotoOp.gotoType = 1;
        op.gotoOp.position = position;
        op.gotoOp.range = range;
        op.gotoOp.keepMoving = keep_moving;
        op.gotoOp.paceObject = guided;
        op.gotoOp.noCruise = no_cruise;
        op.gotoOp.forceCruise = cruise;
        op.gotoOp.paceNearDistance = 200.0f;
        op.gotoOp.paceFarDistance = 500.0f;
        op.followOp.target = guided;
        op.followOp.offset = offset;
        op.lead = lead;
    }

    public override void read(INI_Reader ini)
    {
        report = 1;
        object_name = ini.get_value_string(0);
        op.followOp.offset.X = (float)ini.get_value_int(1);
        op.followOp.offset.Y = (float)ini.get_value_int(2);
        op.followOp.offset.Z = (float)ini.get_value_int(3);
        op.gotoOp.gotoType = 1;
        ReadGotoKind(ini.get_value_string(4), op.gotoOp);

        op.gotoOp.position.X = (float)ini.get_value_int(5);
        op.gotoOp.position.Y = (float)ini.get_value_int(6);
        op.gotoOp.position.Z = (float)ini.get_value_int(7);
        op.gotoOp.range = (float)ini.get_value_int(8);
        op.gotoOp.keepMoving = ini.get_value_bool(9);
        op.gotoOp.thrust = (float)ini.get_value_int(10);
        op.gotoOp.paceNearDistance = (float)ini.get_value_int(11);
        op.gotoOp.paceFarDistance = (float)ini.get_value_int(12);
        ReadGuideOptions(ini, 13, op, ref report);
    }
}

public partial class NpcGuideShipDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        op.gotoOp.paceObject = FindDirectiveObject(npc, guided_name);
        if (IsNullID(op.gotoOp.paceObject) || IsNullID(op.gotoOp.target = FindDirectiveObject(npc, object_name)))
        {
            npc!.next_directive();
            return true;
        }

        op.followOp.target = op.gotoOp.paceObject;
        SetDefaultPriority(op, npc);
        DelayShipEvents(npc);
        return npc!.submit_directive(op);
    }

    public override void read(INI_Reader ini)
    {
        report = 1;
        guided_name = ini.get_value_string(0);
        op.followOp.offset.X = (float)ini.get_value_int(1);
        op.followOp.offset.Y = (float)ini.get_value_int(2);
        op.followOp.offset.Z = (float)ini.get_value_int(3);
        op.gotoOp.gotoType = 0;
        ReadGotoKind(ini.get_value_string(4), op.gotoOp);

        object_name = ini.get_value_string(5);
        op.gotoOp.range = (float)ini.get_value_int(6);
        op.gotoOp.keepMoving = ini.get_value_bool(7);
        op.gotoOp.thrust = (float)ini.get_value_int(8);
        op.gotoOp.paceNearDistance = (float)ini.get_value_int(9);
        op.gotoOp.paceFarDistance = (float)ini.get_value_int(10);
        ReadGuideOptions(ini, 11, op, ref report);
    }
}

public partial class NpcFollowObjectDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (IsNamedObjectMissing(npc, target_name, ref op.target))
        {
            npc!.next_directive();
            return true;
        }

        SetDefaultPriority(op, npc);
        DelayShipEvents(npc);
        return npc!.submit_directive(op);
    }

    public override void read(INI_Reader ini)
    {
        report = 1;
        target_name = ini.get_value_string(0);
        op.distance = (float)ini.get_value_int(1);
        if (op.distance == -1.0f)
        {
            op.distance = DEFAULT_FOLLOW_DISTANCE;
        }

        if (!ini.is_value_empty(2))
        {
            op.offset.X = (float)ini.get_value_int(2);
            op.offset.Y = (float)ini.get_value_int(3);
            op.offset.Z = (float)ini.get_value_int(4);
        }
        if (!ini.is_value_empty(5))
        {
            op.maxRange = (float)ini.get_value_int(5);
        }
    }
}

public partial class NpcTrailDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (IsNamedObjectMissing(npc, target_name, ref op.target))
        {
            npc!.next_directive();
            return true;
        }

        SetDefaultPriority(op, npc);
        return npc!.submit_directive(op);
    }

    public void set_target(uint target, float distance)
    {
        op.target = target;
        op.distance = distance;
    }

    public override void read(INI_Reader ini)
    {
        target_name = ini.get_value_string(0);
        op.distance = (float)ini.get_value_int(1);
    }
}

public partial class NpcFaceDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (op.faceType == 1 && IsNamedObjectMissing(npc, target_name, ref op.target))
        {
            npc!.next_directive();
            return true;
        }

        SetDefaultPriority(op, npc);
        return npc!.submit_directive(op);
    }

    public override void read(INI_Reader ini)
    {
        if (CRuntime.StrICmp(ini.get_value_string(0), "OBJECT") == 0)
        {
            op.faceType = 1;
        }
        else if (CRuntime.StrICmp(ini.get_value_string(0), "POINT") == 0)
        {
            op.faceType = 2;
        }

        if (op.faceType == 1)
        {
            target_name = ini.get_value_string(1);
            if (!ini.is_value_empty(2))
            {
                op.engineKill = ini.get_value_bool(2);
            }
        }
        else if (op.faceType == 2)
        {
            float z = ini.get_value_float(3);
            float y = ini.get_value_float(2);
            float x = ini.get_value_float(1);
            op.position = new Vector(x, y, z);
            if (!ini.is_value_empty(4))
            {
                op.engineKill = ini.get_value_bool(4);
            }
        }
    }
}

public partial class NpcDockDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (IsNamedObjectMissing(npc, pace_name, ref op.paceObject))
        {
            npc!.next_directive();
            return true;
        }

        SetDefaultPriority(op, npc);
        return npc!.submit_directive(op);
    }

    public void set_target(uint target, uint index)
    {
        op.target = target;
        op.directionRing = index;
    }

    public override void read(INI_Reader ini)
    {
        op.target = Pub.GetNicknameId(ini.get_value_string(0));

        if (ini.is_value_empty(1))
        {
            op.directionRing = 0;
            return;
        }

        if (CRuntime.StrICmp(ini.get_value_string(1), "NONE") == 0)
        {
            op.directionRing = 0;
        }
        else
        {
            op.directionRing = Pub.GetNicknameId(ini.get_value_string(1));
        }

        if (!ini.is_value_empty(2))
        {
            pace_name = ini.get_value_string(2);
            op.paceNearDistance = (float)ini.get_value_int(3);
            op.paceFarDistance = (float)ini.get_value_int(4);
        }
    }
}

public partial class NpcInstantTradelaneDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        SetDefaultPriority(op, npc);
        return npc!.submit_directive(op);
    }

    public void set_target(uint target, float position, uint ring)
    {
        op.target = target;
        op.nextRing = ring;
        op.position = position;
    }

    public override void read(INI_Reader ini)
    {
        op.target = Pub.GetNicknameId(ini.get_value_string(0));

        if (!ini.is_value_empty(1))
        {
            op.nextRing = Pub.GetNicknameId(ini.get_value_string(1));
        }
        else
        {
            op.nextRing = 0;
        }
    }
}

public partial class NpcLaunchDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (op.index == -1 || op.target == 0)
        {
            uint index = (uint)op.index;
            bool found = FindDockReservation(npc!.get_id(), ref op.target, ref index, ref op.terminal);
            op.index = (int)index;
            if (!found)
            {
                return false;
            }
        }

        SetDefaultPriority(op, npc);
        SetShipLights(npc!.get_id(), false, false, null);
        return npc.submit_directive(op);
    }

    public void set_target(uint target, int index, uint terminal)
    {
        op.target = target;
        op.index = index;
        op.terminal = terminal;
    }

    public override void read(INI_Reader ini)
    {
        op.target = Pub.GetNicknameId(ini.get_value_string(0));
        op.index = ini.get_value_int(1);

        string? type = ini.get_value_string(2);
        foreach (LaunchType launch in LAUNCH_TYPES)
        {
            if (CRuntime.StrICmp(type, launch.name) == 0)
            {
                op.terminal = launch.type;
                break;
            }
        }
    }
}

public partial class NpcDelayDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        SetDefaultPriority(op, npc);
        return npc!.submit_directive(op);
    }

    public void set_delay(float delay)
    {
        op.time = delay;
    }

    public override void read(INI_Reader ini)
    {
        op.time = ini.get_value_float(0);
    }
}

public partial class NpcIdleDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        SetDefaultPriority(op, npc);
        return npc!.submit_directive(op);
    }
}

public partial class NpcWaitForPlayerManeuverDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        uint player = FindDirectiveObject(npc, PLAYER_NICKNAME);
        if (player == 0)
        {
            return true;
        }

        if (Pub.AI.get_behavior_id(player) == BEHAVIOR_FORMATION)
        {
            PlayerShip? ship = FindPlayerByShip(player)!.get_ship();
            if (ship != null && npc!.leader == ship.leader)
            {
                npc.next_directive();
                return true;
            }
        }

        SetDefaultPriority(op, npc);
        return npc!.submit_directive(op);
    }

    public override void read(INI_Reader ini)
    {
        maneuver = ini.get_value_string(0);
        op.maneuver = maneuver;
    }
}

public partial class NpcTractorBeamDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        return npc!.submit_directive(op);
    }

    public void set_target(uint target, bool unknown10)
    {
        op.target = target;
        op.unknown10 = unknown10;
    }
}

public static partial class Globals
{
    public static void ReadGotoKind(string? kind, Pub.AI.DirectiveGotoOp op)
    {
        if (CRuntime.StrICmp(kind, "goto_no_cruise") == 0)
        {
            op.noCruise = true;
        }
        else if (CRuntime.StrICmp(kind, "goto_cruise") == 0)
        {
            op.forceCruise = true;
        }
    }
}

internal static partial class MoveDirectives_cpp
{
    internal const float DEFAULT_FOLLOW_DISTANCE = 2500.0f;

    public partial class LaunchType
    {
        public string? name;
        public uint type;
    }

    internal static readonly LaunchType[] LAUNCH_TYPES =
    [
        new() { name = "NONE", type = 0 },
        new() { name = "BERTH", type = 1 },
        new() { name = "PAD", type = 2 },
        new() { name = "MOOR_SMALL", type = 3 },
        new() { name = "MOOR_MEDIUM", type = 4 },
        new() { name = "MOOR_LARGE", type = 5 },
        new() { name = "RING", type = 6 },
        new() { name = "JUMP_GATE", type = 7 },
    ];

    internal static void ReadGotoPace(INI_Reader ini, uint first, ref string pace_name, Pub.AI.DirectiveGotoOp op, ref int report)
    {
        if (ini.is_value_empty(first))
        {
            return;
        }

        pace_name = Text.Fit(ini.get_value_string(first), 47);
        op.paceNearDistance = (float)ini.get_value_int(first + 1);
        op.paceFarDistance = (float)ini.get_value_int(first + 2);
        if (!ini.is_value_empty(first + 3))
        {
            op.paceSpeedRatio = ini.get_value_float(first + 3);
        }
        if (!ini.is_value_empty(first + 4))
        {
            report = ini.get_value_int(first + 4);
        }
    }

    internal static void ReadGuideOptions(INI_Reader ini, uint first, Pub.AI.DirectiveGuideOp op, ref int report)
    {
        if (!ini.is_value_empty(first))
        {
            op.lead = ini.get_value_bool(first);
        }
        if (!ini.is_value_empty(first + 1))
        {
            op.unknownAC = ini.get_value_int(first + 1);
        }
        if (!ini.is_value_empty(first + 2))
        {
            op.period = ini.get_value_float(first + 2);
        }
        if (!ini.is_value_empty(first + 3))
        {
            op.maxClosing = ini.get_value_float(first + 3);
        }
        if (!ini.is_value_empty(first + 4))
        {
            op.minClosing = ini.get_value_float(first + 4);
        }
        if (!ini.is_value_empty(first + 5))
        {
            op.maxAngle = ini.get_value_float(first + 5);
        }
        if (!ini.is_value_empty(first + 6))
        {
            report = ini.get_value_int(first + 6);
        }
    }

    internal static bool ExecuteGotoPosition(NpcDirectives? npc, string pace_name, Pub.AI.DirectiveGotoOp op)
    {
        if (IsNamedObjectMissing(npc, pace_name, ref op.paceObject))
        {
            npc!.next_directive();
            return true;
        }

        SetDefaultPriority(op, npc);
        DelayShipEvents(npc);
        return npc!.submit_directive(op);
    }
}
