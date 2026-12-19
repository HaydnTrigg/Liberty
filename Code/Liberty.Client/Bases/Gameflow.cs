using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class Gameflow : GameEnvironment
{
    public override GameEnvironmentKind GetKind() => GameEnvironmentKind.Base;

    public bool EnterPending;

    public bool Entered;

    public bool SkipArrival;

    public override void Init()
    {
        BaseSupport.Startup();
        EnterPending = false;
        Entered = false;
    }

    public override void Shutdown() => BaseSupport.Shutdown();

    public override bool Enter(bool skipArrival)
    {
        EnterPending = true;
        Entered = false;
        SkipArrival = skipArrival;
        return true;
    }

    public override void Leave()
    {
        BaseSupport.LeaveBase();
        NeuroNet.Destroy();
        EnterPending = false;
    }

    public override GameState Update(float deltaTime)
    {
        if (EnterPending)
        {
            EnterPending = false;
            LoadingProgress.Refresh();
            NeuroNet.Create(true);
            LoadingProgress.Refresh();

            BaseId @base = Player.GetBase();
            RoomId location = Player.Location;
            if (!GameMode.IsSinglePlayer() && location != RoomId.None)
            {
                Log.Error(
                    $"Invalid non-empty location {location} in multiplayer");
                location = RoomId.None;
            }

            if (@base.IsValid)
            {
                BaseSupport.EnterBase(@base, location, SkipArrival);
            }
            LoadingProgress.Refresh();
            Entered = true;

            if (!GameMode.IsSinglePlayer() && !ClientMain.ReturnToIntro)
            {
                Chat.ShowMessageWindow(true);
            }
            LoadingProgress.Refresh();
        }

        if (!ClientMain.ReturnToIntro && Entered)
        {
            return BaseSupport.Frame();
        }

        Intro.ClearScreen(new Rgba(0, 0, 0, 255));
        if (DisplayManager.BeginScene())
        {
            if (!ClientMain.ReturnToIntro)
            {
                WindowManager.Draw();
            }
            DisplayManager.EndScene();
            DisplayManager.SwapBuffers();
        }

        LoadingScreen.Start();
        return GameState.None;
    }

    public override void RefreshView(uint width, uint height) => BaseSupport.RefreshView();

    internal static readonly Gameflow s_instance = new();

    public static GameEnvironment Get() => s_instance;
}
