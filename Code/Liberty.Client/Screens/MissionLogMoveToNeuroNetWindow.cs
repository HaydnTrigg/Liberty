using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class MissionLogMoveToNeuroNetWindow : WindowControl, IButtonMover
{
    protected ButtonControl? Star;

    public ButtonMoverState ButtonMoverState { get; } = new();

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Star = CreateButtonControl("DummyMissionLog", "interface\\NeuroNet\\icons\\NN_storystar.3db", null, null,
            null, NeuroNetStoryStar.s_starInCorner, null, zero, false, false, StringId.None, StringId.None, UserCommand.None);
        ((IButtonMover)this).Begin(0.3f);
        ((IButtonMover)this).Add(Star, NeuroNetStoryStar.s_starInCorner, NeuroNetStoryStar.s_starOnBar);
        SetOffset(zero);
        return base.Setup(parent, setup);
    }

    public override void Update()
    {
        if (!((IButtonMover)this).IsActive())
        {
            WindowManager.Destroy(this);
            return;
        }

        UpdateOwn();
        ((IButtonMover)this).UpdateMoves();
    }
}
