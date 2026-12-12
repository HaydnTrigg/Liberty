using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetPause : WindowControl, Event.IHandler
{
    public int FindButton(WindowControl? button)
    {
        for (int buttonIndex = 0; buttonIndex < 5; buttonIndex++)
        {
            if (button == Buttons[buttonIndex])
            {
                return buttonIndex;
            }
        }
        return -1;
    }

    public bool MouseShownBeforePause;
    public bool DestroyPending;
    public TextControl? Title;
    public WireButtonControl?[] Buttons = new WireButtonControl?[5];
    public TextControl?[] ButtonTexts = new TextControl?[5];
    public int[] ButtonActions = new int[5];

    public const int ActionResume = 1;
    public const int ActionSave = 2;
    public const int ActionLoad = 3;
    public const int ActionOptions = 4;
    public const int ActionQuit = 5;
    public const int ActionSelectCharacter = 6;
    public const int ActionLeaveServer = 7;

    public NeuroNetPause()
    {
        DestroyPending = false;
    }

    protected override void Destruct()
    {
        KeyMap.RemoveHandler(this);
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        NeuroNet.CloseWindow();
        NavBar.ResumePendingEntry(true);
        Rollover.HideWindow();
        Mouse.SetCursor("arrow", false);

        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        CreateStatic("Pause_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f), null,
            zero, false, false, false, true, true, false, 0);
        CreateStatic("PauseFrame", "Interface\\NeuroNet\\Options\\escapewindow2.cmp", new Vector(0.0f, 0.009000003f, -1.0f),
            null, zero, false, false, false, true, true, false, 0);
        Title = CreateText("PauseTitle", "PageHeader", new Vector(-1.4901161e-8f, 0.22000001f, -1.0f), null, 0.35f, 0.03f,
            0, 1, 0, false);

        int buttonCount;
        if (GameMode.IsSinglePlayer())
        {
            if (ScriptSequenceController.Instance.AllSkippable() && LocationController.Instance.CurrentBase != 0)
            {
                ButtonActions[1] = ActionSave;
                ButtonActions[2] = ActionLoad;
                ButtonActions[3] = ActionOptions;
                ButtonActions[4] = ActionQuit;
                buttonCount = 5;
            }
            else
            {
                ButtonActions[1] = ActionLoad;
                ButtonActions[2] = ActionOptions;
                ButtonActions[3] = ActionQuit;
                buttonCount = 4;
            }
        }
        else
        {
            ButtonActions[1] = ActionSelectCharacter;
            ButtonActions[2] = ActionLeaveServer;
            ButtonActions[3] = ActionOptions;
            ButtonActions[4] = ActionQuit;
            buttonCount = 5;
        }
        ButtonActions[0] = ActionResume;

        Vector firstRowPosition = new Vector(0.0f, 0.149f, 0.0f);
        float rowSpacing = 0.0825f;
        if (buttonCount == 4)
        {
            firstRowPosition.Y = 0.12837501f;
            rowSpacing = 0.096250005f;
        }

        string name;
        for (int buttonIndex = 0; buttonIndex < buttonCount; buttonIndex++)
        {
            Vector position = firstRowPosition - new Vector(0.0f, buttonIndex * rowSpacing, 0.0f);
            name = $"PauseButtonBox{buttonIndex}";
            Buttons[buttonIndex] = CreateButton(name, null, new Vector(0.0f, position.Y, -1.0f), new Vector(0.175f, 0.028f, 0.0f), false,
                0, 0, 0);
            if (buttonIndex == buttonCount - 1)
            {
                Buttons[buttonIndex]!.Flush = true;
            }
            name = $"PauseButtonText{buttonIndex}";
            ButtonTexts[buttonIndex] = CreateText(name, "ButtonText", new Vector(1.0244548e-8f, position.Y + 0.005f, -1.0f), null,
                0.27f, 0.03f, 0, 1, 0, false);
        }
        for (int buttonIndex = buttonCount; buttonIndex < 5; buttonIndex++)
        {
            Buttons[buttonIndex] = null;
            ButtonTexts[buttonIndex] = null;
        }

        Title!.ReplaceTextIds((uint)(GameMode.IsSinglePlayer() ? 0x71C : 0x724));

        for (int buttonIndex = 0; buttonIndex < buttonCount; buttonIndex++)
        {
            uint textIds;
            uint toolTipIds;
            switch (ButtonActions[buttonIndex])
            {
                case ActionResume:
                    textIds = 0x71D;
                    toolTipIds = 0x33A;
                    break;
                case ActionSave:
                    textIds = 0x71E;
                    toolTipIds = 0x33B;
                    break;
                case ActionLoad:
                    textIds = 0x71F;
                    toolTipIds = 0x33C;
                    break;
                case ActionOptions:
                    textIds = 0x720;
                    toolTipIds = 0x33D;
                    break;
                case ActionQuit:
                    textIds = 0x721;
                    toolTipIds = 0x33E;
                    break;
                case ActionSelectCharacter:
                    textIds = 0x752;
                    toolTipIds = 0x33F;
                    break;
                case ActionLeaveServer:
                    textIds = 0x725;
                    toolTipIds = 0x340;
                    break;
                default:
                    continue;
            }
            ButtonTexts[buttonIndex]!.ReplaceTextIds(textIds);
            Buttons[buttonIndex]!.SetToolTip((int)toolTipIds);
        }

        ZOrder = 100;
        Layer = 6;
        MouseShownBeforePause = Suspend();
        KeyMap.PushHandler(this);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Pause);
        return base.Setup(parent, argument);
    }

    public virtual bool Handle(int @event)
    {
        switch (@event)
        {
            case UserCommand.Cancel:
            case UserCommand.Enter:
            case UserCommand.Pause:
                PerformAction(ActionResume);
                return true;
        }
        return false;
    }

    public override bool HandleCommand(int message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.ConfirmAnswered)
        {
            HandleMessage(ControlNotification.ConfirmAnswered, sender, value);
        }
        return false;
    }

    public override void Update()
    {
        base.Update();
        if (!Mouse.IsEnabled())
        {
            Mouse.SetEnabled(true);
        }
        if (DestroyPending)
        {
            WindowManager.Destroy(this);
        }
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        base.Draw();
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
            case ControlNotification.ConfirmAnswered:
                if (value == 1)
                {
                    KeyMap.SendEvent(UserCommand.ExitGame, false);
                    Resume(MouseShownBeforePause);
                    ReleaseMouse();
                    DestroyPending = true;
                }
                break;
            case ControlNotification.Clicked:
            {
                int buttonIndex = FindButton(sender);
                if (buttonIndex != -1)
                {
                    PerformAction(ButtonActions[buttonIndex]);
                }
                break;
            }
        }
        return false;
    }

    public void PerformAction(int action)
    {
        string text = "";

        switch (action)
        {
            case ActionResume:
                Close();
                break;
            case ActionSave:
                FrameTiming.Suspend(true);
                Close();
                NeuroNetLoadSave.Open(NeuroNetLoadSave.ModeSave);
                FrameTiming.Suspend(false);
                break;
            case ActionLoad:
                FrameTiming.Suspend(true);
                Close();
                NeuroNetLoadSave.Open(NeuroNetLoadSave.ModeLoad);
                FrameTiming.Suspend(false);
                break;
            case ActionOptions:
            {
                FrameTiming.Suspend(true);
                Close();
                Window3D? window = WindowManager.CreateWindow("NN_Preferences", "NN_Preferences", null, 0);
                if (window != null)
                {
                    ((WindowControl)window).CaptureMouse();
                }
                FrameTiming.Suspend(false);
                break;
            }
            case ActionQuit:
                ResourceStrings.Load(ResourceStrings.IdsQuitToMainMenu, ref text, 1024);
                NeuroNetLoadSave.Confirm(this, text, null);
                break;
            case ActionSelectCharacter:
                Intro.SetReturnMode(Intro.ReturnCharacters);
                KeyMap.SendEvent(UserCommand.ExitGame, false);
                Close();
                break;
            case ActionLeaveServer:
                Intro.SetReturnMode(Intro.ReturnServerList);
                ResourceStrings.Load(IdsConfirmLeaveServer, ref text, 1024);
                NeuroNetLoadSave.Confirm(this, text, null);
                break;
        }
    }

    public void Close()
    {
        Resume(MouseShownBeforePause);
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    public static bool Suspend()
    {
        FrameTiming.Suspend(true);
        bool mouseShown = Mouse.IsEnabled();
        Mouse.SetEnabled(true);
        return mouseShown;
    }

    public static void Resume(bool mouseShown)
    {
        FrameTiming.Suspend(false);
        Mouse.SetEnabled(mouseShown);
    }

    public static void Open()
    {
        if (WindowManager.NeuroNetDialogOpen || FrameTiming.IsSuspended() || LocationController.Instance.ChangingLocation)
        {
            return;
        }
        if (Mouse.IsEnabled() && !Player.IsDocked() && Space.GetPlayer() == null)
        {
            return;
        }
        if (WindowManager.FindByType("NN_Pause") != null)
        {
            return;
        }

        NeuroNetPause? window = (NeuroNetPause?)WindowManager.CreateWindow("NN_Pause", "NN_Pause", null, null);
        if (window != null)
        {
            Vector position = new Vector(0.0f, 0.0f, 0.0f);
            window.ShowAt(position);
            window.CaptureMouse();
        }
    }

    internal const uint IdsConfirmLeaveServer = 0x76B;
}
