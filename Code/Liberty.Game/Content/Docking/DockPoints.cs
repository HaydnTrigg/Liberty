using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Docking;

public static class DockPoints
{
    public static VectorSet<uint> GetClassSet(NpcDirectives ship)
    {
        return new VectorSet<uint>(ship.Members);
    }

    public static bool IsInDockRange(SystemId system, ObjectId ship, ObjectId target, int index)
    {
        SpaceObjects.TerminalInfo terminal = new();
        if (!SpaceObjects.GetTerminalInfo(target, index, terminal))
        {
            return false;
        }

        Vector point = default;
        Matrix3 orientation = default;
        if (!SpaceObjects.GetHardpoint(target, terminal.Hardpoint, ref point, ref orientation))
        {
            return false;
        }

        if (SystemInfo.Require(system).FindShip(ship) == null)
        {
            return false;
        }

        Vector position = default;
        if (!SpaceObjects.GetLocation(ship, ref position))
        {
            return false;
        }

        switch (terminal.Type)
        {
            case TerminalType.Berth:
            case TerminalType.MoorSmall:
            case TerminalType.MoorMedium:
            case TerminalType.MoorLarge:
                return (position - point).MagnitudeSquared() < 200.0f * 200.0f;

            case TerminalType.Jump:
                return (position - point).MagnitudeSquared() < 2500.0f * 2500.0f;

            case TerminalType.Airlock:
                return (position - point).MagnitudeSquared() < 500.0f * 500.0f;

            case TerminalType.Ring:
            {
                bool overLandingPad = global::System.MathF.Abs(point.X - position.X) < 10.0 && global::System.MathF.Abs(point.Z - position.Z) < 10.0;
                if (overLandingPad)
                {
                    return true;
                }

                Transform bay = new(orientation, point);
                Vector farEnd = bay.RotateTranslate(new Vector(0.0f, 0.0f, -5000.0f));
                bool onApproachLine = global::System.MathF.Abs(5000.0f - ((position - farEnd).Magnitude() + (position - point).Magnitude())) < 25.0;
                if (onApproachLine)
                {
                    return true;
                }

                float radius = 0.0f;
                Vector center = default;
                SpaceObjects.GetRadius(target, ref radius, ref center);
                return (position - point).Magnitude() < radius * 1.85f;
            }

            default:
                return false;
        }
    }

    public static DockHostResponse PickDockPoint(VectorSet<uint> classes, ObjectId target, Vector? position, ref int index)
    {
        bool pointExists = false;
        bool usablePointExists = false;
        List<int> freePoints = new();
        SpaceObjects.TerminalInfo terminal = new();

        if (index == -1)
        {
            for (int terminalIndex = 0; SpaceObjects.GetTerminalInfo(target, terminalIndex, terminal); terminalIndex++)
            {
                pointExists = true;
                if (CanUseDockPoint(classes, terminal.Type))
                {
                    usablePointExists = true;
                    if (!IsDockPointReserved(target, terminalIndex))
                    {
                        freePoints.Add(terminalIndex);
                    }
                }
            }
        }
        else if (SpaceObjects.GetTerminalInfo(target, index, terminal))
        {
            pointExists = true;
            if (CanUseDockPoint(classes, terminal.Type))
            {
                usablePointExists = true;
                if (!IsDockPointReserved(target, index))
                {
                    freePoints.Add(index);
                }
            }
        }

        DockHostResponse result = pointExists ? DockHostResponse.DockDenied : DockHostResponse.Dock;
        if (usablePointExists)
        {
            if (freePoints.Count == 0)
            {
                result = DockHostResponse.DockInUse;
            }
            else
            {
                result = DockHostResponse.ProceedDock;
                if (index != -1 || position is not Vector from)
                {
                    index = freePoints[GameRandom.ElementIndex(freePoints)];
                }
                else
                {
                    int nearest = -1;
                    float nearestDistance = float.MaxValue;
                    foreach (int pointIndex in freePoints)
                    {
                        Vector point = default;
                        SpaceObjects.GetTerminalInfo(target, pointIndex, terminal);
                        SpaceObjects.GetHardpoint(target, terminal.Hardpoint, ref point);
                        point = point - from;
                        float distance = point.MagnitudeSquared();
                        if (distance < nearestDistance)
                        {
                            nearest = pointIndex;
                            nearestDistance = distance;
                        }
                    }
                    index = nearest;
                }
            }
        }

        if (result != DockHostResponse.ProceedDock)
        {
            index = -1;
        }
        return result;
    }

    public static DockHostResponse CheckDock(VectorSet<uint> classes, int reputation, ObjectId ship, Vector? position, ObjectId target, ref int index)
    {
        ContentPlayer? player = ContentPlayer.FindByShip(ship);
        bool mayDock = true;
        if (player != null)
        {
            mayDock = player.MayDock(target);
        }

        if (GateLocks.IsDockLocked(ship, target) || (player != null && !mayDock))
        {
            if (player != null)
            {
                if (player.GetMission() != 0 && !mayDock)
                {
                    Player.SendNeuralNetMessage(player.Client, GameApi.GetNicknameId("dock_disallowed"));
                }
                else
                {
                    Player.SendNeuralNetMessage(player.Client, GameApi.GetNicknameId("info_access_denied"));
                }
            }
            index = -1;
            return DockHostResponse.AccessDenied;
        }

        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(target, ref type);
        if (!type.IsGate && !(GetObjectAttitude(target, reputation) > ReputationScale.Hostile))
        {
            index = -1;
            if (player != null)
            {
                Player.SendNeuralNetMessage(player.Client, GameApi.GetNicknameId("nnv_dock_denied_destination_hostile"));
            }
            return DockHostResponse.Hostile;
        }

        GateLocks.StopLockedFollowers(ship, target);
        DockHostResponse result = PickDockPoint(classes, target, position, ref index);
        if (result == DockHostResponse.ProceedDock)
        {
            SpaceObjects.TerminalInfo terminal = new();
            SpaceObjects.GetTerminalInfo(target, index, terminal);

            Vector velocity = default;
            Vector angularVelocity = default;
            if (SpaceObjects.GetMotion(target, ref velocity, ref angularVelocity) &&
                (velocity.Magnitude() > 0.01 || angularVelocity.Magnitude() > 0.01))
            {
                result = DockHostResponse.DockInUse;
            }
        }
        return result;
    }

    public static bool IsDockedAtFactionBase(ReputationGroupId faction, ObjectId objectId)
    {
        BaseId @base = BaseId.None;
        SpaceObjects.GetDockingTarget(objectId, ref @base);
        if (@base == BaseId.None)
        {
            return false;
        }
        BaseInfo? info = BaseInfo.Find(@base);
        return info != null && info.FindFaction(faction) != null;
    }

    public static bool BaseHasFaction(int reputation, BaseId @base)
    {
        ReputationGroupId faction = default;
        Reputations.GetAffiliation(reputation, ref faction);
        BaseInfo? info = BaseInfo.Find(@base);
        return info != null && info.FindFaction(faction) != null;
    }

    public static bool CanDockWith(VectorSet<uint> classes, ReputationGroupId affiliation, ObjectId ship, ObjectId objectId)
    {
        if (GateLocks.IsDockLocked(ship, objectId))
        {
            return false;
        }

        return GetObjectReputation(objectId, affiliation) > ReputationScale.Hostile && HasDockPointFor(classes, objectId);
    }

    public static TerminalType GetDockType(ObjectId objectId, VectorSet<uint> classes)
    {
        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(objectId, ref type);
        if (type is ObjectType.JumpGate or ObjectType.JumpHole)
        {
            return TerminalType.Jump;
        }
        if (type == ObjectType.AirlockGate)
        {
            return TerminalType.Airlock;
        }
        if (type == ObjectType.DockingRing)
        {
            return classes.Contains(ShipClasses.CanUseBerths) ? TerminalType.Ring : TerminalType.None;
        }
        if (classes.Contains(ShipClasses.CanUseBerths))
        {
            return TerminalType.Berth;
        }
        if (classes.Contains(ShipClasses.CanUseSmallMoors))
        {
            return TerminalType.MoorSmall;
        }
        if (classes.Contains(ShipClasses.CanUseMediumMoors))
        {
            return TerminalType.MoorMedium;
        }
        return classes.Contains(ShipClasses.CanUseLargeMoors) ? TerminalType.MoorLarge : TerminalType.None;
    }

    internal static bool CanUseDockPoint(VectorSet<uint> classes, TerminalType type)
    {
        switch (type)
        {
            case TerminalType.Berth:
            case TerminalType.Unnamed:
            case TerminalType.Ring:
                return classes.Contains(ShipClasses.CanUseBerths);
            case TerminalType.MoorSmall:
                return classes.Contains(ShipClasses.CanUseSmallMoors);
            case TerminalType.MoorMedium:
                return classes.Contains(ShipClasses.CanUseMediumMoors);
            case TerminalType.MoorLarge:
                return classes.Contains(ShipClasses.CanUseLargeMoors);
            case TerminalType.Jump:
            case TerminalType.Airlock:
                return true;
            default:
                return false;
        }
    }

    internal static bool HasDockPointFor(VectorSet<uint> classes, ObjectId objectId)
    {
        SpaceObjects.TerminalInfo terminal = new();
        for (int pointIndex = 0; SpaceObjects.GetTerminalInfo(objectId, pointIndex, terminal); pointIndex++)
        {
            if (CanUseDockPoint(classes, terminal.Type))
            {
                return true;
            }
        }
        return false;
    }

    internal static bool IsDockPointReserved(ObjectId target, int index)
    {
        foreach (DockReservation reservation in ContentModule.Current._dockRequests)
        {
            if (reservation.DockPointIndex == index && reservation.Target == target)
            {
                return true;
            }
        }
        return false;
    }

    internal static float GetObjectAttitude(ObjectId objectId, int reputation)
    {
        float attitude = 1.0f;
        if (reputation != -1)
        {
            int objectReputation = 0;
            SpaceObjects.GetReputation(objectId, ref objectReputation);
            Reputations.GetAttitude(objectReputation, reputation, ref attitude);
        }
        return attitude;
    }

    internal static float GetObjectReputation(ObjectId objectId, ReputationGroupId affiliation)
    {
        float reputation = 1.0f;
        if (affiliation != ReputationGroupId.None)
        {
            int objectReputation = 0;
            ReputationGroupId faction = default;
            SpaceObjects.GetReputation(objectId, ref objectReputation);
            Reputations.GetAffiliation(objectReputation, ref faction);
            if (faction != ReputationGroupId.None)
            {
                Reputations.GetReputation(faction, affiliation, ref reputation);
            }
        }
        return reputation;
    }
}
