using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class PageOptions : UIPage.MasterWindow
{
    public PageOptions() : base(null)
    {
        NextState = IntroState.None;
        Preferences = null;
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        base.Setup(parent, null);
        NextState = IntroState.None;
        Preferences = WindowManager.RequireNewWindow<NeuroNetPreferences>("NN_Preferences", "NN_Preferences", null, new PreferencesSetup(InGame: false));
        return true;
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
            if ((OptionsPageButton)value != OptionsPageButton.Back)
            {
                return false;
            }
            NextState = IntroState.Menu;
            return true;
        }
        return command == WindowCommand.ItemDoubleClicked;
    }

    public bool IsDone()
    {
        if (Preferences != null && Preferences.Closed)
        {
            WindowManager.Destroy(Preferences);
            Preferences = null;
            return true;
        }
        return Preferences == null || NextState != IntroState.None;
    }

    public IntroState GetNext()
    {
        if (Preferences == null || Preferences.Closed)
        {
            return IntroState.Menu;
        }
        return NextState;
    }

    public IntroState NextState;

    public NeuroNetPreferences? Preferences;
}
