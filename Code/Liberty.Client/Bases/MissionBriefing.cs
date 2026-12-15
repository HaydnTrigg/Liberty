using System;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class MissionBriefing : GameEnvironment
{
    public override GameEnvironmentKind GetKind()
    {
        return GameEnvironmentKind.MissionBriefing;
    }

    public override void RefreshView(uint width, uint height)
    {
    }

    public bool MapPending = false;

    public StaticControl? ParentWindow;

    public bool OpeningMap = false;

    public bool Done = false;

    public BaseId Base = BaseId.None;

    public bool Inactive = false;

    public static GameEnvironment Get()
    {
        return s_instance;
    }

    public static bool IsOpeningMap()
    {
        return s_instance.OpeningMap;
    }

    public static void SetDone()
    {
        s_instance.Done = true;
    }

    public static void SetBase(BaseId baseId)
    {
        s_instance.Base = baseId;
    }

    internal static MissionBriefing s_instance = new();

    public override void Init()
    {
        MapPending = true;
        OpeningMap = false;
        Done = false;
        Base = BaseId.None;
        Inactive = true;
        ParentWindow = (StaticControl?)
            WindowManager.CreateWindow("BriefingParentWindow", "StaticControl", null, null);
        if (ParentWindow != null)
        {
            ParentWindow.Initialize("Interface\\NeuroNet\\Inventory\\repairblackbox.3db", new Vector(0.0f, 0.0f, 0.0f), null,
                new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            ParentWindow.MoveTo(new Vector(-0.62f, 0.3f, -1.25f));
            ParentWindow.Hide();
        }
    }

    public override void Shutdown()
    {
        if (ParentWindow != null)
        {
            WindowManager.Destroy(ParentWindow);
            ParentWindow = null;
        }
    }

    public override bool Enter(bool skipArrival)
    {
        Inactive = false;
        return true;
    }

    public void Close()
    {
        Inactive = true;
        Done = false;
        MapPending = true;
        Require(ParentWindow).Hide();
        Player.SetBase(BaseId.None);
        NeuroNet.Destroy();
        NeuroNetStoryStar.ClearObjectives();
    }

    public override void Leave()
    {
        if (!MapPending && ParentWindow != null)
        {
            Close();
            Window3D? map = ParentWindow.Child;
            if (map != null)
            {
                map.HandleCommand(WindowCommand.Hide, null, 0);
            }
        }
    }

    public void Draw(float deltaTime)
    {
        Sound.UpdateAll(null, deltaTime);
        if (DisplayManager.BeginScene())
        {
            Intro.ClearScreen(new Rgba(0, 0, 0, 255));
            WindowManager.Draw();
            DisplayManager.EndScene();
            DisplayManager.SwapBuffers();
        }
    }

    public override GameState Update(float deltaTime)
    {
        if (deltaTime == 0.0f || Done)
        {
            Draw(deltaTime);
            if (Done && InterfaceSound.IsPlaying())
            {
                return GameState.None;
            }
        }

        if (Inactive)
        {
            return GameState.None;
        }

        if (MapPending)
        {
            if (ParentWindow == null || Player.GetObjectiveCount() == 0 || Player.GetObjectives() is not MissionObjectives objectives)
            {
                NeuroNetStoryStar.ClearObjectives();
                return GameState.Space;
            }
            StringId stringId = objectives.Text.StringId;
            if (stringId == FormattedStringIds.IdsNone || stringId == FormattedStringIds.IdsSpace)
            {
                NeuroNetStoryStar.ClearObjectives();
                return GameState.Space;
            }

            MapPending = false;
            NeuroNet.Create(false);
            ParentWindow.Show();
            Player.SetBase(Base);
            OpeningMap = true;
            Window3D? map = WindowManager.CreateWindow("NeuroNetNavMap", "NeuroNetNavMap", ParentWindow, null);
            if (map == null)
            {
                OpeningMap = false;
                Close();
                return GameState.Space;
            }
            map.HandleCommand(WindowCommand.Show, null, 0);
            map.Show();
            OpeningMap = false;
            Mouse.SetCursor("arrow", false);
            Mouse.SetEnabled(true);
            Universe.StarSystem? system = Universe.GetSystem(Player.GetSystem());
            if (system != null)
            {
                uint music = system.GetMusic();
                Sound.PlayMusic(new IdString { Id = music }, true, -1.0f);
            }
        }

        Draw(deltaTime);
        if (Done)
        {
            Close();
            return GameState.Space;
        }

        LoadingScreen.Start();
        Mouse.SetEnabled(true);
        return GameState.None;
    }
}
