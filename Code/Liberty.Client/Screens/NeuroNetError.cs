using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetError : WindowControl, Event.IHandler
{
    public NeuroNetError()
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

    public override bool Setup(Window3D? parent, object? argument)
    {
        Mouse.SetCursor("Arrow", false);
        CreateStatic("Frame", "Interface\\NeuroNet\\errorexplanation.cmp", new Vector(0.0f, 0.0f, -1.7f), null,
            GeneralDialogs.s_origin, false, false, false, true, true, false, 0);
        Text = CreateText("Text", "SubHeader", new Vector(0.0f, 0.0f, -1.0f), null, 0.53f, 0.1335f, 0, 1, 0,
            false);
        Text!.Block!.SetWrap(true);
        OkButton = CreateButton("ErrorOkayButton", "ui_select_item", new Vector(-0.012f, -0.075f, -1.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, 0, 0, 0);
        CreateText("ErrorOkayText", "ButtonText", new Vector(-0.023f, -0.09f, -1.0f), null, 0.158f,
            0.06f, (int)ResourceStrings.IdsOk, 1, 0, false);
        ZOrder = GeneralDialogs.DialogZOrder;
        Layer = GeneralDialogs.DialogLayer;
        MouseShownBeforePause = NeuroNetPause.Suspend();
        WindowManager.SetFocus(this);
        KeyMap.PushHandler(this);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        return base.Setup(parent, argument);
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        base.Draw();
    }

    public override bool OnKey(int key, in WindowKey state)
    {
        if (state.Down && (key == VirtualKeys.Escape || key == VirtualKeys.Return))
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

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
                if (sender == OkButton)
                {
                    Close();
                }
                break;
        }
        return false;
    }

    public virtual bool Handle(int @event)
    {
        switch (@event)
        {
            case UserCommand.Cancel:
            case UserCommand.Enter:
                Close();
                return true;
        }
        return false;
    }

    public void Close()
    {
        if (Parent != null)
        {
            Parent.HandleCommand(ControlNotification.ConfirmAnswered, null, 0);
        }
        NeuroNetPause.Resume(MouseShownBeforePause);
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    public bool MouseShownBeforePause;

    public TextControl? Text;

    public WireButtonControl? OkButton;
}
