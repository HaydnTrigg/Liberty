
namespace Liberty.Game.Content;
using static Liberty.Game.Content.DockPoints_cpp;

public static partial class Globals
{
    public static bool IsInDockRange(uint system, uint ship, uint target, int index)
    {
        Pub.SpaceObj.TerminalInfo terminal = new();
        if (Pub.SpaceObj.GetTerminalInfo(target, index, terminal) != 0)
        {
            return false;
        }

        Vector point = default;
        Matrix3 orientation = default;
        if (Pub.SpaceObj.GetHardpoint(target, terminal.hardpoint, ref point, ref orientation) != 0)
        {
            return false;
        }

        if (GetSystemInfo(system).find_ship(ship) == null)
        {
            return false;
        }

        Vector position = default;
        Matrix3 ship_orientation = default;
        if (Pub.SpaceObj.GetLocation(ship, ref position, ref ship_orientation) != 0)
        {
            return false;
        }

        switch (terminal.type)
        {
            case (int)TERMINAL_BERTH:
            case (int)TERMINAL_MOOR_SMALL:
            case (int)TERMINAL_MOOR_MEDIUM:
            case (int)TERMINAL_MOOR_LARGE:
                return (position - point).MagnitudeSquared() < 200.0f * 200.0f;

            case (int)TERMINAL_JUMP:
                return (position - point).MagnitudeSquared() < 2500.0f * 2500.0f;

            case (int)TERMINAL_AIRLOCK:
                return (position - point).MagnitudeSquared() < 500.0f * 500.0f;

            case (int)TERMINAL_RING:
            {
                if (global::System.MathF.Abs(point.X - position.X) < 10.0 && global::System.MathF.Abs(point.Z - position.Z) < 10.0)
                {
                    return true;
                }

                Transform bay = new(orientation, point);
                Vector far_end = bay.RotateTranslate(new Vector(0.0f, 0.0f, -5000.0f));
                if (global::System.MathF.Abs(5000.0f - ((position - far_end).Magnitude() + (position - point).Magnitude())) < 25.0)
                {
                    return true;
                }

                float radius = 0.0f;
                Vector center = default;
                Pub.SpaceObj.GetRadius(target, ref radius, ref center);
                return (position - point).Magnitude() < radius * 1.85f;
            }

            default:
                return false;
        }
    }

    public static int PickDockPoint(VectorSet<uint> classes, uint target, in Vector position, ref int index)
    {
        bool found = false;
        bool usable = false;
        StdList<int> free = new();
        Pub.SpaceObj.TerminalInfo terminal = new();

        if (index == -1)
        {
            for (int i = 0; Pub.SpaceObj.GetTerminalInfo(target, i, terminal) == 0; i++)
            {
                found = true;
                if (CanUseDockPoint(classes, terminal.type))
                {
                    usable = true;
                    if (!IsDockPointReserved(target, i))
                    {
                        free.push_back(i);
                    }
                }
            }
        }
        else if (Pub.SpaceObj.GetTerminalInfo(target, index, terminal) == 0)
        {
            found = true;
            if (CanUseDockPoint(classes, terminal.type))
            {
                usable = true;
                if (!IsDockPointReserved(target, index))
                {
                    free.push_back(index);
                }
            }
        }

        int result = found ? (int)DOCK_DENIED : (int)DOCK;
        if (usable)
        {
            if (free.empty())
            {
                result = (int)DOCK_IN_USE;
            }
            else
            {
                result = (int)PROCEED_DOCK;
                if (index != -1 || global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in position))
                {
                    index = RandomElement(ref free).Value;
                }
                else
                {
                    int nearest = -1;
                    float best = float.MaxValue;
                    foreach (int point_index in free)
                    {
                        Vector point = default;
                        Pub.SpaceObj.GetTerminalInfo(target, point_index, terminal);
                        Pub.SpaceObj.GetHardpoint(target, terminal.hardpoint, ref point, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Matrix3>());
                        point = point - position;
                        float distance = point.MagnitudeSquared();
                        if (distance < best)
                        {
                            nearest = point_index;
                            best = distance;
                        }
                    }
                    index = nearest;
                }
            }
        }

        if (result != (int)PROCEED_DOCK)
        {
            index = -1;
        }
        return result;
    }

    public static int CheckDock(VectorSet<uint> classes, int rep, uint ship, in Vector position, uint target, ref int index)
    {
        MPlayer? player = FindPlayerByShip(ship);
        bool may_dock = true;
        if (player != null)
        {
            may_dock = player.may_dock(target);
        }

        if (IsDockLocked(ship, target) || (player != null && !may_dock))
        {
            if (player != null)
            {
                if (player.get_mission() != 0 && !may_dock)
                {
                    Pub.Player.SendNNMessage(player.client, Pub.GetNicknameId("dock_disallowed"));
                }
                else
                {
                    Pub.Player.SendNNMessage(player.client, Pub.GetNicknameId("info_access_denied"));
                }
            }
            index = -1;
            return (int)ACCESS_DENIED;
        }

        uint type = 0;
        Pub.SpaceObj.GetType(target, ref type);
        if ((type & OBJ_GATES) == 0 && !(GetObjectAttitude(target, rep) > REP_HOSTILE))
        {
            index = -1;
            if (player != null)
            {
                Pub.Player.SendNNMessage(player.client, Pub.GetNicknameId("nnv_dock_denied_destination_hostile"));
            }
            return (int)DOCK_HOSTILE;
        }

        StopLockedFollowers(ship, target);
        int result = PickDockPoint(classes, target, in position, ref index);
        if (result == (int)PROCEED_DOCK)
        {
            Pub.SpaceObj.TerminalInfo terminal = new();
            Pub.SpaceObj.GetTerminalInfo(target, index, terminal);

            Vector velocity = default;
            Vector angular = default;
            if (Pub.SpaceObj.GetMotion(target, ref velocity, ref angular) == 0 &&
                (velocity.Magnitude() > 0.01 || angular.Magnitude() > 0.01))
            {
                result = (int)DOCK_IN_USE;
            }
        }
        return result;
    }

    public static bool IsDockedAtFactionBase(uint faction, uint @object)
    {
        uint @base = 0;
        Pub.SpaceObj.GetDockingTarget(@object, ref @base);
        if (@base == 0)
        {
            return false;
        }
        BaseInfo? info = FindBaseInfo(@base);
        return info != null && info.find_faction(faction) != null;
    }

    public static bool BaseHasFaction(int rep, uint @base)
    {
        uint faction = 0;
        Pub.Reputation.GetAffiliation(rep, ref faction);
        BaseInfo? info = FindBaseInfo(@base);
        return info != null && info.find_faction(faction) != null;
    }

    public static bool CanDockWith(VectorSet<uint> classes, int rep, uint affiliation, uint ship, uint @object)
    {
        if (IsDockLocked(ship, @object))
        {
            return false;
        }

        float attitude = rep != -1 ? GetObjectAttitude(@object, rep) : GetObjectReputation(@object, affiliation);
        return attitude > REP_HOSTILE && HasDockPointFor(classes, @object);
    }

    public static int GetDockType(uint @object, VectorSet<uint> classes)
    {
        uint type = 0;
        Pub.SpaceObj.GetType(@object, ref type);
        if ((type & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE)) != 0)
        {
            return (int)TERMINAL_JUMP;
        }
        if ((type & OBJ_AIRLOCK_GATE) != 0)
        {
            return (int)TERMINAL_AIRLOCK;
        }
        if ((type & OBJ_DOCKING_RING) != 0)
        {
            return classes.contains(SHIPCLASS_CAN_USE_BERTHS) ? (int)TERMINAL_RING : (int)TERMINAL_NONE;
        }
        if (classes.contains(SHIPCLASS_CAN_USE_BERTHS))
        {
            return (int)TERMINAL_BERTH;
        }
        if (classes.contains(SHIPCLASS_CAN_USE_SMALL_MOORS))
        {
            return (int)TERMINAL_MOOR_SMALL;
        }
        if (classes.contains(SHIPCLASS_CAN_USE_MEDIUM_MOORS))
        {
            return (int)TERMINAL_MOOR_MEDIUM;
        }
        return classes.contains(SHIPCLASS_CAN_USE_LARGE_MOORS) ? (int)TERMINAL_MOOR_LARGE : (int)TERMINAL_NONE;
    }
}

internal static partial class DockPoints_cpp
{
    internal static bool CanUseDockPoint(VectorSet<uint> classes, int type)
    {
        switch (type)
        {
            case (int)TERMINAL_BERTH:
            case (int)TERMINAL_UNNAMED_2:
            case (int)TERMINAL_RING:
                return classes.contains(SHIPCLASS_CAN_USE_BERTHS);
            case (int)TERMINAL_MOOR_SMALL:
                return classes.contains(SHIPCLASS_CAN_USE_SMALL_MOORS);
            case (int)TERMINAL_MOOR_MEDIUM:
                return classes.contains(SHIPCLASS_CAN_USE_MEDIUM_MOORS);
            case (int)TERMINAL_MOOR_LARGE:
                return classes.contains(SHIPCLASS_CAN_USE_LARGE_MOORS);
            case (int)TERMINAL_JUMP:
            case (int)TERMINAL_AIRLOCK:
                return true;
            default:
                return false;
        }
    }

    internal static bool HasDockPointFor(VectorSet<uint> classes, uint @object)
    {
        Pub.SpaceObj.TerminalInfo terminal = new();
        for (int i = 0; Pub.SpaceObj.GetTerminalInfo(@object, i, terminal) == 0; i++)
        {
            if (CanUseDockPoint(classes, terminal.type))
            {
                return true;
            }
        }
        return false;
    }

    internal static bool IsDockPointReserved(uint target, int index)
    {
        foreach (DockReservation reservation in SpaceSupport.dock_requests)
        {
            if (reservation.index == index && reservation.target == target)
            {
                return true;
            }
        }
        return false;
    }

    internal static float GetObjectAttitude(uint @object, int rep)
    {
        float attitude = 1.0f;
        if (rep != -1)
        {
            int object_rep = 0;
            Pub.SpaceObj.GetRep(@object, ref object_rep);
            Pub.Reputation.GetAttitude(object_rep, rep, ref attitude);
        }
        return attitude;
    }

    internal static float GetObjectReputation(uint @object, uint affiliation)
    {
        float reputation = 1.0f;
        if (affiliation != unchecked((uint)-1))
        {
            int object_rep = 0;
            uint faction = 0;
            Pub.SpaceObj.GetRep(@object, ref object_rep);
            Pub.Reputation.GetAffiliation(object_rep, ref faction);
            if (faction != unchecked((uint)-1))
            {
                Pub.Reputation.GetReputation(faction, affiliation, ref reputation);
            }
        }
        return reputation;
    }
}
