using System;
using System.Collections.Generic;

namespace Liberty.Client.Test;

internal static class RouteSteps
{
    public static TestRoute Route(string name, Func<IEnumerable<Func<bool>>> script)
    {
        IEnumerator<Func<bool>>? steps = null;
        return new()
        {
            Name = name,
            Start = () =>
            {
                steps = script().GetEnumerator();
                Step(steps);
            },
            Update = () => Step(steps),
        };
    }

    private static void Step(IEnumerator<Func<bool>>? steps)
    {
        if (steps != null && (steps.Current == null || steps.Current()) && !TestDriver.s_done && !steps.MoveNext())
        {
            TestDriver.Finish(false, "the route ended without passing");
        }
    }

    public static Func<bool> Wait(ulong time)
    {
        ulong start = Autopilot.GameNow;
        return () => Autopilot.GameNow - start > time;
    }

    public static Func<bool> Until(Func<bool> done, ulong time, string why) => Until(done, time, () => why);

    public static Func<bool> Until(Func<bool> done, ulong time, Func<string> why)
    {
        ulong start = Autopilot.GameNow;
        return () => done() || Autopilot.GameNow - start > time && Failed(why());
    }

    public static Func<bool> Fail(string why) => () => Failed(why);

    private static bool Failed(string why)
    {
        TestDriver.Finish(false, why);
        return false;
    }

    public static IEnumerable<Func<bool>> JoinServer()
    {
        yield return TestDriver.FindServer;
        if (TestDriver.JoinServer())
        {
            TestDriver.Report("character started");
        }
    }
}
