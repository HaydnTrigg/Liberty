using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common;

namespace Liberty.Client.Screens;

public class NeuroNetPrompt : WindowControl, Event.IHandler
{
    public NeuroNetPrompt()
    {
        WindowManager.ModalCount++;
    }

    protected override void Destruct()
    {
        WindowManager.ModalCount--;
        WindowManager.SetFocus(null);
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        if (!base.Setup(parent, null))
        {
            return false;
        }

        Mouse.SetCursor("Arrow", false);
        Kind = RequireSetup<PromptSetup>(setup).Kind;
        CreateStatic("PromptFrame", "Interface\\NeuroNet\\errorexplanation.cmp", new Vector(0.0f, 0.0f, -1.7f),
            null, GeneralDialogs.s_origin, false, false, false, true, true, false, 0);
        Text = CreateRichText("PromptText", GeneralDialogs.PromptTextWidth, GeneralDialogs.PromptTextHeight,
            new Vector(GeneralDialogs.PromptTextX, GeneralDialogs.PromptTextY, -1.0f), true);

        if (Kind == PromptKind.TextEntry)
        {
            EditBox = (RichTextEditWindow?)WindowManager.CreateWindow("PromptEdit", "RichTextEditWin", this, null);
        }
        if (EditBox != null)
        {
            EditBox.SetSize(GeneralDialogs.PromptEditWidth, GeneralDialogs.PromptEditHeight);
            EditBox.SetPosition(new Vector(GeneralDialogs.PromptEditX, GeneralDialogs.PromptEditY, -1.0f));
            EditBox.SetOutline(false);
            EditBox.SetPassword(true);
            EditBox.SetUseStyle(true);
            EditBox.SetIme(false);
            EditBox.GetStyle().Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
            RenderDisplayList prefix = EditBox.GetPrefix();
            prefix.Nodes.Clear();
            prefix.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            prefix.Nodes.Add(new RdlEntry(new TextSpanNode(" ", -1)));
            EditBox.Rebuild();
            EditBox.Focus();
        }

        StringId firstTip = Kind == PromptKind.TextEntry ? GeneralDialogs.IdsOkTip : StringId.None;

        Vector buttonSize = new Vector(0.05f, 0.017f, 0.0f);
        if (Kind == PromptKind.TextEntry)
        {
            FirstButton = CreateRichTextButton("PromptOk", "ui_select_item", new Vector(0.0f, -0.065f, -1.0f), buttonSize,
                false, firstTip, ResourceStrings.IdsOk, UserCommand.None);
        }
        else if (Kind == PromptKind.YesNo || Kind == PromptKind.Choice)
        {
            bool yesNo = Kind == PromptKind.YesNo;
            FirstButton = CreateRichTextButton("PromptYes", "ui_select_item", new Vector(-0.07f, -0.065f, -1.0f),
                buttonSize, false, firstTip, yesNo ? ResourceStrings.IdsYes : StringId.None, UserCommand.None);
            SecondButton = CreateRichTextButton("PromptNo", "ui_select_item", new Vector(0.07f, -0.065f, -1.0f),
                buttonSize, false, StringId.None, yesNo ? ResourceStrings.IdsNo : StringId.None, UserCommand.None);
        }

        CloseButton = CreateButtonControl("PromptExit", "Interface\\NeuroNet\\Inventory\\X.3db", null,
            "ui_select_item", null, new Vector(0.345f, 0.105f, -1.0f), null, new Vector(0.02f, 0.02f, 0.0f), false,
            false, StringId.None, StringId.None, UserCommand.None);
        ZOrder = GeneralDialogs.DialogZOrder;
        Layer = GeneralDialogs.DialogLayer;
        switch (Kind)
        {
            case PromptKind.YesNo:
                ((Event.IHandler)this).Add(UserCommand.Yes);
                ((Event.IHandler)this).Add(UserCommand.No);
                ((Event.IHandler)this).Add(UserCommand.Cancel);
                break;
            case PromptKind.Choice:
                ((Event.IHandler)this).Add(UserCommand.Cancel);
                break;
        }
        WindowManager.SetFocus(this);
        return true;
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        base.Draw();
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        switch (command)
        {
            case WindowCommand.EditEntered:
                Close(PromptAnswer.Yes);
                return true;
            case WindowCommand.EditCancelled:
                Close(PromptAnswer.No);
                return true;
        }
        return base.HandleCommand(command, sender, value);
    }

    public override void ShowAt(Vector offset)
    {
        GeneralDialogs.ShowDialogAt(this, offset);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
                if (sender == CloseButton)
                {
                    Close(PromptAnswer.No);
                }
                else if (sender == SecondButton)
                {
                    Close(Kind == PromptKind.Choice ? PromptAnswer.SecondChoice : PromptAnswer.No);
                }
                else if (sender == FirstButton)
                {
                    Close(Kind == PromptKind.Choice ? PromptAnswer.FirstChoice : PromptAnswer.Yes);
                }
                break;
        }
        return false;
    }

    public virtual bool Handle(UserCommand @event)
    {
        switch (@event)
        {
            case UserCommand.Yes:
                Close(PromptAnswer.Yes);
                return true;
            case UserCommand.Cancel:
            case UserCommand.No:
                Close(PromptAnswer.No);
                return true;
        }
        return false;
    }

    public void SetText(StringId ids, TextStyle style)
    {
        if (Text != null && ids != StringId.None)
        {
            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new StyleNode(style)));
            if (RichText.ReadInfocard(ids, list))
            {
                Text.Clear();
                Text.Append(list);
            }
            list.Delete();
        }
    }

    public void SetText(RenderDisplayList list, TextStyle style)
    {
        if (Text != null)
        {
            Text.Clear();
            Text.Append(new StyleNode(style));
            Text.Append(list);
        }
    }

    public void SetChoice(int choiceIndex, RenderDisplayList list)
    {
        RichTextWireButtonControl? button = choiceIndex == 0 ? FirstButton : choiceIndex == 1 ? SecondButton : null;
        if (button == null)
        {
            return;
        }
        RichTextWindow buttonText = button.RequiredRichText;
        buttonText.Clear();
        buttonText.Append(new StyleNode(TextStyle.Button));
        buttonText.Append(new JustifyNode(TextJustify.Center));
        buttonText.Append(list);
    }

    public void Close(PromptAnswer answer)
    {
        if (EditBox != null && EnteredText != null)
        {
            string enteredText = "";
            EditBox.GetText(ref enteredText, 1024);
            EnteredText.Clear().Append(enteredText);
        }
        if (Answer != null)
        {
            Answer.Value = answer;
        }
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    public global::System.Runtime.CompilerServices.StrongBox<PromptAnswer>? Answer = null;

    public global::System.Text.StringBuilder? EnteredText = null;

    public PromptKind Kind = PromptKind.TextEntry;

    public RichTextWindow? Text;

    public RichTextEditWindow? EditBox;

    public ButtonControl? CloseButton;

    public RichTextWireButtonControl? SecondButton;

    public RichTextWireButtonControl? FirstButton;
}
