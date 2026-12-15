using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetNetworkOperation : WindowControl, Event.IHandler
{
    public NeuroNetNetworkOperation()
    {
        FrameTiming.Pause();
        WindowManager.ModalCount++;
    }

    protected override void Destruct()
    {
        WindowManager.ModalCount--;
        WindowManager.SetFocus(null);
        KeyMap.RemoveHandler(this);
        FrameTiming.Unpause();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Mouse.SetCursor("Arrow", false);
        CreateStatic("ExitFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp", new Vector(0.0f, 0.0f, -1.0f),
            null, GeneralDialogs.s_origin, false, false, false, true, true, false, 0);
        Text = CreateText("ExitText", "Normal", new Vector(0.0f, 0.059f, -1.0f), null, 0.36f, 0.03f, GeneralDialogs.IdsNetworkOperation, TextAlignment.Center, StringId.None, false);
        Text.Block.SetWrap(true);
        ZOrder = GeneralDialogs.DialogZOrder;
        Layer = GeneralDialogs.DialogLayer;
        MouseShownBeforePause = NeuroNetPause.Suspend();
        WindowManager.SetFocus(this);
        KeyMap.PushHandler(this);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        return base.Setup(parent, setup);
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        base.Draw();
    }

    public override bool OnKey(int key, in WindowKey state)
    {
        if (!state.Down && key == VirtualKeys.Escape)
        {
            Close();
            return true;
        }
        return false;
    }

    public override void ShowAt(Vector offset)
    {
        GeneralDialogs.ShowDialogAt(this, offset);
    }

    public virtual bool Handle(UserCommand @event)
    {
        switch (@event)
        {
            case UserCommand.Cancel:
                Close();
                return true;
            case UserCommand.Enter:
                return true;
        }
        return false;
    }

    public void Close()
    {
        NeuroNetPause.Resume(MouseShownBeforePause);
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    public bool MouseShownBeforePause;

    public TextControl? Text;
}
