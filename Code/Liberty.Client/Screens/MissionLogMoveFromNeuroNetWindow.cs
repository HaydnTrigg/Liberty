using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class MissionLogMoveFromNeuroNetWindow : MissionLogMoveToNeuroNetWindow
{
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Star = CreateButtonControl("DummyMissionLog", "interface\\NeuroNet\\icons\\NN_storystar.3db", null, null,
            null, NeuroNetStoryStar.s_starOnBar, null, zero, false, false, StringId.None, StringId.None, UserCommand.None);
        ((IButtonMover)this).Begin(0.2f);
        ((IButtonMover)this).Add(Star, NeuroNetStoryStar.s_starOnBar, NeuroNetStoryStar.s_starInCorner);
        SetOffset(zero);
        return SetupOwn(parent);
    }
}
