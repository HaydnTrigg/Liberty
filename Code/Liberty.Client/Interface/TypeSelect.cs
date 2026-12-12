using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class TypeSelect : Window3D, Event.IHandler
{
    public const int ButtonCount = 5;

    public override void Update()
    {
        base.Update();

        if (Time <= 1.0 && !Closing)
        {
            double deltaTime = FrameTiming.GetDelta();
            if (deltaTime > 0.5)
            {
                deltaTime = 0.5;
            }
            Time += deltaTime * 1.5;
            Slide();
            if (Time > -0.8 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
            }
        }
        else if (Closing)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Slide();
            if (Time < 0.0 && Time > -0.4)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
            }
            if (Time <= -0.9)
            {
                CloseFrames++;
                for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
                {
                    Buttons[buttonIndex].Hide();
                    Frames[buttonIndex].Hide();
                }
                if (CloseFrames >= 2)
                {
                    Selection = Pending;
                    Closing = false;
                }
            }
        }
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        Time = 1.0;
        base.Setup(parent, argument);
        return true;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).RemoveAll();
        Active = false;
        Visible = false;
        Intro.CloseChildren(this);
        if (VersionText != null)
        {
            VersionText.Delete();
        }
        VersionText = null;
        WindowManager.Close(this);
    }

    private static bool s_handleCommandAsked = false;

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command != ControlNotification.TextMessageButtonClicked)
        {
            return false;
        }

        InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
        switch (value)
        {
            case Intro.Multiplayer:
            {
                if (s_handleCommandAsked || GeneralDialogs.AskYesNo(0x601EB))
                {
                    s_handleCommandAsked = true;
                    RenderDisplayList internet = new();
                    RenderDisplayList lan = new();
                    RenderDisplayList text = new();
                    Intro.ReadInfocard(0x601ED, internet);
                    Intro.ReadInfocard(0x601EC, lan);
                    Intro.ReadInfocard(0x601F0, text);
                    int choice = -1;
                    if (GeneralDialogs.AskChoice(text, internet, lan, ref choice))
                    {
                        LoginManager.EnumerateLan = true;
                        LoginManager.UseInternet = choice == 1;
                        LoginManager.Instance.ResetServerLists();
                        return SlideOut(value);
                    }
                }
                return true;
            }

            case Intro.LoadGame:
            case Intro.Options:
            case Intro.NewGame:
                return SlideOut(value);

            case Intro.Exit:
                NeuroNetExit.Open();
                return true;
        }
        return false;
    }

    public bool SlideOut(int button)
    {
        if (Closing)
        {
            return false;
        }
        CloseFrames = 0;
        Pending = button;
        Closing = true;
        Time = 0.35;
        return true;
    }

    public void Slide()
    {
        for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
        {
            double frameX = (6 - buttonIndex) * 0.1 + Time;
            float buttonY = 0.1725f - buttonIndex * 0.0822f;
            if (frameX - 0.455f > -0.455f)
            {
                Buttons[buttonIndex].MoveTo(new Vector(-0.455f, buttonY, -1.0f));
                Frames[buttonIndex].MoveTo(new Vector(0.0f, 0.0f, 0.0f));
            }
            else
            {
                Buttons[buttonIndex].MoveTo(new Vector((float)(frameX - 0.455f), buttonY, -1.0f));
                Frames[buttonIndex].MoveTo(new Vector((float)frameX, 0.0f, 0.0f));
            }
        }
    }

    private static readonly uint[] s_openLabels = new uint[] { 1268, 1269, 1270, 1272, 1273 };

    private static readonly int[] s_openMessages = new int[] { Intro.NewGame, Intro.LoadGame, Intro.Multiplayer, Intro.Options,
        Intro.Exit };

    public void Open()
    {
        Selection = 0;
        Closing = false;
        Pending = 0;
        Setup(null, 0);
        float height = (uint)Font.FindFont("Normal").GetHeight() * 0.002f;
        for (int frameIndex = 0; frameIndex < ButtonCount; frameIndex++)
        {
            StaticControl? frame = (StaticControl?)WindowManager.CreateWindow("bImg", "StaticControl", this, null);
            Frames[frameIndex] = frame;
            if (frame != null)
            {
                frame.Initialize("Interface\\NeuroNet\\Inventory\\FRONT_button.cmp", new Vector(-0.33f, 0.155f - frameIndex * 0.0815f, -1.0f),
                    null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false, 0);
            }
        }

        for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
        {
            string label = "";
            ResourceStrings.Load(s_openLabels[buttonIndex], ref label, 64);
            Buttons[buttonIndex].Create(this, label, 0.25f, height, s_openMessages[buttonIndex]);
        }
        for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
        {
            Buttons[buttonIndex].HorizontalAlign = TextBox.AlignCenter;
        }
        Time = -2.0;

        VersionText = (TextControl?)WindowManager.CreateWindow("Version", "TextControl", this, null);
        if (VersionText != null)
        {
            VersionText.Initialize("Normal", new Vector(0.32f, -0.35f, -1.0f), null, 0.25f, height, 0, 1, 0, false);
            string format = "";
            ResourceStrings.Load(1271, ref format, 256);
            string version = ResourceFormat.FormatWide(format, (int)(byte)(ClientMain.ClientVersion >> 24), (int)((ClientMain.ClientVersion >> 16) & 0xFF));
            VersionText.ReplaceText(version);
        }
        ((Event.IHandler)this).Add(UserCommand.Cancel);
    }

    public virtual bool Handle(int @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return false;
        }
        NeuroNetExit.Open();
        return true;
    }

    public int Selection;

    public TextMessageButton[] Buttons = Arrays.New<TextMessageButton>(5);

    public Window3D?[] Frames = new Window3D?[5];

    public TextControl? VersionText;

    public double Time;

    public int Pending;

    public bool Closing;

    public int CloseFrames;

    protected override void Destruct()
    {
        for (int buttonIndex = ButtonCount - 1; buttonIndex >= 0; buttonIndex--)
        {
            Buttons[buttonIndex].Delete();
        }
        Event.IHandler.Destruct(this);
        base.Destruct();
    }
}
