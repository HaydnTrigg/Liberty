using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Content.Bases;

namespace Liberty.Client.Test;

public static class StorySceneRoute
{
    public static readonly TestRoute Route = new() { Name = "story-scene", Start = Start, Update = Update };

    internal const ulong SceneTime = 15000;

    internal static ulong s_entered;

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
    }

    internal static void Update()
    {
        if (!Player.IsDocked())
        {
            return;
        }
        ulong now = Autopilot.GameNow;
        if (s_entered == 0)
        {
            s_entered = now;
            TestDriver.Report("in the base");
        }

        BaseInfo? @base = BaseInfo.Find(Player.GetBase());
        int scenes = @base != null ? @base.RunningScenes.Count : 0;
        if (scenes > 0 && Letterbox.IsOn())
        {
            TestDriver.Report($"{scenes} scene(s) running, the letterbox on");
            TestDriver.Finish(true, null);
        }
        else if (now - s_entered > SceneTime)
        {
            TestDriver.Finish(false, $"no scene started ({scenes} running, letterbox {(Letterbox.IsOn() ? "on" : "off")})");
        }
    }
}
