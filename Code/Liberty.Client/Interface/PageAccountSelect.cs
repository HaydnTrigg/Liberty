using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common;

namespace Liberty.Client.Interface;

public class PageAccountSelect : UIPage.MasterWindow
{
    public PageAccountSelect() : base(null)
    {
        Description = Loader.GetPage();
        NextState = IntroState.None;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        base.OnClose();
        _controls = null;
    }

    private const string AccountKeyCharacters = "0123456789-ABCDEF";

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        if (!base.Setup(parent, null))
        {
            return false;
        }
        NextState = IntroState.None;
        _controls = new ControlSet(this);
        Controls.AccountId.Tip.TextId = IdsAccountIdTip;
        Controls.SelectServer.Tip.TextId = IdsNewAccountTip;
        Controls.Back.Tip.TextId = ResourceStrings.IdsBackToMainMenuTip;
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        ExplainText.Nodes.Clear();
        ExplainText.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        Intro.ReadInfocard(IdsAccountIdExplanation, ExplainText);

        Controls.AccountId.SetUseStyle(true);
        Controls.AccountId.SetIme(false);
        Controls.AccountId.GetStyle().Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        Controls.AccountId.GetPrefix().Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
        Controls.AccountId.GetPrefix().Nodes.Add(new RdlEntry(new TextNode(" ", -1)));
        Controls.AccountId.SetMaxLength(MaxAccountIdLength);
        Controls.AccountId.SetOutline(true);
        Controls.AccountId.SetOutlineColor(InterfaceColors.LightBlueAlpha);
        Controls.AccountId.SetVerticalAlign(RichTextAlignment.Center);
        Controls.AccountId.AddFilterCharacters(AccountKeyCharacters, AccountKeyCharacters.Length + 1);
        Controls.AccountId.SetReplacement('-');
        Controls.AccountId.SetCaseMode(EditCase.Upper);
        Controls.AccountId.SetWhitelist(true);

        Controls.Explain.Clear();
        Controls.Explain.Append(new RdlReferenceNode(ExplainText));
        Controls.Explain.SetAutoScrollBar(true);

        string key = "";
        if (PlayerAccount.GenerateTextKey(ref key))
        {
            string text = key;
            Controls.AccountId.SetText(text);
        }
        Controls.AccountId.Focus();

        Time = -1.5;
        Closing = false;
        Choice = PageChoice.None;
        Controls.Back.SetFrozen(true);
        Controls.SelectServer.SetFrozen(true);
        Controls.AccountId.Hide();
        Controls.Explain.Hide();
        AccountBoxPosition = Controls.AccountBox.Transform.Translation;
        return true;
    }

    public void Slide()
    {
        Vector right = new((float)Time, 0.0f, 0.0f);
        Vector left = new((float)(-Time), 0.0f, 0.0f);
        Vector upward = new(0.0f, (float)Time, 0.0f);
        Intro.SetOffset(Controls.Back, right);
        Intro.SetOffset(Controls.SelectServer, left);
        Controls.AccountBox.MoveTo(AccountBoxPosition + upward);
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
                Intro.SetOffset(Controls.Back, none);
                Intro.SetOffset(Controls.SelectServer, none);
                Controls.AccountBox.MoveTo(AccountBoxPosition);
                Controls.Explain.Show();
                Controls.AccountId.Show();
                Controls.Back.SetFrozen(false);
                Controls.SelectServer.SetFrozen(false);
                SetTips(true);
                Time = 2.0;
            }
            if (Time > -0.8 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSoundId.MotionSwish);
            }
        }
        if (Closing && Choice != PageChoice.None)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Slide();
            if (Time <= -0.9)
            {
                Controls.Back.Hide();
                Controls.Explain.Hide();
                Controls.SelectServer.Hide();
                Controls.AccountId.Hide();
                Controls.AccountBox.Hide();
                if (Choice == PageChoice.Back)
                {
                    NextState = IntroState.Menu;
                }
                else if (Choice == PageChoice.Next)
                {
                    NextState = IntroState.Servers;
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
        Controls.Back.Enabled = false;
        Controls.SelectServer.Enabled = false;
        Controls.Back.SetFrozen(true);
        Controls.SelectServer.SetFrozen(true);
        Controls.AccountId.Hide();
        Controls.Explain.Hide();
        InterfaceSound.Play(InterfaceSoundId.MotionSwish);
        SetTips(false);
    }

    public void Accept()
    {
        string text = "";
        Controls.AccountId.GetText(ref text, MaxAccountIdLength + 1);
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
            Choice = PageChoice.Next;
        }
        else
        {
            GeneralDialogs.ShowError(IdsInvalidAccountId, false);
            Choice = PageChoice.None;
        }
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
            switch ((AccountPageButton)value)
            {
                case AccountPageButton.SelectServer:
                    Accept();
                    return true;
                case AccountPageButton.Back:
                    Close();
                    Choice = PageChoice.Back;
                    return true;
            }
            return false;
        }
        switch (command)
        {
            case WindowCommand.EditEntered:
                Accept();
                return true;
            case WindowCommand.EditCancelled:
                Close();
                Choice = PageChoice.Back;
                return true;
        }
        return false;
    }

    public void SetTips(bool value)
    {
        Controls.AccountId.SetHasTip(value);
        Controls.SelectServer.SetHasTip(value);
        Controls.Back.SetHasTip(value);
    }

    public override bool Handle(UserCommand @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return base.Handle(@event);
        }
        Close();
        Choice = PageChoice.Back;
        return true;
    }

    public UIPage.PageLoader Loader = new();

    public IntroState NextState;

    public double Time;

    public bool Closing;

    public PageChoice Choice;

    public Vector AccountBoxPosition;

    public ControlSet Controls => _controls ?? throw new InvalidOperationException("The page is not set up.");

    private ControlSet? _controls;

    public sealed class ControlSet(PageAccountSelect page)
    {
        public readonly UITextEdit AccountId = page.RequireWindow<UITextEdit>("AccountID");

        public readonly UITextMessageButton SelectServer = page.RequireWindow<UITextMessageButton>("SelectServer");

        public readonly UITextMessageButton Back = page.RequireWindow<UITextMessageButton>("Back");

        public readonly UIRichTextWindow Explain = page.RequireWindow<UIRichTextWindow>("Explain");

        public readonly Window3D AccountBox = page.RequireWindow<Window3D>("AccountBoxShort");
    }

    public RenderDisplayList ExplainText = new();

    protected override void Destruct()
    {
        ExplainText.Delete();
        Loader.Delete();
        base.Destruct();
    }

    private const StringId IdsAccountIdTip = (StringId)2762;

    private const StringId IdsNewAccountTip = (StringId)2766;

    private const StringId IdsAccountIdExplanation = (StringId)0x60005;

    private const StringId IdsInvalidAccountId = (StringId)1898;

    private const int MaxAccountIdLength = 40;
}
