using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetPause : WindowControl, Event.IHandler
{
    public int FindButton(WindowControl? button)
    {
        for (int buttonIndex = 0; buttonIndex < Controls.Buttons.Length; buttonIndex++)
        {
            if (button == Controls.Buttons[buttonIndex])
            {
                return buttonIndex;
            }
        }
        return -1;
    }

    public bool MouseShownBeforePause;
    public bool DestroyPending;
    public PauseAction[] ButtonActions = new PauseAction[ButtonCount];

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

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The pause menu has no controls."); set; }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        NeuroNet.CloseWindow();
        NavBar.ResumePendingEntry(true);
        Rollover.HideWindow();
        Mouse.SetCursor("arrow", false);

        int buttonCount;
        if (GameMode.IsSinglePlayer())
        {
            if (ScriptSequenceController.Instance.AllSkippable() && LocationController.Instance.CurrentBase != BaseId.None)
            {
                ButtonActions[1] = PauseAction.Save;
                ButtonActions[2] = PauseAction.Load;
                ButtonActions[3] = PauseAction.Options;
                ButtonActions[4] = PauseAction.Quit;
                buttonCount = ButtonCount;
            }
            else
            {
                ButtonActions[1] = PauseAction.Load;
                ButtonActions[2] = PauseAction.Options;
                ButtonActions[3] = PauseAction.Quit;
                buttonCount = 4;
            }
        }
        else
        {
            ButtonActions[1] = PauseAction.SelectCharacter;
            ButtonActions[2] = PauseAction.LeaveServer;
            ButtonActions[3] = PauseAction.Options;
            ButtonActions[4] = PauseAction.Quit;
            buttonCount = ButtonCount;
        }
        ButtonActions[0] = PauseAction.Resume;

        Controls = new ControlSet(this, buttonCount);

        Controls.Title.ReplaceTextIds(GameMode.IsSinglePlayer() ? IdsGamePaused : IdsGameMenu);

        for (int buttonIndex = 0; buttonIndex < buttonCount; buttonIndex++)
        {
            StringId textIds;
            StringId toolTipIds;
            switch (ButtonActions[buttonIndex])
            {
                case PauseAction.Resume:
                    textIds = IdsResumeGame;
                    toolTipIds = IdsResumeGameTip;
                    break;
                case PauseAction.Save:
                    textIds = IdsSaveGame;
                    toolTipIds = IdsSaveGameTip;
                    break;
                case PauseAction.Load:
                    textIds = IdsLoadGame;
                    toolTipIds = IdsLoadGameTip;
                    break;
                case PauseAction.Options:
                    textIds = IdsOptions;
                    toolTipIds = IdsOptionsTip;
                    break;
                case PauseAction.Quit:
                    textIds = IdsQuitButton;
                    toolTipIds = IdsQuitButtonTip;
                    break;
                case PauseAction.SelectCharacter:
                    textIds = IdsSelectCharacter;
                    toolTipIds = IdsSelectCharacterTip;
                    break;
                case PauseAction.LeaveServer:
                    textIds = IdsSelectServer;
                    toolTipIds = IdsSelectServerTip;
                    break;
                default:
                    continue;
            }
            Controls.ButtonTexts[buttonIndex].ReplaceTextIds(textIds);
            Controls.Buttons[buttonIndex].SetToolTip(toolTipIds);
        }

        ZOrder = 100;
        Layer = GeneralDialogs.DialogLayer;
        MouseShownBeforePause = Suspend();
        KeyMap.PushHandler(this);
        ((Event.IHandler)this).Add(UserCommand.Enter);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ((Event.IHandler)this).Add(UserCommand.Pause);
        return base.Setup(parent, setup);
    }

    public virtual bool Handle(UserCommand @event)
    {
        switch (@event)
        {
            case UserCommand.Cancel:
            case UserCommand.Enter:
            case UserCommand.Pause:
                PerformAction(PauseAction.Resume);
                return true;
        }
        return false;
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.ConfirmAccepted)
        {
            KeyMap.SendEvent(UserCommand.ExitGame, false);
            Resume(MouseShownBeforePause);
            ReleaseMouse();
            DestroyPending = true;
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

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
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

    public void PerformAction(PauseAction action)
    {
        string text = "";

        switch (action)
        {
            case PauseAction.Resume:
                Close();
                break;
            case PauseAction.Save:
                FrameTiming.Suspend(true);
                Close();
                NeuroNetLoadSave.Open(LoadSaveMode.Save);
                FrameTiming.Suspend(false);
                break;
            case PauseAction.Load:
                FrameTiming.Suspend(true);
                Close();
                NeuroNetLoadSave.Open(LoadSaveMode.Load);
                FrameTiming.Suspend(false);
                break;
            case PauseAction.Options:
            {
                FrameTiming.Suspend(true);
                Close();
                Window3D? window = WindowManager.CreateWindow("NN_Preferences", "NN_Preferences", null, new PreferencesSetup(InGame: true));
                if (window != null)
                {
                    ((WindowControl)window).CaptureMouse();
                }
                FrameTiming.Suspend(false);
                break;
            }
            case PauseAction.Quit:
                ResourceStrings.Load(ResourceStrings.IdsQuitToMainMenu, ref text, 1024);
                NeuroNetLoadSave.Confirm(this, text, null);
                break;
            case PauseAction.SelectCharacter:
                Intro.SetReturnMode(IntroReturnMode.Characters);
                KeyMap.SendEvent(UserCommand.ExitGame, false);
                Close();
                break;
            case PauseAction.LeaveServer:
                Intro.SetReturnMode(IntroReturnMode.ServerList);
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

    internal const StringId IdsConfirmLeaveServer = (StringId)0x76B;

    internal const int ButtonCount = 5;

    internal const StringId IdsResumeGame = (StringId)0x71D;
    internal const StringId IdsResumeGameTip = (StringId)0x33A;
    internal const StringId IdsSaveGame = (StringId)0x71E;
    internal const StringId IdsSaveGameTip = (StringId)0x33B;
    internal const StringId IdsLoadGame = (StringId)0x71F;
    internal const StringId IdsLoadGameTip = (StringId)0x33C;
    internal const StringId IdsOptions = (StringId)0x720;
    internal const StringId IdsOptionsTip = (StringId)0x33D;
    internal const StringId IdsQuitButton = (StringId)0x721;
    internal const StringId IdsQuitButtonTip = (StringId)0x33E;
    internal const StringId IdsSelectCharacter = (StringId)0x752;
    internal const StringId IdsSelectCharacterTip = (StringId)0x33F;
    internal const StringId IdsSelectServer = (StringId)0x725;
    internal const StringId IdsSelectServerTip = (StringId)0x340;

    internal const StringId IdsGamePaused = (StringId)0x71C;
    internal const StringId IdsGameMenu = (StringId)0x724;

    private sealed class ControlSet
    {
        public readonly TextControl Title;
        public readonly WireButtonControl[] Buttons;
        public readonly TextControl[] ButtonTexts;

        public ControlSet(NeuroNetPause window, int buttonCount)
        {
            Buttons = new WireButtonControl[buttonCount];
            ButtonTexts = new TextControl[buttonCount];
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            window.CreateStatic("Pause_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f), null,
                zero, false, false, false, true, true, false, 0);
            window.CreateStatic("PauseFrame", "Interface\\NeuroNet\\Options\\escapewindow2.cmp", new Vector(0.0f, 0.009000003f, -1.0f),
                null, zero, false, false, false, true, true, false, 0);
            Title = window.CreateText("PauseTitle", "PageHeader", new Vector(-1.4901161e-8f, 0.22000001f, -1.0f), null, 0.35f, 0.03f,
                StringId.None, TextAlignment.Center, StringId.None, false);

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
                Buttons[buttonIndex] = window.CreateButton(name, null, new Vector(0.0f, position.Y, -1.0f), new Vector(0.175f, 0.028f, 0.0f), false,
                    StringId.None, UserCommand.None);
                if (buttonIndex == buttonCount - 1)
                {
                    Buttons[buttonIndex].Flush = true;
                }
                name = $"PauseButtonText{buttonIndex}";
                ButtonTexts[buttonIndex] = window.CreateText(name, "ButtonText", new Vector(1.0244548e-8f, position.Y + 0.005f, -1.0f), null,
                    0.27f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false);
            }
        }
    }
}
