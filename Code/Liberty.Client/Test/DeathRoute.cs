using System;
using System.Globalization;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class DeathRoute
{
    public static readonly TestRoute Route = new() { Name = "death-run", SkipsMenu = true, Start = Start, Update = Update };

    private const float RunUpGap = 1500.0f;
    private const ulong StallTime = 1000, LegTime = 8000, StatusInterval = 5000, DeathViewTime = 3000;

    private static string s_death = "";
    private static ObjectId s_target;
    private static Vector s_point, s_goal;
    private static float s_radius;
    private static bool s_launch, s_backing;
    private static ulong s_moving, s_legStart, s_lastStatus, s_diedAt;
    private static readonly Random s_random = new(1);

    private static void Start()
    {
        s_death = Environment.GetEnvironmentVariable("LIBERTY_TEST_DEATH") ?? "";
        ReadPosition("LIBERTY_TEST_POINT", out s_point);
        float.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_RADIUS"), CultureInfo.InvariantCulture, out s_radius);
        string? target = Environment.GetEnvironmentVariable("LIBERTY_TEST_TARGET");
        s_target = string.IsNullOrEmpty(target) ? ObjectId.None : ObjectId.FromNickname(target);
        s_launch = Player.IsDocked();
        s_goal = s_point;
    }

    private static void Update()
    {
        if (TestDriver.Died)
        {
            if (s_diedAt == 0)
            {
                s_diedAt = GameNow;
                TestDriver.Report("the ship is destroyed");
            }
            else if (GameNow - s_diedAt > DeathViewTime)
            {
                TestDriver.Finish(true, null);
            }
            return;
        }
        if (s_launch)
        {
            TestDriver.LaunchAndFly();
            s_launch = !TestDriver.InControlInSpace();
            return;
        }
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        Ship ship = PlayerShip();
        if (GameNow - s_lastStatus >= StatusInterval)
        {
            s_lastStatus = GameNow;
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                $"{s_death}; hull {ship.GetHitPoints():F0}; {(s_point - PlayerObject().GetPosition()).Magnitude():F0} m from the point"));
        }
        switch (s_death)
        {
            case "fly":
                FlyAt(s_point);
                break;
            case "ram":
                Ram(ship);
                break;
            case "roam":
                Roam();
                break;
            default:
                PlayerControls.SetThrottle(0.0f);
                break;
        }
    }

    private static void FlyAt(in Vector point)
    {
        if (Face(point))
        {
            PlayerControls.SetThrottle(1.0f);
            PlayerControls.SetCruise(true);
        }
    }

    private static void Ram(Ship ship)
    {
        if (ObjectDatabase.FindById(s_target, ObjectKind.Solar) is not { } target)
        {
            TestDriver.Finish(false, "the object to ram is not in the system");
            return;
        }
        Vector center = Require(target.Link.CommonObject).GetCenterOfMass();
        Vector away = PlayerObject().GetPosition() - center;
        float gap = away.Magnitude() - Require(target.Link.CommonObject).GetRadius();
        if (ship.GetVelocity().Magnitude() > 20.0f || s_moving == 0)
        {
            s_moving = GameNow;
        }
        if (s_backing ? gap > RunUpGap : GameNow - s_moving > StallTime)
        {
            s_backing = !s_backing;
            s_moving = GameNow;
            LastOrder = 0;
        }
        FlyAt(s_backing ? center + away * ((Require(target.Link.CommonObject).GetRadius() + RunUpGap * 2.0f) / away.Magnitude()) : center);
    }

    private static void Roam()
    {
        if (GameNow - s_legStart > LegTime || (s_goal - PlayerObject().GetPosition()).Magnitude() < 300.0f)
        {
            s_legStart = GameNow;
            LastOrder = 0;
            s_goal = s_point + new Vector(Offset(), Offset() * 0.2f, Offset());
        }
        FlyAt(s_goal);

        static float Offset() => ((float)s_random.NextDouble() * 1.4f - 0.7f) * s_radius;
    }
}
