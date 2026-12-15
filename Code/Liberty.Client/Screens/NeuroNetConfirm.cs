using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetConfirm : WindowControl, Event.IHandler
{
    protected override void Destruct()
    {
        WindowManager.ModalCount--;
        WindowManager.SetFocus(null);
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    private void Close(bool yes)
    {
        if (Parent != null)
        {
            Parent.HandleCommand(yes ? WindowCommand.ConfirmAccepted : WindowCommand.ConfirmDeclined, null, 0);
        }
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    private TextControl? _question;

    private WireButtonControl? _yesButton;

    private WireButtonControl? _noButton;

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        ConfirmSetup confirm = RequireSetup<ConfirmSetup>(setup);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Vector position = new Vector(-0.018f, 0.0f, -1.0f);
        CreateStatic("Confirm_deleteBox", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
            position + new Vector(0.02f, 0.015f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        _question = CreateText("Confirm_delTxt", confirm.QuestionStyle, position + new Vector(0.025f, 0.05f, 0.0f), null, 0.4f, 0.12f,
            ResourceStrings.IdsAcceptButton, TextAlignment.Center, StringId.None, false);
        _question.Block.SetWrap(true);
        _question.ReplaceText(confirm.Text);
        Vector yesPosition = position - new Vector(0.085f, 0.05f, 0.0f);
        Vector noPosition = position + new Vector(0.13f, -0.05f, 0.0f);
        Vector buttonSize = new Vector(0.09f, 0.021f, 0.0f);
        _yesButton = CreateButton("Confirm_delBtnYes", null, yesPosition, buttonSize, false, StringId.None, UserCommand.None);
        _noButton = CreateButton("Confirm_delBtnNo", null, noPosition, buttonSize, false, StringId.None, UserCommand.None);
        CreateText("Confirm_delBtnYesText", "ButtonText", yesPosition, null, 0.27f, 0.03f, ResourceStrings.IdsYes, TextAlignment.Center,
            StringId.None, false);
        CreateText("Confirm_delBtnNoText", "ButtonText", noPosition, null, 0.27f, 0.03f, ResourceStrings.IdsNo, TextAlignment.Center, StringId.None,
            false);
        ZOrder = GeneralDialogs.DialogZOrder;
        Layer = NeuroNet.TopLayer;
        ((Event.IHandler)this).Add(UserCommand.Yes);
        ((Event.IHandler)this).Add(UserCommand.No);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        WindowManager.SetFocus(this);
        WindowManager.ModalCount++;
        return base.Setup(parent, setup);
    }

    public virtual bool Handle(UserCommand @event)
    {
        switch (@event)
        {
            case UserCommand.Cancel:
            case UserCommand.No:
                Close(false);
                return true;

            case UserCommand.Enter:
            case UserCommand.Yes:
                Close(true);
                return true;
        }
        return false;
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.EditCancelled)
        {
            Handle(UserCommand.Cancel);
        }
        return false;
    }

    public override void ShowAt(Vector offset)
    {
        SetOffset(offset);
        MoveTo(Transform.Translation);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
                if (sender == _yesButton)
                {
                    Close(true);
                }
                else if (sender == _noButton)
                {
                    Close(false);
                }
                else
                {
                    GameLog.Error("Invalid button in confirmation dialog");
                }
                break;
        }
        return false;
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        base.Draw();
    }

    public class ConfirmSetup : IWindowSetup
    {
        public required string Text;

        public required string QuestionStyle;
    }
}
