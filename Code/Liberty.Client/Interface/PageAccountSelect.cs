using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class PageAccountSelect : UIPage.MasterWindow
{
    public PageAccountSelect() : base(null)
    {
        Description = Loader.GetPage();
        NextState = Intro.None;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        base.OnClose();
        AccountId.CopyFrom(null);
        SelectServer.CopyFrom(null);
        Back.CopyFrom(null);
        Explain.CopyFrom(null);
        AccountBox.CopyFrom(null);
    }

    private const string AccountKeyCharacters = "0123456789-ABCDEF";

    public override bool Setup(Window3D? parent, object? argument)
    {
        if (!base.Setup(parent, 0))
        {
            return false;
        }
        NextState = Intro.None;
        AccountId.CopyFrom(Find("AccountID"));
        SelectServer.CopyFrom(Find("SelectServer"));
        Back.CopyFrom(Find("Back"));
        Explain.CopyFrom(Find("Explain"));
        AccountBox.CopyFrom(Find("AccountBoxShort"));
        AccountId.Window.GetToolTip().TextId = 2762;
        SelectServer.Window.GetToolTip().TextId = 2766;
        Back.Window.GetToolTip().TextId = 2758;
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        ExplainText.Nodes.Clear();
        ExplainText.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        Intro.ReadInfocard(0x60005, ExplainText);

        AccountId.Window.SetUseStyle(true);
        AccountId.Window.SetIme(false);
        AccountId.Window.GetStyle().Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        AccountId.Window.GetPrefix().Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
        AccountId.Window.GetPrefix().Nodes.Add(new RdlEntry(new TextNode(" ", -1)));
        AccountId.Window.SetMaxLength(40);
        AccountId.Window.SetOutline(true);
        AccountId.Window.SetOutlineColor(InterfaceColors.LightBlueAlpha);
        AccountId.Window.SetVerticalAlign(BaseRichTextWindow.AlignCenter);
        AccountId.Window.AddFilterCharacters(AccountKeyCharacters, AccountKeyCharacters.Length + 1);
        AccountId.Window.SetReplacement('-');
        AccountId.Window.SetCaseMode(RichTextEditWindow.CaseUpper);
        AccountId.Window.SetWhitelist(true);

        Explain.Window.Clear();
        Explain.Window.Append(new RdlReferenceNode(ExplainText));
        Explain.Window.SetAutoScrollBar(true);

        string key = "";
        if (PlayerAccount.GenerateTextKey(ref key))
        {
            string text = key;
            AccountId.Window.SetText(text);
        }
        AccountId.Window.Focus();

        Time = -1.5;
        Closing = false;
        Choice = 0;
        Back.Window.SetFrozen(true);
        SelectServer.Window.SetFrozen(true);
        AccountId.Window.Hide();
        Explain.Window.Hide();
        AccountBoxPosition = AccountBox.Window.Transform.Translation;
        return true;
    }

    public void Slide()
    {
        Vector right = new((float)Time, 0.0f, 0.0f);
        Vector left = new((float)(-Time), 0.0f, 0.0f);
        Vector upward = new(0.0f, (float)Time, 0.0f);
        Intro.SetOffset(Back.Window, right);
        Intro.SetOffset(SelectServer.Window, left);
        AccountBox.Window.MoveTo(AccountBoxPosition + upward);
    }

    public override void Update()
    {
        if (Time <= 1.0 && !Closing)
        {
            Intro.SlideIn(ref Time, 1.5);
            if (Time < 0.0)
            {
                Slide();
            }
            else
            {
                Vector none = new(0.0f, 0.0f, 0.0f);
                Intro.SetOffset(Back.Window, none);
                Intro.SetOffset(SelectServer.Window, none);
                AccountBox.Window.MoveTo(AccountBoxPosition);
                Explain.Window.Show();
                AccountId.Window.Show();
                Back.Window.SetFrozen(false);
                SelectServer.Window.SetFrozen(false);
                SetTips(true);
                Time = 2.0;
            }
            if (Time > -0.8 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
            }
        }
        if (Closing && Choice != 0)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Slide();
            if (Time <= -0.9)
            {
                Back.Window.Hide();
                Explain.Window.Hide();
                SelectServer.Window.Hide();
                AccountId.Window.Hide();
                AccountBox.Window.Hide();
                if (Choice == unchecked((uint)-1))
                {
                    NextState = Intro.Menu;
                }
                else if (Choice == 1)
                {
                    NextState = Intro.Servers;
                }
                Closing = false;
            }
        }

        UpdateOwn();
    }

    public void Close()
    {
        Closing = true;
        Time = 0.0;
        Back.Window.Enabled = false;
        SelectServer.Window.Enabled = false;
        Back.Window.SetFrozen(true);
        SelectServer.Window.SetFrozen(true);
        AccountId.Window.Hide();
        Explain.Window.Hide();
        InterfaceSound.Play(InterfaceSound.MotionSwish);
        SetTips(false);
    }

    public void Accept()
    {
        string text = "";
        AccountId.Window.GetText(ref text, 41);
        char[] chars = text.ToCharArray();
        for (int characterIndex = 0; characterIndex < chars.Length; characterIndex++)
        {
            char character = chars[characterIndex];
            chars[characterIndex] = character is >= 'A' and <= 'Z' ? (char)(character + ('a' - 'A')) : character > (char)0xFF ? '?' : character;
        }
        string key = new string(chars);
        if (PlayerAccount.SetTextKey(ref key))
        {
            Close();
            Choice = 1;
        }
        else
        {
            GeneralDialogs.ShowError(1898, false);
            Choice = 0;
        }
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
            switch (value)
            {
                case AccountButtonSelectServer:
                    Accept();
                    return true;
                case AccountButtonBack:
                    Close();
                    Choice = unchecked((uint)-1);
                    return true;
            }
            return false;
        }
        switch (command)
        {
            case ControlNotification.EditEntered:
                Accept();
                return true;
            case ControlNotification.EditCancelled:
                Close();
                Choice = unchecked((uint)-1);
                return true;
        }
        return false;
    }

    public void SetTips(bool value)
    {
        AccountId.Window.SetHasTip(value);
        SelectServer.Window.SetHasTip(value);
        Back.Window.SetHasTip(value);
    }

    public override bool Handle(int @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return base.Handle(@event);
        }
        Close();
        Choice = unchecked((uint)-1);
        return true;
    }

    public UIPage.PageLoader Loader = new();

    public int NextState;

    public double Time;

    public bool Closing;

    public uint Choice;

    public Vector AccountBoxPosition;

    public UIPage.WindowReference<UITextEdit> AccountId = new();

    public UIPage.WindowReference<UITextMessageButton> SelectServer = new();

    public UIPage.WindowReference<UITextMessageButton> Back = new();

    public UIPage.WindowReference<UIRichTextWindow> Explain = new();

    public UIPage.WindowReference<Window3D> AccountBox = new();

    public RenderDisplayList ExplainText = new();

    protected override void Destruct()
    {
        ExplainText.Delete();
        Loader.Delete();
        base.Destruct();
    }

    public const int AccountButtonBack = 1001;

    public const int AccountButtonSelectServer = 1002;
}
