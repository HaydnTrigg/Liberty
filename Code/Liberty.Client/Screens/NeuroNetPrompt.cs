using Liberty.Client.Common;
using Liberty.Client.Interface;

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

    public override bool Setup(Window3D? parent, object? argument)
    {
        if (!base.Setup(parent, 0))
        {
            return false;
        }

        Mouse.SetCursor("Arrow", false);
        Kind = (int)argument!;
        CreateStatic("PromptFrame", "Interface\\NeuroNet\\errorexplanation.cmp", new Vector(0.0f, 0.0f, -1.7f),
            null, GeneralDialogs.s_origin, false, false, false, true, true, false, 0);
        Text = CreateRichText("PromptText", GeneralDialogs.PromptTextWidth, GeneralDialogs.PromptTextHeight,
            new Vector(GeneralDialogs.PromptTextX, GeneralDialogs.PromptTextY, -1.0f), true);

        if (Kind == GeneralDialogs.PromptTextEntry)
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
            EditBox.GetStyle().Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
            RenderDisplayList prefix = EditBox.GetPrefix();
            prefix.Nodes.Clear();
            prefix.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            prefix.Nodes.Add(new RdlEntry(new TextSpanNode(" ", -1)));
            EditBox.Rebuild();
            EditBox.Focus();
        }

        uint firstTip = Kind == GeneralDialogs.PromptTextEntry ? GeneralDialogs.IdsOkTip : 0;

        Vector buttonSize = new Vector(0.05f, 0.017f, 0.0f);
        if (Kind == GeneralDialogs.PromptTextEntry)
        {
            FirstButton = CreateRichTextButton("PromptOk", "ui_select_item", new Vector(0.0f, -0.065f, -1.0f), buttonSize,
                false, (int)firstTip, ResourceStrings.IdsOk, 0, 0);
        }
        else if (Kind == GeneralDialogs.PromptYesNo || Kind == GeneralDialogs.PromptChoice)
        {
            bool yesNo = Kind == GeneralDialogs.PromptYesNo;
            FirstButton = CreateRichTextButton("PromptYes", "ui_select_item", new Vector(-0.07f, -0.065f, -1.0f),
                buttonSize, false, (int)firstTip, yesNo ? ResourceStrings.IdsYes : 0, 0, 0);
            SecondButton = CreateRichTextButton("PromptNo", "ui_select_item", new Vector(0.07f, -0.065f, -1.0f),
                buttonSize, false, 0, yesNo ? ResourceStrings.IdsNo : 0, 0, 0);
        }

        CloseButton = CreateButtonControl("PromptExit", "Interface\\NeuroNet\\Inventory\\X.3db", null,
            "ui_select_item", null, new Vector(0.345f, 0.105f, -1.0f), null, new Vector(0.02f, 0.02f, 0.0f), false,
            false, 0, 0, 0);
        ZOrder = GeneralDialogs.DialogZOrder;
        Layer = GeneralDialogs.DialogLayer;
        switch (Kind)
        {
            case GeneralDialogs.PromptYesNo:
                ((Event.IHandler)this).Add(UserCommand.Yes);
                ((Event.IHandler)this).Add(UserCommand.No);
                ((Event.IHandler)this).Add(UserCommand.Cancel);
                break;
            case GeneralDialogs.PromptChoice:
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

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        switch (command)
        {
            case ControlNotification.EditEntered:
                Close(GeneralDialogs.AnswerYes);
                return true;
            case ControlNotification.EditCancelled:
                Close(GeneralDialogs.AnswerNo);
                return true;
        }
        return base.HandleCommand(command, sender, value);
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
                if (sender == CloseButton)
                {
                    Close(GeneralDialogs.AnswerNo);
                }
                else if (sender == SecondButton)
                {
                    Close(Kind == GeneralDialogs.PromptChoice ? GeneralDialogs.AnswerSecondChoice : GeneralDialogs.AnswerNo);
                }
                else if (sender == FirstButton)
                {
                    Close(Kind == GeneralDialogs.PromptChoice ? GeneralDialogs.AnswerFirstChoice : GeneralDialogs.AnswerYes);
                }
                break;
        }
        return false;
    }

    public virtual bool Handle(int @event)
    {
        switch (@event)
        {
            case UserCommand.Yes:
                Close(GeneralDialogs.AnswerYes);
                return true;
            case UserCommand.Cancel:
            case UserCommand.No:
                Close(GeneralDialogs.AnswerNo);
                return true;
        }
        return false;
    }

    public void SetText(uint ids, uint style)
    {
        if (Text != null && ids != 0)
        {
            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new StyleNode((ushort)style)));
            if (RichText.ReadInfocard(ids, list))
            {
                Text.Clear();
                Text.Append(list);
            }
            list.Delete();
        }
    }

    public void SetText(RenderDisplayList list, uint style)
    {
        if (Text != null)
        {
            Text.Clear();
            Text.Append(new StyleNode((ushort)style));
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
        RichTextWindow? buttonText = button.RichTextReference;
        buttonText!.Clear();
        buttonText.Append(new StyleNode(RichTextStyle.Button));
        buttonText.Append(new JustifyNode(TextJustify.Center));
        buttonText.Append(list);
    }

    public void Close(int answer)
    {
        if (EditBox != null && EnteredText != null)
        {
            string enteredText = "";
            EditBox.GetText(ref enteredText, 1024);
            EnteredText.Value = enteredText;
        }
        if (Answer != null)
        {
            Answer.Value = answer;
        }
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    public global::System.Runtime.CompilerServices.StrongBox<int>? Answer = null;

    public global::System.Runtime.CompilerServices.StrongBox<string>? EnteredText = null;

    public int Kind = GeneralDialogs.PromptTextEntry;

    public RichTextWindow? Text;

    public RichTextEditWindow? EditBox;

    public ButtonControl? CloseButton;

    public RichTextWireButtonControl? SecondButton;

    public RichTextWireButtonControl? FirstButton;
}
