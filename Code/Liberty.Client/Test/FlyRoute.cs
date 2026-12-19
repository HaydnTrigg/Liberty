namespace Liberty.Client.Test;

public static class FlyRoute
{
    public static readonly TestRoute Route = new() { Name = "fly", Start = Start, Update = Update };

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
    }

    internal static void Update()
    {
        if (TestDriver.LaunchAndFly())
        {
            TestDriver.Finish(true, null);
        }
    }
}
