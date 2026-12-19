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

    public override void Delete()
    {
        WindowManager.ModalCount--;
        WindowManager.SetFocus(null);
        KeyMap.RemoveHandler(this);
        FrameTiming.Unpause();
        Event.IHandler.Destruct(this);
        base.Delete();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Mouse.SetCursor("Arrow", false);
        CreateStatic("Frame", "Interface\\NeuroNet\\errorexplanation.cmp", new Vector(0.0f, 0.0f, -1.7f), null,
            GeneralDialogs.s_origin, false, false, false, true, true, false, 0);
        Text = CreateText("Text", "SubHeader", new Vector(0.0f, 0.0f, -1.0f), null, 0.53f, 0.1335f, StringId.None, TextAlignment.Center, StringId.None,
            false);
        Text.Block.SetWrap(true);
        OkButton = CreateButton("ErrorOkayButton", "ui_select_item", new Vector(-0.012f, -0.075f, -1.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, StringId.None, UserCommand.None);
        CreateText("ErrorOkayText", "ButtonText", new Vector(-0.023f, -0.09f, -1.0f), null, 0.158f,
            0.06f, ResourceStrings.IdsOk, TextAlignment.Center, StringId.None, false);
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

    public override bool OnKey(VirtualKey key, in WindowKey state)
    {
        if (state.Down && (key == VirtualKey.Escape || key == VirtualKey.Return))
        {
            Close();
            return true;
        }
        return false;
    }

    public override void ShowAt(Vector offset) => GeneralDialogs.ShowDialogAt(this, offset);

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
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

    public virtual bool Handle(UserCommand @event)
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
        Parent?.HandleCommand(WindowCommand.ConfirmDeclined, null, 0);
        NeuroNetPause.Resume(MouseShownBeforePause);
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    public bool MouseShownBeforePause;

    public TextControl? Text;

    public WireButtonControl? OkButton;
}
