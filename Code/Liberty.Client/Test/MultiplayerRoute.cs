namespace Liberty.Client.Test;

public static class MultiplayerRoute
{
    public static readonly TestRoute Route = new() { Name = "multiplayer", Start = Start, Update = Update };

    internal static bool s_joined;

    internal static void Start()
    {
    }

    internal static void Update()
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
        else if (TestDriver.LaunchAndFly())
        {
            TestDriver.Finish(true, null);
        }
    }
}
