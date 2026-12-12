using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class PageOptions : UIPage.MasterWindow
{
    public PageOptions() : base(null)
    {
        NextState = Intro.None;
        Preferences = null;
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        base.Setup(parent, 0);
        NextState = Intro.None;
        Preferences = (NeuroNetPreferences?)WindowManager.CreateWindow("NN_Preferences", "NN_Preferences", null, 1).AsControl();
        return true;
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
            if (value != ControlNotification.TextMessageButtonBack)
            {
                return false;
            }
            NextState = Intro.Menu;
            return true;
        }
        return command == ControlNotification.ListBoxDoubleClicked;
    }

    public bool IsDone()
    {
        if (Preferences != null && Preferences.Closed)
        {
            WindowManager.Destroy(Preferences);
            Preferences = null;
            return true;
        }
        return Preferences == null || NextState != Intro.None;
    }

    public int GetNext()
    {
        if (Preferences == null || Preferences.Closed)
        {
            return Intro.Menu;
        }
        return NextState;
    }

    public int NextState;

    public NeuroNetPreferences? Preferences;
}
