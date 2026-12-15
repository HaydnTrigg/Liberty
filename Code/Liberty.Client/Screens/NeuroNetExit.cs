using System;
using Liberty.Game.Server;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetExit : WindowControl, Event.IHandler
{
    public NeuroNetExit()
    {
        _mouseShown = false;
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
        for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
        {
            if (button == Controls.Buttons[buttonIndex])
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




    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The exit window has no controls."); set; }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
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

        Controls = new ControlSet(this);
        Controls.Question.SetTextIds(IdsExitQuestion);
        Controls.ButtonTexts[YesButton].SetTextIds(ResourceStrings.IdsYesAnswer);
        Controls.ButtonTexts[NoButton].SetTextIds(ResourceStrings.IdsNoAnswer);

        ZOrder = GeneralDialogs.DialogZOrder;
        Layer = GeneralDialogs.DialogLayer;
        _mouseShown = NeuroNetPause.Suspend();
        KeyMap.PushHandler(this);
        ((Event.IHandler)this).Add(UserCommand.Yes);
        ((Event.IHandler)this).Add(UserCommand.No);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        return base.Setup(parent, setup);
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

    public virtual bool Handle(UserCommand @event)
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

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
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
        NeuroNetStoryStar.SetMissionMessage(text, MissionMessageType.ShipLost);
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

    internal const StringId IdsExitQuestion = (StringId)0x726;


    internal const int YesButton = 0;
    internal const int NoButton = 1;
    internal const int ButtonCount = 2;

    private sealed class ControlSet
    {
        public readonly TextControl Question;
        public readonly WireButtonControl[] Buttons = new WireButtonControl[ButtonCount];
        public readonly TextControl[] ButtonTexts = new TextControl[ButtonCount];

        public ControlSet(NeuroNetExit window)
        {
            Vector lowered = new Vector(0.0f, 0.23f, 0.0f);
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            string name;
            window.CreateStatic("ExitFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp", new Vector(0.0f, 0.23f, -1.0f) - lowered,
                null, zero, false, false, false, true, true, false, 0);
            window.CreateStatic("ExitTextFrame", "Interface\\NeuroNet\\Options\\alt-f4textplain.3db",
                new Vector(0.0f, 0.26f, -1.0f) - lowered, null, zero, false, false, true, false, true, false, 0);
            Question = window.CreateText("ExitText", "PageHeader", new Vector(0.0f, 0.264f, -1.0f) - lowered, null, 0.36f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false);

            for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
            {
                float buttonLeft = buttonIndex * 0.2f - 0.22999999f;
                name = $"ExitButtonBox{buttonIndex}";
                Buttons[buttonIndex] = window.CreateButton(name, "ui_select_item", new Vector(buttonLeft + 0.13f, -0.075f, -1.0f),
                    new Vector(0.089f, 0.021f, 0.0f), false, StringId.None, UserCommand.None);
                name = $"ExitButtonText{buttonIndex}";
                ButtonTexts[buttonIndex] = window.CreateText(name, "ButtonText", new Vector(buttonLeft + 0.13000001f, -0.071f, -1.0f), null, 0.27f, 0.03f,
                    StringId.None, TextAlignment.Center, StringId.None, false);
            }
        }
    }
}
