using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class FriendlyFireRoute
{
    public static readonly TestRoute Route = new() { Name = "friendly-fire", SkipsMenu = true, Start = Start, Update = Update };

    private const float ShotGap = 400.0f, CloseGap = 150.0f, GotoGap = 2000.0f;
    private const float Reach = 1500.0f;
    private const float FireReach = 2000.0f;
    private const float InFront = 0.7f;
    private const ulong DisruptorInterval = 1500, MissileTime = 20000, AttackTime = 240000, StatusInterval = 5000;
    private const int MostDisruptors = 8;

    private static readonly HashSet<ObjectId> s_shotAt = [];
    private static string s_weapon = "";
    private static ObjectId s_target;
    private static bool s_launched;
    private static int s_shots;
    private static ulong s_start, s_lastShot, s_lastStatus;

    private static void Start()
    {
        s_weapon = Environment.GetEnvironmentVariable("LIBERTY_TEST_WEAPON") ?? "";
        string? target = Environment.GetEnvironmentVariable("LIBERTY_TEST_TARGET");
        s_target = string.IsNullOrEmpty(target) ? ObjectId.None : ObjectId.FromNickname(target);
        if (s_weapon == "disruptor")
        {
            Patrol.Start();
        }
    }

    private static void Update()
    {
        if (!s_launched)
        {
            s_launched = TestDriver.LaunchAndFly();
            s_start = GameNow;
            return;
        }
        TestDriver.GunAim = null;
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        Protect();
        ClientGameObject player = PlayerObject();
        if (s_weapon == "disruptor")
        {
            Disrupt(player);
            return;
        }
        ClientGameObject? target = ObjectDatabase.FindById(s_target, ObjectKind.Any);
        if (target != null && NeuroNet.GetStanding(player, target) == Standing.Hostile)
        {
            if (s_shots == 0)
            {
                TestDriver.Finish(false, "the target was hostile before it was attacked");
                return;
            }
            TestDriver.Report($"the target turned hostile after {s_shots} shot(s) of {s_weapon}");
            TestDriver.Finish(true, null);
            return;
        }
        if (GameNow - s_start > AttackTime)
        {
            TestDriver.Finish(false, $"the target did not turn hostile in {AttackTime / 1000} seconds ({s_shots} shot(s))");
            return;
        }
        if (s_weapon == "missile" && s_shots > 0 && GameNow - s_lastShot > MissileTime)
        {
            TestDriver.Finish(false, $"the target did not turn hostile after {s_shots} shot(s) of {s_weapon}");
            return;
        }
        if (target == null)
        {
            PlayerControls.SetThrottle(1.0f);
            return;
        }

        float gap = (target.GetPosition() - player.GetPosition()).Magnitude() - Require(target.Link.CommonObject).GetRadius();
        if (GameNow - s_lastStatus >= StatusInterval)
        {
            s_lastStatus = GameNow;
            TestDriver.Report($"the target is {gap:F0} m away; {s_shots} shot(s)");
        }
        if (gap > GotoGap)
        {
            Order(target.GetId(), UserCommand.ManeuverGoto, BehaviorType.Goto);
            return;
        }
        gap = Approach(target, CloseGap, out Vector center, out bool facing);
        TestDriver.GunAim = center;
        if (!facing || gap > ShotGap)
        {
            return;
        }
        Ship ship = PlayerShip();
        switch (s_weapon)
        {
            case "guns":
                s_shots++;
                s_lastShot = GameNow;
                Autopilot.Shoot(ship, center, default);
                break;
            case "missile" when s_shots == 0:
                if (FireLaunchers(ship, center, false, out _) > 0)
                {
                    s_shots++;
                    s_lastShot = GameNow;
                    TestDriver.Report($"launched a {s_weapon}");
                }
                break;
        }
    }

    private static void Disrupt(ClientGameObject player)
    {
        foreach (ObjectId shot in s_shotAt)
        {
            if (ObjectDatabase.FindById(shot, ObjectKind.Ship) is ClientGameObject hit && NeuroNet.GetStanding(player, hit) == Standing.Hostile)
            {
                TestDriver.Report($"the target turned hostile after {s_shots} shot(s) of {s_weapon}");
                TestDriver.Finish(true, null);
                return;
            }
        }
        if (GameNow - s_start > AttackTime || s_shots >= MostDisruptors && GameNow - s_lastShot > MissileTime)
        {
            TestDriver.Finish(false, $"no ship turned hostile after {s_shots} shot(s) of {s_weapon}");
            return;
        }
        bool Wanted(ClientGameObject @object) => NeuroNet.GetStanding(player, @object) != Standing.Hostile && !InLane(@object);
        ClientGameObject? target = ObjectDatabase.FindById(s_target, ObjectKind.Ship);
        if (target == null || !Wanted(target) || (target.GetPosition() - player.GetPosition()).Magnitude() > FireReach)
        {
            target = Nearest(ObjectKind.Ship, Reach, Wanted);
            s_target = (target?.GetId() ?? ObjectId.None);
        }
        if (target == null || InGate && Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock)
        {
            Patrol.Fly();
            return;
        }
        Routed = false;
        Approach(target, CloseGap, out Vector center, out _);
        Ship ship = PlayerShip();
        if (ship.GetTarget()?.GetId() != target.GetId())
        {
            Hud.TargetObject(target.GetId(), 0);
        }
        Vector toTarget = center - player.GetPosition();
        if (s_shots < MostDisruptors && GameNow - s_lastShot >= DisruptorInterval &&
            Vector.Dot(-ship.GetOrientation().GetK(), toTarget) > InFront * toTarget.Magnitude() &&
            FireLaunchers(ship, center, true, out _) > 0)
        {
            s_shots++;
            s_lastShot = GameNow;
            s_shotAt.Add(target.GetId());
            TestDriver.Report($"launched a {s_weapon}");
        }
    }

    private static bool InLane(ClientGameObject @object) => Ship.Cast(@object)?.UsingTradelane == true;
}
