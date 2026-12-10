
namespace Liberty.Client;
using static Liberty.Client.NN_Buttons_cpp;

public partial class NN_MainButton
{
    public NN_MainButton()
    {
        openWindow = null;
        closingWindow = null;
        openId = 0;
        closingId = 0;
        closingPosition = new Vector(0.0f, 0.0f, 0.0f);
        windowBackground = null;
        waitingWindow = null;
        infoCard = false;
        dealerOpen = false;
        moving = false;
        openMainButton = this;
        storyPending = false;
    }

    protected override void Destruct()
    {
        if (openMainButton == this)
        {
            openMainButton = null;
        }
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            background = create_static("NNBackground", "Interface\\HUD\\HUD_nnbox5.cmp", new Vector(0.403f, 0.366f, -1.0f),
                null, zero, false, false, false, true, false, false, true, 0, 0, false, zero);
        }
        else
        {
            background = create_static("NNBackground", "Interface\\HUD\\HUD_nnbox7.cmp", new Vector(0.362f, 0.366f, -1.0f),
                null, zero, false, false, false, true, false, false, true, 0, 0, false, zero);
        }

        Vector size = new Vector(0.018f, 0.018f, 0.0f);
        void createPair(string? name, string? rootName, string? model, in Vector position,
            int toolTip, int @event, ref ButtonControl? button, ref ButtonControl? root)
        {
            button = create_button_control(name, model, null, "ui_select_item", null, position, null, size, false,
                false, false, false, 0, 0, 0);
            button!.homePosition = position;
            button.hide();
            root = create_button_control(rootName, model, null, "ui_select_item", null, position, null, size,
                false, false, false, false, toolTip, 0, @event);
            root!.handle_message(BUTTON_SET_ROTATE, 1, 0);
        }

        createPair("NNNavmapButton", "NNNavmapButtonRoot", "interface\\NeuroNet\\icons\\NN_Map.3db",
            new Vector(0.45600003f, 0.459f, -1.25f), IDS_NAV_MAP_TIP, USER_NAV_MAP, ref navMapButton, ref navMapRoot);
        createPair("NNInventoryButton", "NNInventoryButtonRoot", "interface\\NeuroNet\\icons\\NN_Inventory.3db",
            new Vector(0.504f, 0.459f, -1.25f), IDS_INVENTORY_TIP, USER_INVENTORY, ref inventoryButton, ref inventoryRoot);
        createPair("NNMissionLogButton", "NNMissionLogButtonRoot", "interface\\NeuroNet\\icons\\NN_storystar.3db",
            new Vector(0.40800002f, 0.459f, -1.25f), IDS_MISSION_LOG_TIP, USER_STORY_STAR, ref missionLogButton, ref missionLogRoot);
        createPair("NNPlayerInfoButton", "NNPlayerInfoButtonRoot", "interface\\NeuroNet\\icons\\NN_PlayerStatus.3db",
            new Vector(0.55200005f, 0.459f, -1.25f), IDS_PLAYER_INFO_TIP, USER_PLAYER_STATS, ref playerInfoButton,
            ref playerInfoRoot);
        createPair("NNHelpButton", "NNHelpButtonRoot", "interface\\NeuroNet\\icons\\NN_info.3db",
            new Vector(0.6f, 0.459f, -1.25f), IDS_HELP_TIP, USER_HELP, ref helpButton, ref helpRoot);
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            createPair("NNChatButton", "NNChatButtonRoot", "interface\\NeuroNet\\icons\\NN_Chat.3db",
                new Vector(0.36f, 0.459f, -1.25f), IDS_CHAT_TIP, USER_CHAT_WINDOW, ref chatButton, ref chatRoot);
            createPair("NNGroupButton", "NNGroupButtonRoot", GROUP_MODELS[0], new Vector(0.31200004f, 0.459f, -1.25f),
                IDS_GROUP_TIP, USER_GROUP_WINDOW, ref groupButton, ref groupRoot);
        }
        else
        {
            chatButton = null;
            groupButton = null;
            chatRoot = null;
            groupRoot = null;
        }

        foreach (int @event in new int[] { USER_NAV_MAP, USER_INVENTORY, USER_STORY_STAR, USER_PLAYER_STATS, USER_HELP, USER_CHAT_WINDOW,
            USER_GROUP_WINDOW, USER_DISPLAY_LAST_OBJECTIVE, USER_INVENTORY_CLOSE })
        {
            ((Event.Handler)this).add(@event);
        }

        buttons[0] = navMapButton;
        buttons[1] = inventoryButton;
        buttons[2] = missionLogButton;
        buttons[3] = playerInfoButton;
        buttons[4] = helpButton;
        buttons[5] = chatButton;
        buttons[6] = groupButton;
        roots[0] = navMapRoot;
        roots[1] = inventoryRoot;
        roots[2] = missionLogRoot;
        roots[3] = playerInfoRoot;
        roots[4] = helpRoot;
        roots[5] = chatRoot;
        roots[6] = groupRoot;

        buttonPositions[0] = new Vector(0.0f, 0.06f, -1.25f);
        buttonPositions[1] = new Vector(0.0f, 0.07f, -1.25f);
        buttonPositions[2] = new Vector(0.0f, 0.07f, -1.25f);
        buttonPositions[3] = new Vector(0.0f, 0.08f, -1.25f);
        buttonPositions[4] = new Vector(0.0f, 0.08f, -1.25f);
        buttonPositions[5] = new Vector(0.0f, 0.055f, -1.0f);
        buttonPositions[6] = new Vector(0.0f, 0.05f, -1.0f);

        windowPositions[0] = new Vector(-0.62f, 0.3f, -1.25f);
        windowPositions[1] = new Vector(0.0f, 0.076f, -1.288f);
        windowPositions[2] = new Vector(0.0f, 0.076f, -1.288f);
        windowPositions[3] = new Vector(0.0f, 0.076f, -1.288f);
        windowPositions[4] = new Vector(0.0f, 0.076f, -1.288f);
        windowPositions[5] = new Vector(0.0f, 0.0f, -1.0f);
        windowPositions[6] = new Vector(0.0f, 0.0f, -1.0f);

        backgroundPositions[0] = new Vector(0.0f, 0.07f, -1.47f);
        backgroundPositions[1] = new Vector(0.0f, 0.076f, -1.288f);
        backgroundPositions[2] = new Vector(0.0f, 0.076f, -1.288f);
        backgroundPositions[3] = new Vector(0.0f, 0.076f, -1.288f);
        backgroundPositions[4] = new Vector(0.0f, 0.076f, -1.288f);
        backgroundPositions[5] = new Vector(0.0f, 0.055f, -1.0f);
        backgroundPositions[6] = new Vector(0.0f, 0.05f, -1.0f);

        closeScales[0] = 0.08f;
        closeScales[1] = 0.05f;
        closeScales[2] = 0.05f;
        closeScales[3] = 0.05f;
        closeScales[4] = 0.05f;
        closeScales[5] = 0.08f;
        closeScales[6] = 0.08f;

        return base.setup(parent, param);
    }

    public void set_window_position(uint id, in Vector position)
    {
        windowPositions[ButtonSlot(id)] = position;
    }

    public Win3D? get_button(uint id)
    {
        return buttons[ButtonSlot(id)];
    }

    public override void update()
    {
        if (!global::Liberty.Game.Common.Globals.SinglePlayer() && storyPending && openWindow == null && !Timing_IsSuspended())
        {
            Letterbox_Set(0.0f, 3.0f);
            Mouse_SetEnabled(true);
            Mouse_SetCursor("Arrow", false);
            neuroNetDialogOpen = false;
            handle(USER_STORY_STAR);
            neuroNetDialogOpen = true;
        }

        base.update();
        ((ButtonMover)this).Update();
        ((ButtonScaler)this).Update();
        StoryStar_ShowNextObjective();
        Messaging_Update((float)Timing_GetDelta());

        if (dealerOpen && !NeuroNet_IsUnavailable() && Win3D_Find("NN_Dealer") == null && !((ButtonMover)this).IsActive() &&
            !((ButtonScaler)this).IsActive())
        {
            dealerOpen = false;
            KeyMap_SendEvent(USER_INVENTORY, false);
        }
        if (moving && !NeuroNet_IsUnavailable() && Win3D_Find("NN_Dealer") != null && !((ButtonMover)this).IsActive() &&
            !((ButtonScaler)this).IsActive())
        {
            moving = false;
            KeyMap_SendEvent(USER_INVENTORY, false);
        }
    }

    public override void draw()
    {
        if (NeuroNet_IsUnavailable() && !neuroNetDialogOpen)
        {
            if (openWindow != null && !((ButtonMover)this).IsActive() && !interfaceMoving)
            {
                close_window();
            }
            return;
        }
        if (Letterbox_IsOn() && !storyPending)
        {
            return;
        }
        if (neuroNetDialogOpen && openWindow == null)
        {
            return;
        }

        for (Win3D? window = child; window != null; window = window.next)
        {
            if (window == closingWindow && ((ButtonScaler)this).IsActive())
            {
                continue;
            }
            if (window == openWindow && !((ButtonMover)this).IsActive())
            {
                Win3D_DrawChildren(window);
            }
            else if (window.visible)
            {
                window.draw();
            }
        }
        NavMap_OpenPending();
    }

    public virtual bool handle(int @event)
    {
        if (@event == USER_STORY_STAR)
        {
            if (neuroNetDialogOpen || !Mouse_IsEnabled() || Timing_IsSuspended() || locationController.changing_location)
            {
                return false;
            }
        }
        else if (NeuroNet_IsUnavailable())
        {
            return false;
        }

        switch (@event)
        {
            case USER_DISPLAY_LAST_OBJECTIVE:
                StoryStar_RequeueLastObjective();
                return true;

            case USER_STACKABLE_CANCEL:
                close_window();
                return true;

            case USER_INVENTORY_CLOSE:
                if (openWindow == buttons[1])
                {
                    close_window();
                }
                else
                {
                    dealerOpen = false;
                    open_window(buttons[1], USER_INVENTORY);
                }
                return true;

            case USER_NAV_MAP:
            case USER_PLAYER_STATS:
            case USER_INVENTORY:
            case USER_STORY_STAR:
            case USER_CHAT_WINDOW:
            case USER_GROUP_WINDOW:
            case USER_HELP:
            {
                WinControl? window = buttons[ButtonSlot((uint)@event)];
                if (openWindow == window)
                {
                    if (Win3D_Find("NN_Dealer") != null)
                    {
                        dealerOpen = true;
                    }
                    close_window();
                    return true;
                }

                dealerOpen = false;
                moving = false;
                if (Win3D_Find("NN_Dealer") != null && (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive()))
                {
                    moving = true;
                    return false;
                }
                open_window(window, (uint)@event);
                return true;
            }
        }
        return false;
    }

    public void open_window(WinControl? window, uint id)
    {
        if (waitingWindow == null && neuroNetDialogOpen)
        {
            return;
        }
        if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive())
        {
            return;
        }
        if (tradeWindow != null)
        {
            Globals.g_pServer!.TerminateTrade(clientID, 0);
            tradeWindow.handle_message(WIN_COMMAND_HIDE, 0, 0);
        }
        if (window == openWindow)
        {
            return;
        }
        NavBar_ResumePendingEntry(true);

        if (openWindow != null)
        {
            waitingId = id;
            waitingWindow = window;
            close_window();
            return;
        }

        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);
        window!.show();
        ((ButtonMover)this).Begin(BUTTON_TIME);
        ((ButtonMover)this).Add(window, window.homePosition, open_position(ButtonSlot(id)));
        openWindow = window;
        openId = (int)id;
        ((Event.Handler)this).add_cancel(0);
        select_roots();
    }

    public void close()
    {
        if (openWindow != null)
        {
            openWindow.hide();
        }
        openWindow = null;
        destroy_background();
        ((ButtonMover)this).Finish();
    }

    public void close_window()
    {
        if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive() || openWindow == null)
        {
            return;
        }
        string? name = WindowName((uint)openId);
        if (name == null)
        {
            return;
        }

        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);
        closingWindow = openWindow;
        closingId = (uint)openId;
        closingToolTip = openToolTip;
        int slot = ButtonSlot(closingId);
        closingPosition = open_position(slot);
        Win3D? window = Win3D_Find(name);
        if (window != null)
        {
            window.handle_command(WIN_COMMAND_HIDE, 0, 0);
        }
        make_background(1.0f);
        ((ButtonScaler)this).Begin(BUTTON_TIME);
        ((ButtonScaler)this).Add(windowBackground, 1.0f, open_scale(slot));
        openWindow = null;
        select_roots();
    }

    public virtual void ScaleDone()
    {
        if (closingWindow != null)
        {
            destroy_background();
            if (!((ButtonMover)this).IsActive())
            {
                ((ButtonMover)this).Begin(BUTTON_TIME);
            }
            closingWindow.move_to(new Vector(0.0f, 0.0f, 0.0f));
            ((ButtonMover)this).Add(closingWindow, closingPosition, closingWindow.homePosition);
            closingWindow.toolTip = closingToolTip;
            ((Event.Handler)this).remove_cancel(0);
            return;
        }
        if (openWindow == null)
        {
            return;
        }

        if (openId != USER_INVENTORY || infoCard)
        {
            destroy_background();
        }
        infoCard = false;
        string? name = WindowName((uint)openId);
        if (name == null)
        {
            return;
        }

        if (!storyPending && neuroNetDialogOpen)
        {
            openWindow.hide();
            openWindow = null;
            select_roots();
            return;
        }

        Win3D? window = Win3D_Find(name);
        if (window == null)
        {
            window = Win3D_CreateWindow(name, name, openWindow, 0);
        }
        else
        {
            Win3D_SetParent(window, openWindow);
        }
        openToolTip = openWindow.toolTip;
        openWindow.toolTip = 0;
        if (window == null)
        {
            return;
        }

        openWindow.move_to(windowPositions[ButtonSlot((uint)openId)]);
        window.handle_command(WIN_COMMAND_SHOW, 0, 0);
        window.show();
        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WINDOW_OPEN);
        ((Event.Handler)this).add_cancel(0);
        select_roots();
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == WIN_HANDLES_TOOLTIP && (((ButtonScaler)this).IsActive() || ((ButtonMover)this).IsActive()))
        {
            return 1;
        }
        return base.handle_message(message, arg1, arg2);
    }

    public virtual void MoveDone()
    {
        if (((ButtonScaler)this).IsActive())
        {
            ScaleDone();
        }
        if (closingWindow != null)
        {
            closingWindow.hide();
            closingWindow = null;
            select_roots();
        }
        if (openWindow != null)
        {
            int slot = ButtonSlot((uint)openId);
            make_background(open_scale(slot));
            ((ButtonScaler)this).Begin(BUTTON_TIME);
            ((ButtonScaler)this).Add(windowBackground, open_scale(slot), 1.0f);
            return;
        }

        destroy_background();
        if (waitingWindow != null)
        {
            open_window(waitingWindow, waitingId);
            waitingWindow = null;
        }
    }

    public void make_background(float scale)
    {
        destroy_background();
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        int slot = ButtonSlot((uint)openId);
        if (infoCard)
        {
            windowBackground = create_static("ScaledBackground",
                "Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp", new Vector(0.0f, -0.086f, -1.288f), null,
                zero, false, false, false, true, false, false, true, 0, 0, false, zero);
        }
        else
        {
            windowBackground = create_static("ScaledBackground", BACKGROUNDS[slot], backgroundPositions[slot], null,
                zero, false, false, false, true, false, false, true, 0, 0, false, zero);
        }

        int instance = windowBackground!.@object.get_instance();
        Transform transform = Transform.Identity;
        transform.Translation = DALib.Engine.GetTransform(instance).Translation;
        transform.Orientation.Scale(scale);
        DALib.Engine.SetTransform(instance, transform);
        DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }

    public void destroy_background()
    {
        if (windowBackground != null)
        {
            Win3D_Destroy(windowBackground);
            windowBackground = null;
        }
    }

    public bool is_window_open()
    {
        return openWindow != null;
    }

    public void set_group_red(bool red)
    {
        groupButton!.handle_message(WIN_SET_COLOR, MsgArg.Of(colorRed), red);
        groupRoot!.handle_message(WIN_SET_COLOR, MsgArg.Of(colorRed), red);
    }

    public void set_group_request(int request)
    {
        if (request < 0 || request > 2)
        {
            return;
        }
        Transform transform = Transform.Identity;
        SwapModel(groupButton, GROUP_MODELS[request], ref transform);
        SwapModel(groupRoot, GROUP_MODELS[request], ref transform);
    }

    public void use_info_card()
    {
        infoCard = true;
    }

    public void set_story_pending(bool pending)
    {
        storyPending = pending;
    }

    public bool is_story_pending()
    {
        return storyPending;
    }
}

internal static partial class NN_Buttons_cpp
{
    internal static WINFACTORY<NN_MainButton> factory;
    internal const float BUTTON_TIME = 0.3f;
    internal static string?[] BACKGROUNDS = new string?[] { "Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", "Interface\\NeuroNet\\Chat\\CHAT_background.cmp", "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp" };
    internal const int IDS_NAV_MAP_TIP = 1020;
    internal const int IDS_INVENTORY_TIP = 1005;
    internal const int IDS_MISSION_LOG_TIP = 1057;
    internal const int IDS_PLAYER_INFO_TIP = 1375;
    internal const int IDS_HELP_TIP = 1392;
    internal const int IDS_CHAT_TIP = 1077;
    internal const int IDS_GROUP_TIP = 1376;
    internal static string?[] GROUP_MODELS = new string?[] { "interface\\NeuroNet\\icons\\NN_request.3db", "interface\\NeuroNet\\icons\\NN_traderequest.3db", "interface\\NeuroNet\\icons\\NN_grouprequest.3db" };

    internal static int ButtonSlot(uint id)
    {
        switch (id)
        {
            case USER_INVENTORY:
                return 1;
            case USER_STORY_STAR:
                return 2;
            case USER_PLAYER_STATS:
                return 3;
            case USER_HELP:
                return 4;
            case USER_CHAT_WINDOW:
                return 5;
            case USER_GROUP_WINDOW:
                return 6;
        }
        return 0;
    }

    internal static string? WindowName(uint id)
    {
        switch (id)
        {
            case USER_NAV_MAP:
                return "NeuroNetNavMap";
            case USER_INVENTORY:
                return "NN_Inventory";
            case USER_STORY_STAR:
                return "NeuroNetStoryStar";
            case USER_PLAYER_STATS:
                return "NN_PlayerInfo";
            case USER_HELP:
                return "NN_Help";
            case USER_CHAT_WINDOW:
                return "ChatControl";
            case USER_GROUP_WINDOW:
                return "NN_GroupControl";
        }
        return null;
    }

    internal static void SwapModel(ButtonControl? control, string? model, ref Transform transform)
    {
        if (control!.@object.get_instance() != -1)
        {
            transform = DALib.Engine.GetTransform(control.@object.get_instance());
        }
        control.modelFile = model!;
        control.@object.release();
        control.@object.load(model, null, false);
        if (control.@object.get_instance() != -1)
        {
            DALib.Engine.SetTransform(control.@object.get_instance(), transform);
            DALib.Engine.UpdateInstance(control.@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }
    }
}
