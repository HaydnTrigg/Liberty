using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Game.Server.Space;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class DockingRoute
{
    public static readonly TestRoute Route = new() { Name = "docking", SkipsMenu = true, Start = Start, Update = Update };

    private const ulong StatusInterval = 10000;

    private const double BaseWait = 1.0;

    private static double s_landedTime;
    private static Destination s_base;
    private static ulong s_lastStatus;

    private static void Start()
    {
        if (!Destination.TryRead(out s_base))
        {
            TestDriver.Finish(false, "the base is not set");
        }
        ProtectFromLaunch();
    }

    private static void Update()
    {
        if (Dock(s_base))
        {
            TestDriver.Finish(true, null);
        }
    }

    internal static bool Dock(in Destination place)
    {
        if (TestDriver.IdleInBase())
        {
            if (s_landedTime == 0)
            {
                s_landedTime = Timing.GetGlobalTime();
                TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"in the base, waiting {BaseWait} seconds"));
            }
            return Timing.GetGlobalTime() - s_landedTime >= BaseWait;
        }
        if (TestDriver.Died)
        {
            TestDriver.Finish(false, "the ship was destroyed on the way to the base");
            return false;
        }
        if (!TestDriver.InControlInSpace())
        {
            return false;
        }
        Protect();
        if (Stuck())
        {
            TestDriver.Finish(false, "the ship has stopped moving on the way to the base");
            return false;
        }
        if (GameNow - s_lastStatus >= StatusInterval)
        {
            s_lastStatus = GameNow;
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                $"docking with the base; {(int)Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior}, {(place.Position - PlayerObject().GetPosition()).Magnitude():F0} m away"));
        }
        DockAt(place.Dock, ObjectDatabase.FindById(place.Dock, ObjectKind.Solar));
        return false;
    }
}
