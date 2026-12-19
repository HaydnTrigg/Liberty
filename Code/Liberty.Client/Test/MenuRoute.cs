namespace Liberty.Client.Test;

public static class MenuRoute
{
    public static readonly TestRoute Route = new() { Name = "menu", Start = Start, Update = null };

    internal static void Start() => TestDriver.Finish(true, null);
}
