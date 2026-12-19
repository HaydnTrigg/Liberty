using Liberty.Client.Flight;
using Liberty.Client.Interface;

namespace Liberty.Client.Test;

public static class NewGameRoute
{
    public static readonly TestRoute Route = new() { Name = "newgame", Start = Start, Update = Update };

    internal static void Start()
    {
        Intro.ChooseMenuButton(IntroState.NewGame);
        TestDriver.Report("new game");
    }

    internal static void Update()
    {
        if (ClientMain.CurrentEnvironment == Space.GetEnvironment() && !Space.IsLoading() && Space.GetPlayer() != null)
        {
            TestDriver.Finish(true, null);
        }
    }
}
