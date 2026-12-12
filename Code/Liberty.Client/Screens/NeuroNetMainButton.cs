using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetMainButton : WindowControl, Event.IHandler, IButtonMover, IButtonScaler
{
    public float OpenScale(int slot)
    {
        if (BigInfocard)
        {
            return 0.05f;
        }
        return CloseScales[slot];
    }

    public Vector OpenPosition(int slot)
    {
        if (BigInfocard)
        {
            return new Vector(0.0f, -0.075f, -1.25f);
        }
        return ButtonPositions[slot];
    }

    public void SelectRoots()
    {
        for (int buttonIndex = 0; buttonIndex < 7; buttonIndex++)
        {
            if (Roots[buttonIndex] != null)
            {
                bool selected = Buttons[buttonIndex] == CurrentWindow || Buttons[buttonIndex] == ClosingWindow;
                Roots[buttonIndex]!.SetSelected(selected);
            }
        }
    }

    public WindowControl? CurrentWindow;
    public int OpenId;
    public int OpenToolTip;
    public WindowControl?[] Buttons = new WindowControl?[7];
    public WindowControl?[] Roots = new WindowControl?[7];
    public Vector[] ButtonPositions = new Vector[7];
    public Vector[] WindowPositions = new Vector[7];
    public float[] CloseScales = new float[7];
    public Vector[] BackgroundPositions = new Vector[7];
    public StaticControl? WindowBackground;
    public WindowControl? ClosingWindow;
    public uint ClosingId;
    public int ClosingToolTip;
    public Vector ClosingPosition;
    public WindowControl? WaitingWindow;
    public uint WaitingId;
    public bool BigInfocard;
    public bool InventoryAfterDealerCloses;
    public bool InventoryAfterButtonsStop;
    public bool StoryPending;

    public ButtonMoverState ButtonMoverState { get; } = new();

    public ButtonScalerState ButtonScalerState { get; } = new();

    public static NeuroNetMainButton? Opened;

    public NeuroNetMainButton()
    {
        CurrentWindow = null;
        ClosingWindow = null;
        OpenId = 0;
        ClosingId = 0;
        ClosingPosition = new Vector(0.0f, 0.0f, 0.0f);
        WindowBackground = null;
        WaitingWindow = null;
        BigInfocard = false;
        InventoryAfterDealerCloses = false;
        InventoryAfterButtonsStop = false;
        Opened = this;
        StoryPending = false;
    }

    protected override void Destruct()
    {
        if (Opened == this)
        {
            Opened = null;
        }
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        if (GameMode.IsSinglePlayer())
        {
            CreateStatic("NNBackground", "Interface\\HUD\\HUD_nnbox5.cmp", new Vector(0.403f, 0.366f, -1.0f),
                null, zero, false, false, false, true, false, false, 0);
        }
        else
        {
            CreateStatic("NNBackground", "Interface\\HUD\\HUD_nnbox7.cmp", new Vector(0.362f, 0.366f, -1.0f),
                null, zero, false, false, false, true, false, false, 0);
        }

        Vector size = new Vector(0.018f, 0.018f, 0.0f);
        void CreatePair(int slot, string? name, string? rootName, string? model, in Vector position,
            int toolTip, int @event)
        {
            ButtonControl? button = CreateButtonControl(name, model, null, "ui_select_item", null, position, null, size,
                false, false, 0, 0, 0);
            button!.HomePosition = position;
            button.Hide();
            ButtonControl? root = CreateButtonControl(rootName, model, null, "ui_select_item", null, position, null, size,
                false, false, toolTip, 0, @event);
            root!.SetRotate(true);
            Buttons[slot] = button;
            Roots[slot] = root;
        }

        CreatePair(0, "NNNavmapButton", "NNNavmapButtonRoot", "interface\\NeuroNet\\icons\\NN_Map.3db",
            new Vector(0.45600003f, 0.459f, -1.25f), IdsNavMapTip, UserCommand.NavMap);
        CreatePair(1, "NNInventoryButton", "NNInventoryButtonRoot", "interface\\NeuroNet\\icons\\NN_Inventory.3db",
            new Vector(0.504f, 0.459f, -1.25f), IdsInventoryTip, UserCommand.Inventory);
        CreatePair(2, "NNMissionLogButton", "NNMissionLogButtonRoot", "interface\\NeuroNet\\icons\\NN_storystar.3db",
            new Vector(0.40800002f, 0.459f, -1.25f), IdsMissionLogTip, UserCommand.StoryStar);
        CreatePair(3, "NNPlayerInfoButton", "NNPlayerInfoButtonRoot", "interface\\NeuroNet\\icons\\NN_PlayerStatus.3db",
            new Vector(0.55200005f, 0.459f, -1.25f), IdsPlayerInfoTip, UserCommand.PlayerStatistics);
        CreatePair(4, "NNHelpButton", "NNHelpButtonRoot", "interface\\NeuroNet\\icons\\NN_info.3db",
            new Vector(0.6f, 0.459f, -1.25f), IdsHelpTip, UserCommand.Help);
        if (!GameMode.IsSinglePlayer())
        {
            CreatePair(5, "NNChatButton", "NNChatButtonRoot", "interface\\NeuroNet\\icons\\NN_Chat.3db",
                new Vector(0.36f, 0.459f, -1.25f), IdsChatTip, UserCommand.ChatWindow);
            CreatePair(GroupSlot, "NNGroupButton", "NNGroupButtonRoot", s_groupModels[0], new Vector(0.31200004f, 0.459f, -1.25f),
                IdsGroupTip, UserCommand.GroupWindow);
        }

        foreach (int @event in new int[] { UserCommand.NavMap, UserCommand.Inventory, UserCommand.StoryStar, UserCommand.PlayerStatistics, UserCommand.Help, UserCommand.ChatWindow,
            UserCommand.GroupWindow, UserCommand.DisplayLastObjective, UserCommand.InventoryClose })
        {
            ((Event.IHandler)this).Add(@event);
        }

        ButtonPositions[0] = new Vector(0.0f, 0.06f, -1.25f);
        ButtonPositions[1] = new Vector(0.0f, 0.07f, -1.25f);
        ButtonPositions[2] = new Vector(0.0f, 0.07f, -1.25f);
        ButtonPositions[3] = new Vector(0.0f, 0.08f, -1.25f);
        ButtonPositions[4] = new Vector(0.0f, 0.08f, -1.25f);
        ButtonPositions[5] = new Vector(0.0f, 0.055f, -1.0f);
        ButtonPositions[6] = new Vector(0.0f, 0.05f, -1.0f);

        WindowPositions[0] = new Vector(-0.62f, 0.3f, -1.25f);
        WindowPositions[1] = new Vector(0.0f, 0.076f, -1.288f);
        WindowPositions[2] = new Vector(0.0f, 0.076f, -1.288f);
        WindowPositions[3] = new Vector(0.0f, 0.076f, -1.288f);
        WindowPositions[4] = new Vector(0.0f, 0.076f, -1.288f);
        WindowPositions[5] = new Vector(0.0f, 0.0f, -1.0f);
        WindowPositions[6] = new Vector(0.0f, 0.0f, -1.0f);

        BackgroundPositions[0] = new Vector(0.0f, 0.07f, -1.47f);
        BackgroundPositions[1] = new Vector(0.0f, 0.076f, -1.288f);
        BackgroundPositions[2] = new Vector(0.0f, 0.076f, -1.288f);
        BackgroundPositions[3] = new Vector(0.0f, 0.076f, -1.288f);
        BackgroundPositions[4] = new Vector(0.0f, 0.076f, -1.288f);
        BackgroundPositions[5] = new Vector(0.0f, 0.055f, -1.0f);
        BackgroundPositions[6] = new Vector(0.0f, 0.05f, -1.0f);

        CloseScales[0] = 0.08f;
        CloseScales[1] = 0.05f;
        CloseScales[2] = 0.05f;
        CloseScales[3] = 0.05f;
        CloseScales[4] = 0.05f;
        CloseScales[5] = 0.08f;
        CloseScales[6] = 0.08f;

        return base.Setup(parent, argument);
    }

    public void SetWindowPosition(uint id, in Vector position)
    {
        WindowPositions[ButtonSlot(id)] = position;
    }

    public Window3D? GetButton(uint id)
    {
        return Buttons[ButtonSlot(id)];
    }

    public override void Update()
    {
        if (!GameMode.IsSinglePlayer() && StoryPending && CurrentWindow == null && !FrameTiming.IsSuspended())
        {
            Letterbox.Set(0.0f, 3.0f);
            Mouse.SetEnabled(true);
            Mouse.SetCursor("Arrow", false);
            WindowManager.NeuroNetDialogOpen = false;
            Handle(UserCommand.StoryStar);
            WindowManager.NeuroNetDialogOpen = true;
        }

        base.Update();
        ((IButtonMover)this).UpdateMoves();
        ((IButtonScaler)this).UpdateScales();
        NeuroNetStoryStar.ShowNextObjective();
        Messaging.Update();

        if (InventoryAfterDealerCloses && !NeuroNet.IsUnavailable() && WindowManager.Find("NN_Dealer") == null && !((IButtonMover)this).IsActive() &&
            !((IButtonScaler)this).IsActive())
        {
            InventoryAfterDealerCloses = false;
            KeyMap.SendEvent(UserCommand.Inventory, false);
        }
        if (InventoryAfterButtonsStop && !NeuroNet.IsUnavailable() && WindowManager.Find("NN_Dealer") != null && !((IButtonMover)this).IsActive() &&
            !((IButtonScaler)this).IsActive())
        {
            InventoryAfterButtonsStop = false;
            KeyMap.SendEvent(UserCommand.Inventory, false);
        }
    }

    public override void Draw()
    {
        if (NeuroNet.IsUnavailable() && !WindowManager.NeuroNetDialogOpen)
        {
            if (CurrentWindow != null && !((IButtonMover)this).IsActive() && !NeuroNet.InterfaceMoving)
            {
                CloseWindow();
            }
            return;
        }
        if (Letterbox.IsOn() && !StoryPending)
        {
            return;
        }
        if (WindowManager.NeuroNetDialogOpen && CurrentWindow == null)
        {
            return;
        }

        for (Window3D? window = Child; window != null; window = window.Next)
        {
            if (window == ClosingWindow && ((IButtonScaler)this).IsActive())
            {
                continue;
            }
            if (window == CurrentWindow && !((IButtonMover)this).IsActive())
            {
                WindowManager.DrawChildren(window);
            }
            else if (window.Visible)
            {
                window.Draw();
            }
        }
        NeuroNetNavMap.OpenPending();
    }

    public virtual bool Handle(int @event)
    {
        if (@event == UserCommand.StoryStar)
        {
            if (WindowManager.NeuroNetDialogOpen || !Mouse.IsEnabled() || FrameTiming.IsSuspended() || LocationController.Instance.ChangingLocation)
            {
                return false;
            }
        }
        else if (NeuroNet.IsUnavailable())
        {
            return false;
        }

        switch (@event)
        {
            case UserCommand.DisplayLastObjective:
                NeuroNetStoryStar.RequeueLastObjective();
                return true;

            case UserCommand.StackableCancel:
                CloseWindow();
                return true;

            case UserCommand.InventoryClose:
                if (CurrentWindow == Buttons[1])
                {
                    CloseWindow();
                }
                else
                {
                    InventoryAfterDealerCloses = false;
                    OpenWindow(Buttons[1], UserCommand.Inventory);
                }
                return true;

            case UserCommand.NavMap:
            case UserCommand.PlayerStatistics:
            case UserCommand.Inventory:
            case UserCommand.StoryStar:
            case UserCommand.ChatWindow:
            case UserCommand.GroupWindow:
            case UserCommand.Help:
            {
                WindowControl? window = Buttons[ButtonSlot((uint)@event)];
                if (CurrentWindow == window)
                {
                    if (WindowManager.Find("NN_Dealer") != null)
                    {
                        InventoryAfterDealerCloses = true;
                    }
                    CloseWindow();
                    return true;
                }

                InventoryAfterDealerCloses = false;
                InventoryAfterButtonsStop = false;
                if (WindowManager.Find("NN_Dealer") != null && (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive()))
                {
                    InventoryAfterButtonsStop = true;
                    return false;
                }
                OpenWindow(window, (uint)@event);
                return true;
            }
        }
        return false;
    }

    public void OpenWindow(WindowControl? window, uint id)
    {
        if (WaitingWindow == null && WindowManager.NeuroNetDialogOpen)
        {
            return;
        }
        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive())
        {
            return;
        }
        if (NeuroNetTrade.OpenWindow != null)
        {
            ClientMain.Server!.TerminateTrade(Player.ClientId, TradeResult.Stopped);
            NeuroNetTrade.OpenWindow.CloseTrade();
        }
        if (window == CurrentWindow)
        {
            return;
        }
        NavBar.ResumePendingEntry(true);

        if (CurrentWindow != null)
        {
            WaitingId = id;
            WaitingWindow = window;
            CloseWindow();
            return;
        }

        InterfaceSound.PlayOrRestart(InterfaceSound.MotionSwish);
        window!.Show();
        ((IButtonMover)this).Begin(MoveAndScaleTime);
        ((IButtonMover)this).Add(window, window.HomePosition, OpenPosition(ButtonSlot(id)));
        CurrentWindow = window;
        OpenId = (int)id;
        ((Event.IHandler)this).AddCancel();
        SelectRoots();
    }

    public void Close()
    {
        if (CurrentWindow != null)
        {
            CurrentWindow.Hide();
        }
        CurrentWindow = null;
        DestroyBackground();
        ((IButtonMover)this).Finish();
    }

    public void CloseWindow()
    {
        if (((IButtonMover)this).IsActive() || ((IButtonScaler)this).IsActive() || CurrentWindow == null)
        {
            return;
        }
        string? name = WindowName((uint)OpenId);
        if (name == null)
        {
            return;
        }

        InterfaceSound.PlayOrRestart(InterfaceSound.MotionSwish);
        ClosingWindow = CurrentWindow;
        ClosingId = (uint)OpenId;
        ClosingToolTip = OpenToolTip;
        int slot = ButtonSlot(ClosingId);
        ClosingPosition = OpenPosition(slot);
        Window3D? window = WindowManager.Find(name);
        if (window != null)
        {
            window.HandleCommand(WindowCommand.Hide, null, 0);
        }
        MakeBackground(1.0f);
        ((IButtonScaler)this).Begin(MoveAndScaleTime);
        ((IButtonScaler)this).Add(WindowBackground, 1.0f, OpenScale(slot));
        CurrentWindow = null;
        SelectRoots();
    }

    public virtual void ScaleDone()
    {
        if (ClosingWindow != null)
        {
            DestroyBackground();
            if (!((IButtonMover)this).IsActive())
            {
                ((IButtonMover)this).Begin(MoveAndScaleTime);
            }
            ClosingWindow.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
            ((IButtonMover)this).Add(ClosingWindow, ClosingPosition, ClosingWindow.HomePosition);
            ClosingWindow.ToolTip = ClosingToolTip;
            ((Event.IHandler)this).RemoveCancel();
            return;
        }
        if (CurrentWindow == null)
        {
            return;
        }

        if (OpenId != UserCommand.Inventory || BigInfocard)
        {
            DestroyBackground();
        }
        BigInfocard = false;
        string? name = WindowName((uint)OpenId);
        if (name == null)
        {
            return;
        }

        if (!StoryPending && WindowManager.NeuroNetDialogOpen)
        {
            CurrentWindow.Hide();
            CurrentWindow = null;
            SelectRoots();
            return;
        }

        Window3D? window = WindowManager.Find(name);
        if (window == null)
        {
            window = WindowManager.CreateWindow(name, name, CurrentWindow, null);
        }
        else
        {
            WindowManager.SetParent(window, CurrentWindow);
        }
        OpenToolTip = CurrentWindow.ToolTip;
        CurrentWindow.ToolTip = 0;
        if (window == null)
        {
            return;
        }

        CurrentWindow.MoveTo(WindowPositions[ButtonSlot((uint)OpenId)]);
        window.HandleCommand(WindowCommand.Show, null, 0);
        window.Show();
        InterfaceSound.PlayOrRestart(InterfaceSound.WindowOpen);
        ((Event.IHandler)this).AddCancel();
        SelectRoots();
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.HandlesToolTip && (((IButtonScaler)this).IsActive() || ((IButtonMover)this).IsActive()))
        {
            return true;
        }
        return base.HandleMessage(message, sender, value);
    }

    public virtual void MoveDone()
    {
        if (((IButtonScaler)this).IsActive())
        {
            ScaleDone();
        }
        if (ClosingWindow != null)
        {
            ClosingWindow.Hide();
            ClosingWindow = null;
            SelectRoots();
        }
        if (CurrentWindow != null)
        {
            int slot = ButtonSlot((uint)OpenId);
            MakeBackground(OpenScale(slot));
            ((IButtonScaler)this).Begin(MoveAndScaleTime);
            ((IButtonScaler)this).Add(WindowBackground, OpenScale(slot), 1.0f);
            return;
        }

        DestroyBackground();
        if (WaitingWindow != null)
        {
            OpenWindow(WaitingWindow, WaitingId);
            WaitingWindow = null;
        }
    }

    public void MakeBackground(float scale)
    {
        DestroyBackground();
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        int slot = ButtonSlot((uint)OpenId);
        if (BigInfocard)
        {
            WindowBackground = CreateStatic("ScaledBackground",
                "Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp", new Vector(0.0f, -0.086f, -1.288f), null,
                zero, false, false, false, true, false, false, 0);
        }
        else
        {
            WindowBackground = CreateStatic("ScaledBackground", s_backgroundModels[slot], BackgroundPositions[slot], null,
                zero, false, false, false, true, false, false, 0);
        }

        int instance = WindowBackground!.Object.GetInstance();
        Transform backgroundTransform = Transform.Identity;
        backgroundTransform.Translation = EngineHost.Engine.GetTransform(instance).Translation;
        backgroundTransform.Orientation.Scale(scale);
        EngineHost.Engine.SetTransform(instance, backgroundTransform);
        EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }

    public void DestroyBackground()
    {
        if (WindowBackground != null)
        {
            WindowManager.Destroy(WindowBackground);
            WindowBackground = null;
        }
    }

    public bool IsWindowOpen()
    {
        return CurrentWindow != null;
    }

    public void SetGroupRed(bool red)
    {
        Buttons[GroupSlot]!.SetCustomColor(InterfaceColors.Red, red);
        Roots[GroupSlot]!.SetCustomColor(InterfaceColors.Red, red);
    }

    public void SetGroupRequest(int request)
    {
        if (request < 0 || request > 2)
        {
            return;
        }
        Transform modelTransform = Transform.Identity;
        SwapModel((ButtonControl?)Buttons[GroupSlot], s_groupModels[request], ref modelTransform);
        SwapModel((ButtonControl?)Roots[GroupSlot], s_groupModels[request], ref modelTransform);
    }

    public void UseBigInfocard()
    {
        BigInfocard = true;
    }

    public void SetStoryPending(bool pending)
    {
        StoryPending = pending;
    }

    public bool IsStoryPending()
    {
        return StoryPending;
    }

    internal const float MoveAndScaleTime = 0.3f;
    internal static string?[] s_backgroundModels = new string?[] { "Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Chat\\CHAT_background.cmp", "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp" };
    internal const int IdsNavMapTip = 1020;
    internal const int IdsInventoryTip = 1005;
    internal const int IdsMissionLogTip = 1057;
    internal const int IdsPlayerInfoTip = 1375;
    internal const int IdsHelpTip = 1392;
    internal const int IdsChatTip = 1077;
    internal const int IdsGroupTip = 1376;
    internal static string?[] s_groupModels = new string?[] { "interface\\NeuroNet\\icons\\NN_request.3db", "interface\\NeuroNet\\icons\\NN_traderequest.3db", "interface\\NeuroNet\\icons\\NN_grouprequest.3db" };
    internal const int GroupSlot = 6;

    internal static int ButtonSlot(uint id)
    {
        switch (id)
        {
            case UserCommand.Inventory:
                return 1;
            case UserCommand.StoryStar:
                return 2;
            case UserCommand.PlayerStatistics:
                return 3;
            case UserCommand.Help:
                return 4;
            case UserCommand.ChatWindow:
                return 5;
            case UserCommand.GroupWindow:
                return GroupSlot;
        }
        return 0;
    }

    internal static string? WindowName(uint id)
    {
        switch (id)
        {
            case UserCommand.NavMap:
                return "NeuroNetNavMap";
            case UserCommand.Inventory:
                return "NN_Inventory";
            case UserCommand.StoryStar:
                return "NeuroNetStoryStar";
            case UserCommand.PlayerStatistics:
                return "NN_PlayerInfo";
            case UserCommand.Help:
                return "NN_Help";
            case UserCommand.ChatWindow:
                return "ChatControl";
            case UserCommand.GroupWindow:
                return "NN_GroupControl";
        }
        return null;
    }

    internal static void SwapModel(ButtonControl? control, string? model, ref global::Liberty.Engine.Mathematics.Transform modelTransform)
    {
        if (control!.Object.GetInstance() != -1)
        {
            modelTransform = EngineHost.Engine.GetTransform(control.Object.GetInstance());
        }
        control.ModelFile = model!;
        control.Object.Release();
        control.Object.Load(model, null, false);
        if (control.Object.GetInstance() != -1)
        {
            EngineHost.Engine.SetTransform(control.Object.GetInstance(), modelTransform);
            EngineHost.Engine.UpdateInstance(control.Object.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }
    }
}
