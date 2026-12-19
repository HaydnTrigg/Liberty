using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class WreckRunRoute
{
    public static readonly TestRoute Route = new() { Name = "wreck-run", SkipsMenu = true, Start = Start, Update = Update };

    private enum Phase
    {
        Launch,
        FlyOut,
        Shoot,
        Loot,
        FlyBack,
    }

    private const float ApproachGap = 2000.0f, CloseGap = 200.0f, FireGap = 400.0f;

    private const float WreckLootRange = 2000.0f;

    private const float StoppedSpeed = 2.0f;

    private const float SpotGap = 250.0f, SpotReach = 50.0f;

    private const int VolleysPerSpot = 10;

    private const ulong ShotInterval = 500, StatusInterval = 10000, NoLootTime = 2000, ShootTime = 120000, LootTime = 240000;

    private static Phase s_phase;
    private static ulong s_phaseStart, s_lastShot, s_lastStatus, s_lootSeen;
    private static ObjectId s_wreck;
    private static Vector s_wreckPosition;
    private static Destination s_home;
    private static float s_hitPoints, s_partsHitPoints;
    private static bool s_pods;
    private static int s_shots, s_held, s_spotShots, s_spots;
    private static Vector? s_spot;
    private static float s_podHitPoints;

    private static void Start()
    {
        string? wreck = Environment.GetEnvironmentVariable("LIBERTY_TEST_WRECK");
        if (string.IsNullOrEmpty(wreck) || !ReadPosition("LIBERTY_TEST_WRECK_POSITION", out s_wreckPosition) ||
            !Destination.TryRead(out s_home))
        {
            TestDriver.Finish(false, "the wreck and the base are not set");
            return;
        }
        s_wreck = ObjectId.FromNickname(wreck);
        Enter(Phase.Launch);
    }

    private static void Enter(Phase phase)
    {
        s_phase = phase;
        s_phaseStart = GameNow;
        Moved();
    }

    private static void Update()
    {
        if (s_phase == Phase.Launch)
        {
            if (TestDriver.LaunchAndFly())
            {
                Enter(Phase.FlyOut);
            }
            return;
        }
        if (s_phase == Phase.FlyBack && TestDriver.IdleInBase())
        {
            TestDriver.Finish(true, null);
            return;
        }
        TestDriver.GunAim = null;
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        Protect();
        GiveCargoWhenAsked();
        ClientGameObject? wreck = ObjectDatabase.FindById(s_wreck, ObjectKind.Solar);
        ReportStatus(wreck);
        switch (s_phase)
        {
            case Phase.FlyOut:
                FlyOut(wreck);
                break;

            case Phase.Shoot:
                Shoot(wreck);
                break;

            case Phase.Loot:
                Loot();
                break;

            case Phase.FlyBack:
                if (Stuck())
                {
                    TestDriver.Finish(false, "the ship has stopped moving on the way back");
                }
                else if (FlyTo(s_home.Dock, s_home.Position, s_home.System))
                {
                    DockAt(s_home.Dock, ObjectDatabase.FindById(s_home.Dock, ObjectKind.Solar));
                }
                break;
        }
    }

    private static void FlyOut(ClientGameObject? wreck)
    {
        if (Stuck())
        {
            TestDriver.Finish(false, "the ship has stopped moving on the way to the wreck");
            return;
        }
        if (wreck != null && !InGate && Gap(wreck) < ApproachGap)
        {
            Solar solar = Require(Solar.Cast(wreck.Link.CommonObject));
            s_hitPoints = solar.GetHitPoints();
            s_partsHitPoints = PartsHitPoints(solar);
            s_pods = Mounted(solar, EquipType.CargoPod) != null;
            s_lastShot = GameNow;
            s_spot = null;
            s_spotShots = s_shots;
            s_spots = 0;
            s_podHitPoints = float.MaxValue;
            TestDriver.Report($"at the wreck ({s_hitPoints:F0} hit points{(s_pods ? ", cargo pods" : "")})");
            Enter(Phase.Shoot);
        }
        else if (FlyTo(s_wreck, s_wreckPosition, s_home.System))
        {
            Order(s_wreck, UserCommand.ManeuverGoto, BehaviorType.Goto);
        }
    }

    private static void Shoot(ClientGameObject? wreck)
    {
        Solar? solar = wreck != null ? Solar.Cast(wreck.Link.CommonObject) : null;
        Equip? pod = solar != null ? Mounted(solar, EquipType.CargoPod) : null;
        bool done = solar == null || (s_pods ? pod == null :
            solar.GetHitPoints() < s_hitPoints ||
            Mounted(solar, EquipType.External | EquipType.Cargo) == null && PartsHitPoints(solar) < s_partsHitPoints);
        if (done)
        {
            TestDriver.Report($"the wreck is hit after {s_shots} volley(s)");
            s_lootSeen = GameNow;
            s_held = Held();
            Enter(Phase.Loot);
            return;
        }
        if (GameNow - s_phaseStart > ShootTime)
        {
            TestDriver.Finish(false, $"the wreck was not damaged by {s_shots} volley(s)");
            return;
        }
        if (s_spot is Vector spot)
        {
            if ((spot - PlayerObject().GetPosition()).Magnitude() > SpotReach)
            {
                if (Face(spot))
                {
                    PlayerControls.SetThrottle(1.0f);
                }
                return;
            }
            PlayerControls.SetThrottle(0.0f);
            s_spot = null;
        }
        ushort part = pod?.GetId() ?? 0;
        float gap = Approach(Require(wreck), CloseGap, out Vector center, out bool facing, part);
        TestDriver.GunAim = center;
        if (pod != null && pod.GetHitPoints() < s_podHitPoints)
        {
            s_podHitPoints = pod.GetHitPoints();
            s_spotShots = s_shots;
        }
        if (s_pods && s_shots - s_spotShots >= VolleysPerSpot)
        {
            s_spot = Spot(Require(solar), center);
            s_spotShots = s_shots;
            TestDriver.Report($"the cargo pod is undamaged by {VolleysPerSpot} volley(s); shooting from another side");
            return;
        }
        bool stopped = PlayerShip().GetVelocity().Magnitude() < StoppedSpeed;
        if (facing && stopped && gap < FireGap && GameNow - s_lastShot >= ShotInterval)
        {
            s_lastShot = GameNow;
            s_shots++;
            Hud.TargetObject(Require(wreck).GetId(), part);
            Autopilot.Shoot(PlayerShip(), center, -PlayerShip().GetVelocity());
        }
    }

    private static Vector Spot(Solar wreck, in Vector pod)
    {
        Vector up = new(0.0f, 1.0f, 0.0f);
        Vector outward = pod - wreck.GetCenterOfMass();
        if (outward.MagnitudeSquared() < 1.0f)
        {
            outward = PlayerObject().GetPosition() - pod;
        }
        outward.Normalize();
        Vector side = Vector.Cross(outward, up);
        if (side.MagnitudeSquared() < 1.0e-6f)
        {
            side = new Vector(1.0f, 0.0f, 0.0f);
        }
        side.Normalize();
        Vector direction = (s_spots++ % 4) switch
        {
            0 => outward,
            1 => side,
            2 => -side,
            _ => up,
        };
        return pod + direction * SpotGap;
    }

    private static Equip? Mounted(Solar wreck, EquipType types)
    {
        foreach (Equip equip in wreck.EquipManager.Equipment(types))
        {
            if (!equip.IsDestroyed())
            {
                return equip;
            }
        }
        return null;
    }

    private static float PartsHitPoints(Solar wreck)
    {
        float hitPoints = wreck.GetHitPoints();
        CollisionGroupTraverser traverser = new();
        while (wreck.CollisionGroupManager.Traverse(traverser) is CollisionGroupInstance group)
        {
            if (!group.IsDead())
            {
                hitPoints += group.GetHitPoints();
            }
        }
        return hitPoints;
    }

    private static void Loot()
    {
        ClientGameObject? loot = Nearest(ObjectKind.Loot, float.MaxValue,
            @object => (@object.GetPosition() - s_wreckPosition).Magnitude() < WreckLootRange &&
                global::Liberty.Game.Common.Loot.Cast(@object.Link.CommonObject)?.Owner != Player.ShipId);
        if (loot != null)
        {
            s_lootSeen = GameNow;
            if (GameNow - s_phaseStart > LootTime)
            {
                TestDriver.Finish(false, $"loot is left after {LootTime / 1000} seconds " +
                    $"({Player.GetCargoCapacity() - Player.GetCargoSpaceOccupied():F0} of the hold free)");
                return;
            }
            Tractor(loot);
        }
        else if (GameNow - s_lootSeen > NoLootTime)
        {
            TestDriver.Report($"no loot left; {Held() - s_held} unit(s) taken into the hold");
            Routed = false;
            Enter(Phase.FlyBack);
        }
    }

    private static int Held()
    {
        int held = 0;
        foreach (EquipmentItem item in Player.Equipment.Equip)
        {
            if (!item.IsEquipped())
            {
                held += (int)item.Count;
            }
        }
        return held;
    }

    private static float Gap(ClientGameObject @object) =>
        (Require(@object.Link.CommonObject).GetCenterOfMass() - PlayerObject().GetPosition()).Magnitude() -
            Require(@object.Link.CommonObject).GetRadius();

    private static void ReportStatus(ClientGameObject? wreck)
    {
        if (GameNow - s_lastStatus < StatusInterval)
        {
            return;
        }
        s_lastStatus = GameNow;
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
            $"{s_phase}; {(wreck == null ? "no wreck" : $"wreck {Gap(wreck):F0} m")}; {Player.WaypointCount} waypoint(s); " +
            $"{(int)Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior}"));
    }
}
