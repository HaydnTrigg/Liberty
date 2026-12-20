using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;

namespace Liberty.Client.Test;

internal record struct Destination(ObjectId Dock, SystemId System, Vector Position)
{
    internal static bool TryRead(out Destination destination)
    {
        destination = default;
        string? dock = Environment.GetEnvironmentVariable("LIBERTY_TEST_DOCK");
        string? system = Environment.GetEnvironmentVariable("LIBERTY_TEST_DOCK_SYSTEM");
        if (string.IsNullOrEmpty(dock) || string.IsNullOrEmpty(system) ||
            !Autopilot.ReadPosition("LIBERTY_TEST_DOCK_POSITION", out Vector position))
        {
            return false;
        }
        destination = new Destination(ObjectId.FromNickname(dock), Universe.GetSystemId(system), position);
        return true;
    }
}

internal static class Autopilot
{
    internal const ulong OrderInterval = 500;

    private const float DockRange = 5000.0f;

    private const float SlowArrival = 200.0f, SlowDockRange = 1000.0f;

    private const ulong StillTime = 90000;

    private const float Facing = 0.98f, Ahead = 0.7f;

    private const float TractorRange = 1500.0f;

    internal const float FireRange = 1000.0f, TrailDistance = 150.0f, BoostRange = 500.0f;

    internal static bool NoCruise;

    internal static ObjectId TargetId;
    internal static ulong LastOrder;
    internal static bool InGate;
    internal static bool Routed;

    private static readonly Vector[] s_offsets =
    [
        new(0, 0, 0), new(0.15f, 0, 0), new(-0.15f, 0, 0), new(0, 0.15f, 0), new(0, -0.15f, 0), new(0, 0, 0.15f),
        new(0, 0, -0.15f), new(0.4f, 0, 0), new(-0.4f, 0, 0), new(0, 0.4f, 0), new(0, -0.4f, 0), new(0, 0, 0.4f),
        new(0, 0, -0.4f),
    ];

    private static ulong s_routeAsked;
    private static bool s_waiting;
    private static Vector s_lastPosition;
    private static ulong s_movedTime;
    private static Vector s_goal;

    internal static ulong GameNow => (ulong)(FrameTiming.TotalTime * 1000.0);

    internal static ClientGameObject PlayerObject() => Require(Space.GetPlayer());

    internal static PlayerWaypoint? SystemWaypoint(int index) =>
        Player.GetWaypoint(index) is { } waypoint && waypoint.SystemId == Player.System ? waypoint : null;

    internal static void Protect() => Protect(PlayerObject().GetId());

    internal static void ProtectFromLaunch() => TestHooks.ShipLaunched += Protect;

    private static void Protect(ObjectId ship) => SpaceObjects.SetInvulnerability(ship, true, true, 0.0f);

    internal static Ship PlayerShip() => Require(Ship.Cast(PlayerObject().Link.CommonObject));

    internal static void Order(ObjectId target, UserCommand command, BehaviorType behavior)
    {
        if (Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == behavior && target == TargetId || GameNow - LastOrder < OrderInterval)
        {
            return;
        }
        LastOrder = GameNow;
        TargetId = target;
        Hud.TargetObject(target, 0);
        if (NoCruise && command == UserCommand.ManeuverGoto)
        {
            DirectiveInfo directive = new() { Behavior = BehaviorType.Goto, FireWeapons = ShipAi.DirectivePriority.HoldFire, Kind = DirectiveInfoKind.Behavior };
            float radius = ObjectDatabase.FindById(target, ObjectKind.Any)?.Link.CommonObject?.GetRadius() ?? 0.0f;
            ShipAi.GotoDirective slow = new()
            {
                GotoType = GotoType.Object,
                Target = target,
                Range = Math.Min(radius + SlowArrival, SlowDockRange - SlowArrival),
                NoCruise = true,
            };
            Require(PlayerShip().GetBehaviorInterface()).SetCurrentDirective(directive, slow);
            return;
        }
        KeyMap.SendEvent(command, false);
    }

    internal static void DockAt(ObjectId target, ClientGameObject? @object)
    {
        float range = NoCruise ? SlowDockRange : DockRange;
        if (@object != null && (@object.GetPosition() - PlayerObject().GetPosition()).Magnitude() > range)
        {
            Order(target, UserCommand.ManeuverGoto, BehaviorType.Goto);
            return;
        }
        if (Solar.Cast(@object?.Link.CommonObject)?.GetObjectType() == ObjectType.AirlockGate)
        {
            DirectedDock(target);
            return;
        }
        Order(target, UserCommand.ManeuverDock, BehaviorType.Dock);
    }

    private static void DirectedDock(ObjectId target)
    {
        BehaviorManager behavior = Require(PlayerShip().GetBehaviorInterface());
        if (behavior.CurrentBehavior == BehaviorType.Dock && target == TargetId || GameNow - LastOrder < OrderInterval)
        {
            return;
        }
        LastOrder = GameNow;
        TargetId = target;
        DirectiveInfo directive = new() { Behavior = BehaviorType.Dock, FireWeapons = ShipAi.DirectivePriority.HoldFire, Kind = DirectiveInfoKind.Behavior };
        behavior.SetCurrentDirective(directive, new ShipAi.DockDirective { Target = target });
    }

    internal static void DockAtGate(ClientGameObject gate)
    {
        DockAt(gate.GetId(), gate);
        InGate = Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock;
    }

    internal static bool FlyTo(ObjectId @object, in Vector destination, SystemId system)
    {
        if (InGate)
        {
            if (Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock)
            {
                return false;
            }
            InGate = false;
            Routed = false;
            PlayerControls.SetThrottle(0.0f);
        }
        SystemId current = Player.System;
        if (current != system && SystemPaths.GetPath(current, system, ConnectionType.JumpGate).Count < 2)
        {
            ObjectId hole = SystemPaths.GetNextJump(current, system, ConnectionType.Any);
            Vector place = default;
            SystemPaths.GetJumpPosition(current, hole, ref place);
            if (FlyTo(hole, place, current))
            {
                DockAt(hole, ObjectDatabase.FindById(hole, ObjectKind.Solar));
                InGate = Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock;
            }
            return false;
        }
        Vector position = PlayerObject().GetPosition();
        if (!Routed)
        {
            Routed = true;
            s_routeAsked = GameNow;
            Player.ClearWaypoints();
            Player.RequestBestPath(position, destination, @object, system);
            return false;
        }

        PlayerWaypoint? next = SystemWaypoint(0);
        if ((next == null || next.ObjectId == @object || Player.WaypointCount == 1) &&
            ObjectDatabase.FindById(@object, ObjectKind.Solar) != null)
        {
            return Player.System == system && (next != null || GameNow - s_routeAsked > OrderInterval);
        }
        if (next == null)
        {
            Routed = GameNow - s_routeAsked <= OrderInterval;
            return false;
        }
        ClientGameObject? gate = next.ObjectId != ObjectId.None ? ObjectDatabase.FindById(next.ObjectId, ObjectKind.Solar) : null;
        if (gate != null && IsGate(gate))
        {
            ClientGameObject? entry = RingToward(gate, SystemWaypoint(1)?.Position ?? destination);
            ClientGameObject? down = entry == null ? null : DownRing(entry);
            if (entry == null)
            {
                Player.RemoveWaypoint(0);
            }
            else if (down != null)
            {
                if (!s_waiting)
                {
                    TestDriver.Report("waiting for the disrupted lane");
                }
                s_waiting = true;
                if ((down.GetPosition() - position).Magnitude() > DockRange)
                {
                    Order(down.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
                }
                else
                {
                    PlayerControls.SetThrottle(0.0f);
                }
                Moved();
            }
            else
            {
                s_waiting = false;
                DockAtGate(entry);
            }
            return false;
        }
        if ((next.Position - position).Magnitude() < DockRange / 5.0f)
        {
            Player.RemoveWaypoint(0);
            return false;
        }
        if (next.ObjectId != ObjectId.None && ObjectDatabase.FindById(next.ObjectId, ObjectKind.Any) is { } marker)
        {
            Order(marker.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
        }
        else
        {
            GotoPosition(next.Position, DockRange / 10.0f);
        }
        return false;
    }

    internal static void GotoPosition(in Vector place, float range)
    {
        BehaviorManager behavior = Require(PlayerShip().GetBehaviorInterface());
        if (behavior.CurrentBehavior == BehaviorType.Goto && (place - s_goal).Magnitude() < range || GameNow - LastOrder < OrderInterval)
        {
            return;
        }
        LastOrder = GameNow;
        s_goal = place;
        TargetId = ObjectId.None;
        PlayerControls.SetThrottle(1.0f);
        DirectiveInfo directive = new() { Behavior = BehaviorType.Goto, FireWeapons = ShipAi.DirectivePriority.HoldFire, Kind = DirectiveInfoKind.Behavior };
        ShipAi.GotoDirective go = new() { GotoType = GotoType.Position, Position = place, Range = range / 2.0f };
        behavior.SetCurrentDirective(directive, go);
    }

    private static ClientGameObject? RingToward(ClientGameObject gate, in Vector goal)
    {
        bool forward = false;
        if (gate.GetLaneDirection(PlayerObject().GetTransform(), ref forward) != ObjectResult.Ok)
        {
            return gate;
        }
        ClientGameObject? carried = NextRing(gate, forward);
        if (carried == null)
        {
            forward = !forward;
            carried = NextRing(gate, forward);
        }
        if (carried == null || (carried.GetPosition() - goal).Magnitude() < (gate.GetPosition() - goal).Magnitude())
        {
            return gate;
        }
        return NextRing(gate, !forward);
    }

    private static ClientGameObject? NextRing(ClientGameObject ring, bool forward)
    {
        ObjectId id = ObjectId.None;
        return ring.TraverseRings(ref id, forward) == ObjectResult.Ok ? ObjectDatabase.FindById(id, ObjectKind.Solar) : null;
    }

    private static ClientGameObject? DownRing(ClientGameObject ring) =>
        Array.Find([ring, NextRing(ring, true), NextRing(ring, false)], near =>
        {
            float health = 1.0f;
            near?.GetStatus(ref health);
            return health < 1.0f;
        });

    internal static bool IsGate(ClientGameObject @object)
    {
        Solar? solar = Solar.Cast(@object.Link.CommonObject);
        return solar != null && solar.GetObjectType() is ObjectType.TradelaneRing or ObjectType.JumpGate or ObjectType.JumpHole or ObjectType.AirlockGate;
    }

    internal static bool Stuck()
    {
        Vector position = PlayerObject().GetPosition();
        if (s_movedTime == 0 || (position - s_lastPosition).Magnitude() > 100.0f)
        {
            s_lastPosition = position;
            s_movedTime = GameNow;
        }
        return GameNow - s_movedTime > StillTime;
    }

    internal static void GiveCargoWhenAsked()
    {
        if (WindowManager.Find("NeuroNetMissionMessage") is NeuroNetMissionMessage { DropCargoButton: not null } window)
        {
            TestDriver.Report("dropping the cargo a scan asks for");
            window.HandleMessage(ControlNotification.Clicked, window.DropCargoButton, 0);
        }
    }

    internal static void Moved() => s_movedTime = 0;

    internal static void CruiseOff(Ship ship)
    {
        if (ship.IsCruiseActive())
        {
            PlayerControls.SetCruise(false);
        }
    }

    internal static float Approach(ClientGameObject target, float closeGap, out Vector center, out bool facing, ushort part = 0)
    {
        Ship ship = PlayerShip();
        CruiseOff(ship);
        center = Require(target.Link.CommonObject).GetCenterOfMass();
        bool exact = part != 0 && Require(EquippedObject.Cast(target.Link.CommonObject)).GetSubObjectCenterOfMass(part, ref center);
        if (!exact && HullPoint(target, center, out Vector hull))
        {
            center = hull;
            exact = true;
        }
        Vector toCenter = center - PlayerObject().GetPosition();
        float distance = toCenter.Magnitude();
        float gap = exact ? distance : distance - Require(target.Link.CommonObject).GetRadius();
        facing = Vector.Dot(-ship.GetOrientation().GetK(), toCenter) > Facing * distance;
        if (GameNow - LastOrder >= OrderInterval)
        {
            LastOrder = GameNow;
            TargetId = target.GetId();
            Hud.TargetObject(TargetId, part);
            if (!facing || Require(ship.GetBehaviorInterface()).CurrentBehavior == BehaviorType.Trail)
            {
                CombatRoute.FacePosition(ship, center, false);
            }
        }
        if (facing)
        {
            PlayerControls.SetThrottle(gap > closeGap ? 1.0f : 0.0f);
        }
        else if (Vector.Dot(-ship.GetOrientation().GetK(), toCenter) < Ahead * distance && PlayerControls.GetThrottle() != 0.0f)
        {
            PlayerControls.SetThrottle(0.0f);
        }
        return gap;
    }

    internal static void Engage(ClientGameObject enemy, Ship enemyShip)
    {
        Ship ship = PlayerShip();
        if ((Require(ship.GetBehaviorInterface()).CurrentBehavior != BehaviorType.Trail || enemy.GetId() != TargetId) &&
            GameNow - LastOrder >= OrderInterval)
        {
            LastOrder = GameNow;
            TargetId = enemy.GetId();
            Hud.TargetObject(TargetId, 0);
            DirectiveInfo directive = new() { Behavior = BehaviorType.Trail, FireWeapons = ShipAi.DirectivePriority.HoldFire, Kind = DirectiveInfoKind.Behavior };
            ShipAi.TrailDirective trail = new() { Target = TargetId, Distance = TrailDistance };
            Require(ship.GetBehaviorInterface()).SetCurrentDirective(directive, trail);
        }
        float distance = (enemy.GetPosition() - PlayerObject().GetPosition()).Magnitude();
        bool boost = distance > BoostRange;
        if (ship.AnyThrustersOn() != boost && (!boost || ship.GetThrustPowerRatio() >= 1.0f))
        {
            PlayerControls.SetAfterburner(boost);
        }
        if (distance < FireRange)
        {
            Shoot(ship, CombatRoute.AimPoint(enemyShip), enemyShip.GetVelocity() - ship.GetVelocity());
        }
    }

    internal static void Shoot(Ship ship, in Vector point, in Vector velocity)
    {
        Vector aim = point;
        foreach (GunEquip gun in ship.EquipManager.Equipment(EquipType.Gun))
        {
            float time = 0;
            if (gun.MunitionArchetype().Seeker == Archetype.Munition.SeekerType.None &&
                GunEquip.ComputeTimeToTarget(point - PlayerObject().GetPosition(), velocity, gun.GunArchetype().MuzzleVelocity, ref time))
            {
                aim = point + velocity * time;
                break;
            }
        }
        TestDriver.GunAim = aim;
        CombatRoute.FireAt(ship, point, velocity);
    }

    internal static ClientGameObject? Nearest(ObjectKind kind, float range, Func<ClientGameObject, bool> accepts)
    {
        ClientGameObject? player = Space.GetPlayer();
        ClientGameObject? nearest = null;
        float nearestDistance = range;
        for (ClientGameObject? @object = ObjectDatabase.First(kind); @object != null; @object = @object.Next)
        {
            float distance = (@object.GetPosition() - Require(player).GetPosition()).Magnitude();
            if (@object != player && distance < nearestDistance && accepts(@object))
            {
                nearest = @object;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    internal static void Tractor(ClientGameObject loot)
    {
        if ((loot.GetPosition() - PlayerObject().GetPosition()).Magnitude() > TractorRange)
        {
            Order(loot.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
        }
        else if (GameNow - LastOrder >= OrderInterval && PlayerShip().EquipManager.FindFirst(EquipType.Tractor)?.IsActive() != true)
        {
            LastOrder = GameNow;
            Hud.TargetObject(loot.GetId(), 0);
            KeyMap.SendEvent(UserCommand.TractorBeam, false);
        }
    }

    internal static bool HullPoint(ClientGameObject target, in Vector center, out Vector point)
    {
        GameObject @object = Require(target.Link.CommonObject);
        Vector from = PlayerObject().GetPosition();
        PhysicsSystem.RayHit[] hit = Arrays.New<PhysicsSystem.RayHit>(1);
        float radius = @object.GetRadius();
        foreach (Vector offset in s_offsets)
        {
            Vector through = center + offset * radius;
            if (@object.Physical != null && PhysicsSystem.FindRayIntersect(@object, from, through + (through - from), hit) > 0)
            {
                point = hit[0].Position;
                return true;
            }
        }
        point = center;
        return false;
    }

    internal static void FlyStraight(in Vector point)
    {
        Vector toPoint = point - PlayerObject().GetPosition();
        if (Face(point))
        {
            if (PlayerControls.GetThrottle() != 1.0f)
            {
                PlayerControls.SetThrottle(1.0f);
            }
        }
        else if (Vector.Dot(-PlayerShip().GetOrientation().GetK(), toPoint) < Ahead * toPoint.Magnitude() && PlayerControls.GetThrottle() != 0.0f)
        {
            PlayerControls.SetThrottle(0.0f);
        }
    }

    internal static bool Face(in Vector point)
    {
        Ship ship = PlayerShip();
        Vector toPoint = point - PlayerObject().GetPosition();
        if (Vector.Dot(-ship.GetOrientation().GetK(), toPoint) > Facing * toPoint.Magnitude())
        {
            return true;
        }
        if (GameNow - LastOrder >= OrderInterval)
        {
            LastOrder = GameNow;
            CruiseOff(ship);
            CombatRoute.FacePosition(ship, point, false);
        }
        return false;
    }

    internal static int FireLaunchers(Ship ship, in Vector point, bool disruptors, out int ammunition)
    {
        ammunition = 0;
        int fired = 0;
        foreach (GunEquip gun in ship.EquipManager.Equipment(EquipType.Gun))
        {
            Archetype.Munition munition = gun.MunitionArchetype();
            bool wanted = disruptors ? munition.CruiseDisruptor :
                munition.Seeker != Archetype.Munition.SeekerType.None && !munition.CruiseDisruptor;
            if (!wanted)
            {
                continue;
            }
            if (!gun.IsActive())
            {
                WeaponGroups.ToggleEquipment(gun);
            }
            gun.SetTarget(SimpleObject.Cast(ship.GetTarget()?.GetCommonObject()), ship.SubTarget);
            int rounds = gun.GetAmmoCount();
            ammunition += rounds;
            ushort id = gun.GetId();
            PlayerObject().FireWeapons(new ReadOnlySpan<ushort>(in id), 1, point, Player.ClientId);
            if (gun.GetAmmoCount() < rounds)
            {
                fired++;
            }
        }
        return fired;
    }

    internal static bool ReadPosition(string variable, out Vector position)
    {
        position = default;
        string[] parts = (Environment.GetEnvironmentVariable(variable) ?? "").Split(',');
        if (parts.Length != 3 || !float.TryParse(parts[0], CultureInfo.InvariantCulture, out float x) ||
            !float.TryParse(parts[1], CultureInfo.InvariantCulture, out float y) ||
            !float.TryParse(parts[2], CultureInfo.InvariantCulture, out float z))
        {
            return false;
        }
        position = new Vector(x, y, z);
        return true;
    }
}
