using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Docking;

public static class DockPoints
{
    public const DockHostResponse DockHostile = (DockHostResponse)0;

    public static VectorSet<uint> GetClassSet(NpcDirectives? ship)
    {
        return new VectorSet<uint>(ship!.Members);
    }

    public static bool IsInDockRange(uint system, uint ship, uint target, int index)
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

        if (SystemInfo.Get(system).FindShip(ship) == null)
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
            case (int)TerminalType.Berth:
            case (int)TerminalType.MoorSmall:
            case (int)TerminalType.MoorMedium:
            case (int)TerminalType.MoorLarge:
                return (position - point).MagnitudeSquared() < 200.0f * 200.0f;

            case (int)TerminalType.Jump:
                return (position - point).MagnitudeSquared() < 2500.0f * 2500.0f;

            case (int)TerminalType.Airlock:
                return (position - point).MagnitudeSquared() < 500.0f * 500.0f;

            case (int)TerminalType.Ring:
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

    public static int PickDockPoint(VectorSet<uint> classes, uint target, Vector? position, ref int index)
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

        int result = pointExists ? (int)DockHostResponse.DockDenied : (int)DockHostResponse.Dock;
        if (usablePointExists)
        {
            if (freePoints.Count == 0)
            {
                result = (int)DockHostResponse.DockInUse;
            }
            else
            {
                result = (int)DockHostResponse.ProceedDock;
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

        if (result != (int)DockHostResponse.ProceedDock)
        {
            index = -1;
        }
        return result;
    }

    public static int CheckDock(VectorSet<uint> classes, int reputation, uint ship, Vector? position, uint target, ref int index)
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
            return (int)DockHostResponse.AccessDenied;
        }

        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(target, ref type);
        if ((type & ObjectType.Gates) == 0 && !(GetObjectAttitude(target, reputation) > ReputationScale.Hostile))
        {
            index = -1;
            if (player != null)
            {
                Player.SendNeuralNetMessage(player.Client, GameApi.GetNicknameId("nnv_dock_denied_destination_hostile"));
            }
            return (int)DockHostile;
        }

        GateLocks.StopLockedFollowers(ship, target);
        int result = PickDockPoint(classes, target, position, ref index);
        if (result == (int)DockHostResponse.ProceedDock)
        {
            SpaceObjects.TerminalInfo terminal = new();
            SpaceObjects.GetTerminalInfo(target, index, terminal);

            Vector velocity = default;
            Vector angularVelocity = default;
            if (SpaceObjects.GetMotion(target, ref velocity, ref angularVelocity) &&
                (velocity.Magnitude() > 0.01 || angularVelocity.Magnitude() > 0.01))
            {
                result = (int)DockHostResponse.DockInUse;
            }
        }
        return result;
    }

    public static bool IsDockedAtFactionBase(uint faction, uint objectId)
    {
        uint @base = 0;
        SpaceObjects.GetDockingTarget(objectId, ref @base);
        if (@base == 0)
        {
            return false;
        }
        BaseInfo? info = BaseInfo.Find(@base);
        return info != null && info.FindFaction(faction) != null;
    }

    public static bool BaseHasFaction(int reputation, uint @base)
    {
        uint faction = 0;
        Reputations.GetAffiliation(reputation, ref faction);
        BaseInfo? info = BaseInfo.Find(@base);
        return info != null && info.FindFaction(faction) != null;
    }

    public static bool CanDockWith(VectorSet<uint> classes, int reputation, uint affiliation, uint ship, uint objectId)
    {
        if (GateLocks.IsDockLocked(ship, objectId))
        {
            return false;
        }

        float attitude = reputation != -1 ? GetObjectAttitude(objectId, reputation) : GetObjectReputation(objectId, affiliation);
        return attitude > ReputationScale.Hostile && HasDockPointFor(classes, objectId);
    }

    public static int GetDockType(uint objectId, VectorSet<uint> classes)
    {
        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(objectId, ref type);
        if ((type & (ObjectType.JumpGate | ObjectType.JumpHole)) != 0)
        {
            return (int)TerminalType.Jump;
        }
        if ((type & ObjectType.AirlockGate) != 0)
        {
            return (int)TerminalType.Airlock;
        }
        if ((type & ObjectType.DockingRing) != 0)
        {
            return classes.Contains(ShipClasses.CanUseBerths) ? (int)TerminalType.Ring : (int)TerminalType.None;
        }
        if (classes.Contains(ShipClasses.CanUseBerths))
        {
            return (int)TerminalType.Berth;
        }
        if (classes.Contains(ShipClasses.CanUseSmallMoors))
        {
            return (int)TerminalType.MoorSmall;
        }
        if (classes.Contains(ShipClasses.CanUseMediumMoors))
        {
            return (int)TerminalType.MoorMedium;
        }
        return classes.Contains(ShipClasses.CanUseLargeMoors) ? (int)TerminalType.MoorLarge : (int)TerminalType.None;
    }

    internal static bool CanUseDockPoint(VectorSet<uint> classes, int type)
    {
        switch (type)
        {
            case (int)TerminalType.Berth:
            case (int)TerminalType.Unnamed:
            case (int)TerminalType.Ring:
                return classes.Contains(ShipClasses.CanUseBerths);
            case (int)TerminalType.MoorSmall:
                return classes.Contains(ShipClasses.CanUseSmallMoors);
            case (int)TerminalType.MoorMedium:
                return classes.Contains(ShipClasses.CanUseMediumMoors);
            case (int)TerminalType.MoorLarge:
                return classes.Contains(ShipClasses.CanUseLargeMoors);
            case (int)TerminalType.Jump:
            case (int)TerminalType.Airlock:
                return true;
            default:
                return false;
        }
    }

    internal static bool HasDockPointFor(VectorSet<uint> classes, uint objectId)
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

    internal static bool IsDockPointReserved(uint target, int index)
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

    internal static float GetObjectAttitude(uint objectId, int reputation)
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

    internal static float GetObjectReputation(uint objectId, uint affiliation)
    {
        float reputation = 1.0f;
        if (affiliation != unchecked((uint)-1))
        {
            int objectReputation = 0;
            uint faction = 0;
            SpaceObjects.GetReputation(objectId, ref objectReputation);
            Reputations.GetAffiliation(objectReputation, ref faction);
            if (faction != unchecked((uint)-1))
            {
                Reputations.GetReputation(faction, affiliation, ref reputation);
            }
        }
        return reputation;
    }
}
