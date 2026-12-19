using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Liberty.Client.Bases;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Ai;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class CombatRoute
{
    public static readonly TestRoute Route = new() { Name = "combat", Start = Start, Update = Update };
    public static readonly TestRoute Multiplayer = new() { Name = "combat-mp", Start = StartMultiplayer, Update = UpdateMultiplayer };
    internal const float TargetRange = 3000.0f;
    internal const float TrailDistance = 100.0f;
    internal const float LookAheadTime = 5.0f;
    internal const ulong HitTime = 8000;
    internal const float CruiseSpeed = 150.0f;
    internal static bool s_inSpace;
    internal static ObjectId s_targetId;
    internal static float s_targetHealth;
    internal static int s_targetParts;
    internal static ulong s_pickTime;
    internal static bool s_hit;
    internal static bool s_damaged;
    internal static readonly List<ObjectId> s_skippedTargets = [];
    internal static readonly List<GameObject?> s_bullets = [];

    internal static Ship? PlayerShip()
    {
        ClientGameObject? player = Space.GetPlayer();
        return player != null ? Ship.Cast(player.Link.CommonObject) : null;
    }

    internal static Ship? TargetShip()
    {
        ClientGameObject? @object = ObjectDatabase.FindById(s_targetId, ObjectKind.Ship);
        return @object != null ? Ship.Cast(@object.Link.CommonObject) : null;
    }

    internal static float Health(Ship ship)
    {
        ShieldEquip? shield = ShieldEquip.Cast(ship.EquipManager.FindFirst(EquipType.Shield));
        float health = ship.GetHitPoints() + (shield != null ? shield.GetHitPoints() : 0.0f);
        CollisionGroupTraverser traverser = new CollisionGroupTraverser();
        for (CollisionGroupInstance? group = ship.CollisionGroupManager.Traverse(traverser); group != null;
            group = ship.CollisionGroupManager.Traverse(traverser))
        {
            if (!group.IsDestroyed())
            {
                health += group.GetHitPoints();
            }
        }
        return health;
    }

    internal static Vector AimPoint(Ship targetShip)
    {
        Vector point = targetShip.GetPosition();
        float fewest = 0.0f;
        CollisionGroupTraverser traverser = new CollisionGroupTraverser();
        for (CollisionGroupInstance? group = targetShip.CollisionGroupManager.Traverse(traverser); group != null;
            group = targetShip.CollisionGroupManager.Traverse(traverser))
        {
            Vector middle = default;
            if (!group.IsDestroyed() && group.GetCenterOfMass(ref middle) &&
                (fewest == 0.0f || group.GetHitPoints() < fewest))
            {
                point = middle;
                fewest = group.GetHitPoints();
            }
        }
        return point;
    }

    internal static void PickTarget(Ship ship)
    {
        s_pickTime = Autopilot.GameNow;
        ClientGameObject? player = Space.GetPlayer();
        ClientGameObject? nearest = null;
        float nearestDistance = TargetRange;
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Ship); @object != null; @object = @object.Next)
        {
            Ship? other = Ship.Cast(@object.Link.CommonObject);
            if (@object == player || other == null || other.GetHitPoints() <= 0.0f ||
                NeuroNet.GetStanding(player, @object) != Standing.Hostile ||
                other.GetVelocity().Magnitude() > CruiseSpeed ||
                s_skippedTargets.Contains(@object.GetId()))
            {
                continue;
            }
            float distance = (@object.GetPosition() + other.GetVelocity() * LookAheadTime -
                Require(player).GetPosition()).Magnitude();
            if (distance < nearestDistance)
            {
                nearest = @object;
                nearestDistance = distance;
            }
        }
        if (nearest == null)
        {
            return;
        }

        s_targetId = nearest.GetId();
        s_hit = false;
        Ship targetShip = Require(TargetShip());
        s_targetHealth = Health(targetShip);
        s_targetParts = targetShip.CollisionGroupManager.CountLiving();
        Hud.TargetObject(s_targetId, 0);

        DirectiveInfo directive = new DirectiveInfo();
        directive.Behavior = BehaviorType.Trail;
        directive.FireWeapons = ShipAi.DirectivePriority.HoldFire;
        directive.Kind = DirectiveInfoKind.Behavior;
        ShipAi.TrailDirective trail = new ShipAi.TrailDirective();
        trail.Target = s_targetId;
        trail.Distance = TrailDistance;
        Require(ship.GetBehaviorInterface()).SetCurrentDirective(directive, trail);
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"target {s_targetId}, {((double)(nearest.GetPosition() - Require(player).GetPosition()).Magnitude()):F0} m away, {(double)s_targetHealth:F0} hit points, {s_targetParts} parts"));
    }

    internal static void FireAt(Ship ship, in Vector point, in Vector velocity)
    {
        foreach (GunEquip gun in ship.EquipManager.Equipment(EquipType.Gun))
        {
            float time = 0;
            if (gun.MunitionArchetype().Seeker != Archetype.Munition.SeekerType.None || !gun.IsActive() ||
                !GunEquip.ComputeTimeToTarget(point - gun.GetTurretOrigin(), velocity, gun.GunArchetype().MuzzleVelocity, ref time))
            {
                continue;
            }
            Vector aim = point + velocity * time;
            ushort id = gun.GetId();
            PlayerObject().FireWeapons(new ReadOnlySpan<ushort>(in id), 1, aim, Player.ClientId);
        }

        s_bullets.Clear();
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Beam); @object != null; @object = @object.Next)
        {
            Beam? beam = Beam.Cast(@object.Link.CommonObject);
            if (beam != null && beam.GetOwner() == ship.GetId())
            {
                s_bullets.Add(beam);
            }
        }
    }

    internal static bool BulletHit(Ship? targetShip)
    {
        foreach (CollisionLog.Contact contact in CollisionLog.Contacts)
        {
            if (contact.FirstRoot == targetShip && s_bullets.Contains(contact.Second))
            {
                return true;
            }
        }
        return false;
    }

    internal static void Fight()
    {
        Ship? ship = PlayerShip();
        if (ship == null || ship.GetHitPoints() <= 0.0f)
        {
            TestDriver.Finish(false, "the player's ship is destroyed");
            return;
        }
        Ship? targetShip = TargetShip();
        if (targetShip == null || targetShip.GetHitPoints() <= 0.0f)
        {
            if (s_damaged)
            {
                TestDriver.Report("the target is destroyed");
                TestDriver.Finish(true, null);
            }
            else
            {
                PickTarget(ship);
            }
            return;
        }

        if (!s_hit && BulletHit(targetShip))
        {
            s_hit = true;
            TestDriver.Report("a bullet hit the target");
        }
        else if (!s_hit &&
            (Autopilot.GameNow - s_pickTime > HitTime || targetShip.GetVelocity().Magnitude() > CruiseSpeed))
        {
            s_skippedTargets.Add(s_targetId);
            PickTarget(ship);
            return;
        }
        if (s_hit && !s_damaged && Health(targetShip) < s_targetHealth)
        {
            s_damaged = true;
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"the target is damaged, {(double)Health(targetShip):F0} hit points"));
        }
        if (s_damaged && targetShip.CollisionGroupManager.CountLiving() < s_targetParts)
        {
            TestDriver.Report("a part of the target came off");
            TestDriver.Finish(true, null);
            return;
        }
        FireAt(ship, AimPoint(targetShip), targetShip.GetVelocity() - ship.GetVelocity());
    }

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
    }

    internal static void Update()
    {
        if (!s_inSpace && TestDriver.InControlInSpace())
        {
            s_inSpace = true;
            TestDriver.Report("in space");
        }
        if (s_inSpace)
        {
            Fight();
        }
    }

    internal const float FireFacing = 0.99f;
    internal const float CoastDistance = 200.0f;
    internal static bool s_joined;
    internal static Solar? s_turretSolar;
    internal static GunEquip? s_turret;
    internal static float s_turretHitPoints;
    internal static bool s_coasting;

    internal static void FacePosition(Ship ship, in Vector position, bool engineKill)
    {
        DirectiveInfo directive = new DirectiveInfo();
        directive.Behavior = BehaviorType.Face;
        directive.FireWeapons = ShipAi.DirectivePriority.HoldFire;
        directive.Kind = DirectiveInfoKind.Behavior;
        ShipAi.FaceDirective face = new ShipAi.FaceDirective();
        face.FaceType = FaceType.Position;
        face.Target = ObjectId.None;
        face.Position = position;
        face.EngineKill = engineKill;
        Require(ship.GetBehaviorInterface()).SetCurrentDirective(directive, face);
    }

    internal static bool InSight(in Vector position, Solar solar, GunEquip gun)
    {
        Vector origin = gun.GetTurretOrigin();
        PhysicsSystem.RayHit[] hit = Arrays.New<PhysicsSystem.RayHit>(1);
        if (PhysicsSystem.FindRayIntersect(solar, position, origin + (origin - position) * 0.1f, hit) <= 0)
        {
            return false;
        }
        GameObject struck = Require(hit[0].Object);
        EngineInstance? instance = struck.PartToInstance(hit[0].Part);
        if (instance == null)
        {
            instance = struck.Instance;
        }
        return solar.InstanceToSubObjectId(instance) == gun.GetId();
    }

    [MemberNotNullWhen(true, nameof(s_turret))]
    internal static bool PickTurret(Ship ship)
    {
        Vector position = ship.GetPosition();
        float nearestDistance = 0.0f;
        s_turret = null;
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            if (Solar.Cast(@object.Link.CommonObject) is not { } solar)
            {
                continue;
            }
            foreach (GunEquip gun in solar.EquipManager.Equipment(EquipType.Gun))
            {
                float distance = (gun.GetTurretOrigin() - position).Magnitude();
                if (!gun.IsDestroyed() && (s_turret == null || distance < nearestDistance) &&
                    InSight(position, solar, gun))
                {
                    s_turretSolar = solar;
                    s_turret = gun;
                    nearestDistance = distance;
                }
            }
        }
        if (s_turret == null)
        {
            return false;
        }
        s_turretHitPoints = s_turret.GetHitPoints();
        s_coasting = false;
        FacePosition(ship, s_turret.GetTurretOrigin(), false);
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"target turret {(uint)s_turret.GetId()} of solar {Require(s_turretSolar).GetId()}, {(double)nearestDistance:F0} m away, {(double)s_turretHitPoints:F0} hit points"));
        return true;
    }

    internal static void ShootTurret()
    {
        Ship? ship = PlayerShip();
        if (ship == null || ship.GetHitPoints() <= 0.0f)
        {
            TestDriver.Finish(false, "the player's ship is destroyed");
            return;
        }
        if (s_turret != null && s_turret.GetHitPoints() < s_turretHitPoints)
        {
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"the server damaged the turret, {(double)s_turret.GetHitPoints():F0} hit points"));
            TestDriver.Finish(true, null);
            return;
        }
        Vector position = ship.GetPosition();
        if ((s_turret == null || !InSight(position, Require(s_turretSolar), s_turret)) && !PickTurret(ship))
        {
            return;
        }

        Vector toTurret = s_turret.GetTurretOrigin() - position;
        float distance = toTurret.Magnitude();
        if (!s_coasting && distance < CoastDistance)
        {
            s_coasting = true;
            FacePosition(ship, s_turret.GetTurretOrigin(), true);
        }
        toTurret.Normalize();
        if (Vector.Dot(-ship.GetOrientation().GetK(), toTurret) > FireFacing)
        {
            FireAt(ship, s_turret.GetTurretOrigin(), -ship.GetVelocity());
        }
    }

    internal static void StartMultiplayer() => ScriptSequence.SetTransitionScripts(0.0f);

    internal static void UpdateMultiplayer()
    {
        if (!s_joined)
        {
            if (TestDriver.FindServer())
            {
                s_joined = true;
                if (TestDriver.JoinServer())
                {
                    TestDriver.Report("character started");
                }
            }
        }
        else if (s_inSpace || (s_inSpace = TestDriver.LaunchAndFly()))
        {
            ShootTurret();
        }
    }
}
