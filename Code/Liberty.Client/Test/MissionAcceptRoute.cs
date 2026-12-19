namespace Liberty.Client.Test;

public static class MissionAcceptRoute
{
    public static readonly TestRoute Route = new() { Name = "mission-accept", Start = Start, Update = Update };

    public static readonly TestRoute Multiplayer = new() { Name = "mp-mission", Start = StartMultiplayer, Update = UpdateMultiplayer };

    internal static bool s_joined;

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
    }

    internal static void Update()
    {
        if (MissionTest.AcceptFirstJob())
        {
            TestDriver.Finish(true, null);
        }
    }

    internal static void StartMultiplayer()
    {
    }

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
        else
        {
            Update();
        }
    }
}
