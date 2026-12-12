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

    private void Close(int answer)
    {
        if (Parent != null)
        {
            Parent.HandleCommand(ControlNotification.ConfirmAnswered, null, answer);
        }
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    private TextControl? _question;

    private WireButtonControl? _yesButton;

    private WireButtonControl? _noButton;

    public override bool Setup(Window3D? parent, object? argument)
    {
        ConfirmSetup? setup = (ConfirmSetup?)argument;
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Vector position = new Vector(-0.018f, 0.0f, -1.0f);
        CreateStatic("Confirm_deleteBox", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
            position + new Vector(0.02f, 0.015f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        _question = CreateText("Confirm_delTxt", setup!.QuestionStyle, position + new Vector(0.025f, 0.05f, 0.0f), null, 0.4f, 0.12f,
            (int)IdsConfirmQuestion, 1, 0, false);
        _question!.Block!.SetWrap(true);
        _question.ReplaceText(setup.Text);
        Vector yesPosition = position - new Vector(0.085f, 0.05f, 0.0f);
        Vector noPosition = position + new Vector(0.13f, -0.05f, 0.0f);
        Vector buttonSize = new Vector(0.09f, 0.021f, 0.0f);
        _yesButton = CreateButton("Confirm_delBtnYes", null, yesPosition, buttonSize, false, 0, 0, 0);
        _noButton = CreateButton("Confirm_delBtnNo", null, noPosition, buttonSize, false, 0, 0, 0);
        CreateText("Confirm_delBtnYesText", "ButtonText", yesPosition, null, 0.27f, 0.03f, (int)ResourceStrings.IdsYes, 1,
            0, false);
        CreateText("Confirm_delBtnNoText", "ButtonText", noPosition, null, 0.27f, 0.03f, (int)ResourceStrings.IdsNo, 1, 0,
            false);
        ZOrder = 110;
        Layer = 7;
        ((Event.IHandler)this).Add(UserCommand.Yes);
        ((Event.IHandler)this).Add(UserCommand.No);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        WindowManager.SetFocus(this);
        WindowManager.ModalCount++;
        return base.Setup(parent, argument);
    }

    public virtual bool Handle(int @event)
    {
        switch (@event)
        {
            case UserCommand.Cancel:
            case UserCommand.No:
                Close(0);
                return true;

            case UserCommand.Enter:
            case UserCommand.Yes:
                Close(1);
                return true;
        }
        return false;
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.EditCancelled || command == ControlNotification.EditEntered)
        {
            HandleMessage((uint)command, sender, value);
        }
        return false;
    }

    public override void ShowAt(Vector offset)
    {
        SetOffset(offset);
        MoveTo(Transform.Translation);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.EditCancelled:
                Handle(UserCommand.Cancel);
                break;

            case ControlNotification.Clicked:
                if (sender == _yesButton)
                {
                    Close(1);
                }
                else if (sender == _noButton)
                {
                    Close(0);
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

    internal const uint IdsConfirmQuestion = 0x4AD;

    public class ConfirmSetup
    {
        public string? Text;

        public string? QuestionStyle;
    }
}
