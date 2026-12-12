using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetExit : WindowControl, Event.IHandler
{
    public NeuroNetExit()
    {
        _mouseShown = false;
        _question = null;
    }

    protected override void Destruct()
    {
        KeyMap.RemoveHandler(this);
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override void Update()
    {
    }

    private int FindButton(WindowControl? button)
    {
        for (int buttonIndex = 0; buttonIndex < 2; buttonIndex++)
        {
            if (button == _buttons[buttonIndex])
            {
                return buttonIndex;
            }
        }
        return -1;
    }

    private void Close()
    {
        NeuroNetPause.Resume(_mouseShown);
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    private void Quit()
    {
        Close();
        global::Liberty.Platform.Interop.User32.DestroyWindow(ClientMain.MainWindow);
    }

    private bool _mouseShown;

    private TextControl? _question;

    private WireButtonControl?[] _buttons = new WireButtonControl?[2];

    private TextControl?[] _buttonTexts = new TextControl?[2];

    public override bool Setup(Window3D? parent, object? argument)
    {
        if (!NeuroNet.InterfaceMoving)
        {
            NeuroNet.CloseWindow();
        }
        NavBar.ResumePendingEntry(true);
        NeuroNetPause? pause = (NeuroNetPause?)WindowManager.Find("NN_Pause");
        if (pause != null)
        {
            pause.Close();
        }
        Mouse.SetCursor("arrow", false);

        Vector lowered = new Vector(0.0f, 0.23f, 0.0f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        CreateStatic("ExitFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp", new Vector(0.0f, 0.23f, -1.0f) - lowered,
            null, zero, false, false, false, true, true, false, 0);
        CreateStatic("ExitTextFrame", "Interface\\NeuroNet\\Options\\alt-f4textplain.3db",
            new Vector(0.0f, 0.26f, -1.0f) - lowered, null, zero, false, false, true, false, true, false, 0);
        _question = CreateText("ExitText", "PageHeader", new Vector(0.0f, 0.264f, -1.0f) - lowered, null, 0.36f, 0.03f, 0, 1, 0, false);

        string name;
        for (int buttonIndex = 0; buttonIndex < 2; buttonIndex++)
        {
            float buttonLeft = buttonIndex * 0.2f - 0.22999999f;
            name = $"ExitButtonBox{buttonIndex}";
            _buttons[buttonIndex] = CreateButton(name, "ui_select_item", new Vector(buttonLeft + 0.13f, -0.075f, -1.0f),
                new Vector(0.089f, 0.021f, 0.0f), false, 0, 0, 0);
            name = $"ExitButtonText{buttonIndex}";
            _buttonTexts[buttonIndex] = CreateText(name, "ButtonText", new Vector(buttonLeft + 0.13000001f, -0.071f, -1.0f), null, 0.27f, 0.03f,
                0, 1, 0, false);
        }

        _question!.SetTextIds(IdsExitQuestion);
        _buttonTexts[0]!.SetTextIds(IdsExitYes);
        _buttonTexts[1]!.SetTextIds(IdsExitNo);

        ZOrder = 110;
        Layer = 6;
        _mouseShown = NeuroNetPause.Suspend();
        KeyMap.PushHandler(this);
        ((Event.IHandler)this).Add(UserCommand.Yes);
        ((Event.IHandler)this).Add(UserCommand.No);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        return base.Setup(parent, argument);
    }

    public override void Draw()
    {
        if (!Mouse.IsEnabled())
        {
            Mouse.SetEnabled(true);
        }
        NeuroNet.FlushControls();
        base.Draw();
    }

    public virtual bool Handle(int @event)
    {
        switch (@event)
        {
            case UserCommand.Enter:
            case UserCommand.Yes:
                Quit();
                return true;
            case UserCommand.Cancel:
            case UserCommand.No:
                Close();
                return true;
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
            case ControlNotification.Clicked:
                switch (FindButton(sender))
                {
                    case 0:
                        Quit();
                        return false;
                    case 1:
                        Close();
                        break;
                }
                break;
        }
        return false;
    }

    public static void ShowShipLostMessage()
    {
        FormattedText text = new FormattedText();
        text.BeginMadLib(ResourceStrings.IdsYouAreDead);
        NeuroNetStoryStar.SetMissionMessage(text, MissionMessageShipLost);
    }

    public static void Open()
    {
        if (WindowManager.FindByType("NN_Exit") != null)
        {
            return;
        }

        NeuroNetExit? window = (NeuroNetExit?)WindowManager.CreateWindow("NN_Exit", "NN_Exit", null, null);
        if (window != null)
        {
            Vector position = new Vector(0.0f, 0.0f, 0.0f);
            window.ShowAt(position);
            window.CaptureMouse();
        }
    }

    internal const uint IdsExitQuestion = 0x726;

    internal const uint IdsExitYes = 0x727;

    internal const uint IdsExitNo = 0x728;

    internal const uint MissionMessageShipLost = 5;
}
