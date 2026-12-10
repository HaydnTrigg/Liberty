
namespace Liberty.Client;
using static Liberty.Client.HUD_Target_cpp;

public partial class HUD_Target
{
    private static readonly int[] ctor_EVENTS = new int[]
    {
        USER_TARGET, USER_NEXT_SUBTARGET, USER_PREV_SUBTARGET, USER_TARGET_CHANGED, USER_CONTACT_LIST,
        USER_SWITCH_TO_TARGET, USER_FORMATION_LIST, USER_TRACTOR_BEAM, USER_NEXT_ENEMY, USER_PREV_ENEMY,
        USER_CLOSEST_ENEMY, USER_FIRE_FORWARD, USER_GROUP_INVITE, USER_TRADE_REQUEST, USER_CLEAR_TARGET,
        USER_SCAN_CARGO
    };

    public HUD_Target(INI_Reader ini)
    {
        hudTarget = this;
        openPosition = new Vector(-0.296f, -0.367f, 0.0f);
        nameText = null;
        subTargetText = null;
        scanButton = null;
        tractorButton = null;
        tradeButton = null;
        previousButton = null;
        nextButton = null;
        commButton = null;
        requestGroupButton = null;
        mode = TARGET_MODE_CONTACT_LIST;
        shownMode = TARGET_MODE_CONTACT_LIST;
        HUDItem_state.name = "Target";
        setup(null, 0);
        name = "HUD_Target";
        viewCenter = new Vector(-0.387f, -0.29f, -1.0f);
        type = "HUD_Target";
        viewHalfWidth = 0.11f;
        viewHalfHeight = 0.11f;
        viewObject.CopyFrom((IObjRW?)null);
        hadObject = false;
        detailsTimer = 0.0f;
        partIndex = 0;
        partCount = 0;
        scannerOpen = false;
        scanRestart = true;
        scanTime = 0.0f;
        scanCount = 0;
        hostile = false;
        rankShown = -1.0f;
        rank = 0.0f;
        formationShown = false;
        smallFont = Font.FindFont("HudSmall");
        playerNameFont = Font.FindFont("PlayerName");

        foreach (int @event in ctor_EVENTS)
        {
            ((Event.Handler)this).add(@event);
        }

        firstUpdate = true;
    }

    protected override void Destruct()
    {
        hudTarget = null;
        title.Delete();
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        frameWindow = create_static("TargetBackground", "Interface\\hud\\HUD_target.cmp", new Vector(-0.3405f, -0.243f, -0.91f),
            null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
            new Vector(0.0f, 0.0f, 0.0f));
        minimizedFrame = create_static("TargetMinimizedFrame", "Interface\\hud\\HUD_target_min.cmp",
            new Vector(-0.4105f, -0.37f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
            true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
        size = new WinSize(0.109f, 0.02f, 0.0f);
        mouseAreaOffset = new Vector(-0.402f, -0.371f, 0.0f);
        openButton = create_button_control("HudTargetOpen", "interface\\hud\\hud_ShipTarget.3db", null, "ui_window_open",
            null, openPosition, null, new Vector(0.02f, 0.02f, 0.0f), false, true, false, false, 0x3FE, 0, 0);
        openButton!.handle_message(BUTTON_SET_ROTATE, 1, 0);

        nameText = create_text("TargetShipName", "HudSmall", new Vector(-0.488f, -0.2f, 0.0f), null, 0.205f, 0.03f, 1.0f, 0,
            1, 0, true);
        nameText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
        nameText.homePosition = new Vector(-0.488f, -0.2f, 0.0f);
        subTargetText = create_text("SubtargetName", "HudSmall", new Vector(-0.488f, -0.218f, 0.0f), null, 0.205f, 0.03f,
            1.0f, 0, 1, 0, true);
        subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
        subTargetText.homePosition = new Vector(-0.488f, -0.218f, 0.0f);

        previousButton = create_button_control("TargetPreviousButton", "interface\\hud\\HUD_previoussub.3db", null,
            "ui_item_select", null, new Vector(-0.262f, -0.237f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x420, 0, 0);
        nextButton = create_button_control("TargetNextButton", "interface\\hud\\HUD_nextsub.3db", null, "ui_item_select",
            null, new Vector(-0.262f, -0.268f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true, false, false,
            0x41F, 0, 0);
        scanButton = create_button_control("TargetScanButton", "interface\\hud\\HUD_scanshipinactive.3db", null,
            "ui_item_select", null, new Vector(-0.411f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x440, 0, USER_SCAN_CARGO);
        tractorButton = create_button_control("TargetTractorButton", "interface\\hud\\HUD_tractorbeam2.3db", null,
            "ui_item_select", null, new Vector(-0.411f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0xBC2, 0, USER_TRACTOR_BEAM);
        commButton = create_button_control("TargetCommButton", "interface\\hud\\HUD_communication.3db", null,
            "ui_item_select", null, new Vector(-0.445f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x3FD, 0, 0);
        requestGroupButton = create_button_control("TargetRequestGroupButton", "interface\\hud\\HUD_grouprequest.3db",
            null, "ui_item_select", null, new Vector(-0.445f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false,
            true, false, false, 0x621, 0, 0);
        tradeButton = create_button_control("TargetTradeButton", "interface\\hud\\HUD_trade.3db", null, "ui_item_select",
            null, new Vector(-0.202f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true, false, false, 0xBC3,
            0, 0);
        closeButton = create_button_control("TargetCloseButton", "interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(-0.386f, -0.308f, -0.5f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, (int)IDS_CLOSE, 0, 0);
        contactListButton = create_button_control("SwitchToContactList", "interface\\hud\\HUD_contactlist.3db", null,
            "ui_select_item", null, new Vector(-0.343f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x448, 0, USER_CONTACT_LIST);
        targetButton = create_button_control("SwitchToTarget", "interface\\HUD\\HUD_targetedobject.3db", null,
            "ui_select_item", null, new Vector(-0.377f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x5FF, 0, USER_SWITCH_TO_TARGET);
        nextEnemyButton = create_button_control("NextEnemyButton", "interface\\HUD\\HUD_nextenemy.3db", null,
            "ui_select_item", null, new Vector(-0.479f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x3E2, 0, USER_CLOSEST_ENEMY);
        formationList = create_button_control("FormationList", "interface\\HUD\\HUD_formation.3db", null,
            "ui_select_item", null, new Vector(-0.278f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x60C, 0, USER_FORMATION_LIST);
        formationList!.handle_message(WIN_HIDE, 1, 0);
        rankText = create_text("TargetRankText", "HudSmall", new Vector(-0.49f, -0.361f, 0.0f), null, 0.228f, 0.03f, 0.9f,
            0, 1, 0x574, true);

        set_buttons(true);
        previousButton!.handle_message(WIN_HIDE, 1, 0);
        nextButton!.handle_message(WIN_HIDE, 1, 0);
        tradeButton!.handle_message(WIN_HIDE, 1, 0);
        contactListButton!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
        targetButton!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);

        title.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_NOTICE_STYLE)));
        if (RichText_ReadInfocard(TITLE_INFOCARD, title))
        {
            RichText_RemoveLastParagraph(title);
        }
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        move_to(transform.Translation);
        return setup_Own(parent, param);
    }

    public override void set_buttons(bool on)
    {
        frameWindow!.handle_message(WIN_HIDE, on, 0);
        nameText!.handle_message(WIN_HIDE, on, 0);
        subTargetText!.handle_message(WIN_HIDE, on, 0);
        closeButton!.handle_message(WIN_HIDE, on, 0);
        rankText!.handle_message(WIN_HIDE, on, 0);
        previousButton!.handle_message(WIN_HIDE, on, 0);
        nextButton!.handle_message(WIN_HIDE, on, 0);
        tradeButton!.handle_message(WIN_HIDE, on, 0);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == WIN_CLICKED)
        {
            if (arg1 == MsgArg.Of(closeButton))
            {
                toggle();
                return 1;
            }
            if (viewObject.get() != null)
            {
                if (arg1 == MsgArg.Of(nextButton))
                {
                    target_next_part();
                    show_names();
                    subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
                    return 1;
                }
                if (arg1 == MsgArg.Of(previousButton))
                {
                    target_previous_part();
                    show_names();
                    subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
                    return 1;
                }
                if (arg1 == MsgArg.Of(requestGroupButton))
                {
                    if (Space_GetPlayer() != null && viewObject.get() != null)
                    {
                        CShip? ship = CShip.cast(view_object());
                        if (ship != null && ship.ownerPlayer != 0)
                        {
                            return KeyMap_SendEvent(USER_GROUP_INVITE, false) ? 1 : 0;
                        }
                    }
                    return 1;
                }
                if (arg1 == MsgArg.Of(commButton))
                {
                    GameObject? player = Space_GetPlayer();
                    if (player != null && viewObject.get() != null)
                    {
                        Globals.g_pServer.Hail(player.get_id(), viewObject.get()!.get_id(), Player_GetSystem());
                    }
                    return 1;
                }
                if (arg1 == MsgArg.Of(tradeButton))
                {
                    return KeyMap_SendEvent(USER_TRADE_REQUEST, false) ? 1 : 0;
                }
            }
        }
        return base.handle_message(message, arg1, arg2);
    }

    public override void draw()
    {
        if (Space_IsLoading() || Letterbox_IsOn())
        {
            return;
        }

        if ((((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive()) && tradeButton != null && tradeButton.visible)
        {
            tradeButton.draw();
        }
        if (((ButtonScaler)this).IsActive())
        {
            frameWindow!.draw();
        }
        else
        {
            base.draw();
        }
    }

    public override void update()
    {
        if (firstUpdate)
        {
            firstUpdate = false;
            if (HUD_HasInterfaceState(INTERFACE_TARGET_OPEN) != shown)
            {
                toggle();
            }
        }

        IObjRW? targetTarget = verify_target();
        if (targetTarget != null && HUDItem_state.target.get() != null)
        {
            Simple? @object = (Simple?)ObjDB_FindByID(targetTarget.get_id(), (int)OBJDB_SHIP);
            if (@object != null)
            {
                CShip? other = CShip.cast(@object.CBase_state.cobj);
                if (other != null && other.cloakPercentage >= 1.0f)
                {
                    HUDItem_state.target.get()!.set_target(null, SUBOBJ_ID_NONE, (int)clientID);
                }
                else if (!@object.listed)
                {
                    Vector offset = HUDItem_state.target.get()!.get_position() - @object.get_position();
                    if (offset.MagnitudeSquared() > TARGET_RANGE_SQUARED)
                    {
                        HUDItem_state.target.get()!.set_target(null, SUBOBJ_ID_NONE, (int)clientID);
                    }
                }
            }
        }

        if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive())
        {
            openButton!.handle_message(WIN_HIDE, shown && !((ButtonMover)this).IsActive(), 0);
            ((ButtonScaler)this).Update();
            update_trade_button();
            base.update();
            return;
        }

        if (shown)
        {
            bool formation = false;
            GameObject? player = Space_GetPlayer();
            CShip? own = CShip.cast(player);
            if (own != null)
            {
                IBehaviorManager? behavior = own.get_behavior_interface();
                if (behavior != null)
                {
                    formation = behavior.behaviorID == BEHAVIOR_FORMATION;
                }
                if (global::Liberty.Game.Common.Globals.SinglePlayer())
                {
                    if (!formation && own.formationFollowers.size() != 0)
                    {
                        formation = true;
                    }
                }
                else
                {
                    int count = Player_GetFormationCount();
                    bool leader = count != 0 && Player_GetFormationShip(0) == own.get_id();
                    if (own.formationLeader.get() != null || leader)
                    {
                        int members = 0;
                        bool self = false;
                        for (int i = 0; i < count; i++)
                        {
                            uint id = Player_GetFormationShip(i);
                            if (id != 0 && ObjDB_FindByID(id, (int)OBJDB_SHIP) != null)
                            {
                                if (id == player!.get_id())
                                {
                                    self = true;
                                }
                                members++;
                            }
                        }
                        if (members > 1 && self)
                        {
                            formation = true;
                        }
                    }
                }
            }
            formationList!.handle_message(WIN_HIDE, !formation, 0);
            if (!formation && mode == TARGET_MODE_FORMATION)
            {
                mode = TARGET_MODE_CONTACT_LIST;
            }
            formationShown = formation;
        }

        CShip? ship = CShip.cast(watched_object());
        if (ship != null)
        {
            IObjRW? ownTarget = verify_target();
            if (ownTarget == null && hadObject && shown)
            {
                mode = TARGET_MODE_CONTACT_LIST;
            }
            set_object(ownTarget);
            hadObject = viewObject.get() != null;
        }

        if (mode != shownMode)
        {
            contactListButton!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
            targetButton!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);
            formationList!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_FORMATION, 0);
        }

        if (viewObject.get() == null && hostile)
        {
            hostile = false;
            KeyMap_SendEvent(USER_CLOSEST_ENEMY, false);
            if (verify_target() != null)
            {
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_TARGET_CHANGE);
            }
        }

        if (shown && mode != TARGET_MODE_TARGET)
        {
            if (shownMode == TARGET_MODE_TARGET)
            {
                set_hidden(true);
                show();
                frameWindow!.show();
                closeButton!.show();
                contactListButton!.show();
                nextEnemyButton!.show();
                targetButton!.show();
                formationList!.handle_message(WIN_HIDE, !formationShown, 0);
                detailsTimer = REFRESH_TIME;
            }
            shownMode = mode;
            update_Own();
            ((ButtonMover)this).Update();
            ((ButtonScaler)this).Update();
            update_details(false);
            return;
        }

        if (shown && shownMode != TARGET_MODE_TARGET)
        {
            shownMode = mode;
            nameText!.show();
            subTargetText!.show();
            rankText!.show();
            previousButton!.show();
            nextButton!.show();
            tradeButton!.show();
            openButton!.hide();
        }
        base.update();
        if (ship != null && viewObject.get() != null)
        {
            ushort subTarget = ship.get_sub_target();
            bool changed = subTarget != flash.subObj;
            flash.update((float)Timing_GetDelta(), subTarget);
            if (shown && changed)
            {
                show_names();
                subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
            }
        }
        else
        {
            nameText!.handle_message(WIN_HIDE, 1, 0);
            subTargetText!.handle_message(WIN_HIDE, 1, 0);
            rankText!.handle_message(WIN_HIDE, 1, 0);
            previousButton!.hide();
            nextButton!.hide();
            tradeButton!.hide();
        }
        update_details(true);
    }

    public void update_details(bool full)
    {
        detailsTimer += (float)Timing_GetDelta();
        if (detailsTimer <= REFRESH_TIME)
        {
            return;
        }
        detailsTimer -= REFRESH_TIME;

        if (shown && viewObject.get() != null && full)
        {
            if (HUDItem_state.target.get() != null && viewObject.get() != null && nameText != null &&
                subTargetText != null)
            {
                RGBA color = NeuroNet_GetObjectColor(watched_object(), view_object());
                nameText.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
                subTargetText.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
            }
            show_names();
        }

        CShip? ship = CShip.cast(view_object());
        bool parts = viewObject.get() != null && partCount > 0;
        if (ship != null && (ship.type & OBJ_CAPITAL) == 0)
        {
            parts = false;
        }
        if (previousButton != null && full)
        {
            previousButton.handle_message(WIN_HIDE, !(parts && shown), 0);
        }
        if (nextButton != null && full)
        {
            nextButton.handle_message(WIN_HIDE, !(parts && shown), 0);
        }

        if (full)
        {
            if (ship != null)
            {
                if (shown && !((ButtonMover)this).IsActive())
                {
                    rankText!.show();
                    rank = (float)viewObject.get()!.get_toughness();
                    if (rank < 0.0f || rank > 10000.0f)
                    {
                        rank = rankShown;
                    }
                    if (rank != rankShown)
                    {
                        rankShown = rank;
                        string text = "";
                        LoadResourceString(0x619, ref text, neuroNetBufferSize);
                        string buffer = Text.Fit(CFormat.Sprintf(" %d", FloatToInt(rank)), neuroNetBufferSize - 1);
                        text = Text.Fit(text + buffer, neuroNetBufferSize - 1);
                        rankText.handle_message(TEXT_SET_TEXT, text, 0);
                    }
                }
            }
            else
            {
                rankText!.hide();
            }
        }

        CLoot? loot = CLoot.cast(view_object());
        float distance = 999999.0f;
        GameObject? player = Space_GetPlayer();
        if (loot == null && ship != null && player != null)
        {
            distance = (viewObject.get()!.get_position() - player.get_position()).Magnitude();
        }
        if (scanButton != null)
        {
            bool hide = true;
            if (loot == null && ship != null && player != null)
            {
                CShip? own = CShip.cast(player);
                if (own != null)
                {
                    CEScanner? scanner = CEScanner.cast(own.equipManager.FindFirst(CEquip.SCANNER_TYPE));
                    if (scanner != null && distance <= scanner.ScannerArch()!.cargoScanRange)
                    {
                        hide = false;
                    }
                }
            }
            scanButton.handle_message(WIN_HIDE, hide, 0);
            Win3D? window = Win3D_Find("NN_Scanner");
            scannerOpen = window != null;
            scanButton.handle_message(WIN_SET_SELECTED, scannerOpen, 0);
            if (window != null && hide)
            {
                window.handle_command(WIN_COMMAND_HIDE, 0, 0);
            }
        }

        if (tractorButton != null)
        {
            tractorButton.handle_message(WIN_HIDE, loot == null, 0);
        }
        if (commButton != null)
        {
            bool playerShip = ship != null && ship.player;
            commButton.handle_message(WIN_HIDE, ship == null || playerShip, 0);
            requestGroupButton!.handle_message(WIN_HIDE, !playerShip, 0);
        }
        update_trade_button();
    }

    public void update_trade_button()
    {
        CShip? ship = CShip.cast(view_object());
        float distance = 999999.0f;
        GameObject? player = Space_GetPlayer();
        if (ship != null && player != null)
        {
            distance = (viewObject.get()!.get_position() - player.get_position()).Magnitude();
        }
        if (distance > TRADE_RANGE && (tradeRequestSent || tradeWindow != null))
        {
            StopTrade();
        }

        if (tradeButton != null)
        {
            bool show = tradeWindow == null && distance <= TRADE_RANGE && ship != null && ship.ownerPlayer != 0 &&
                ship.ownerPlayer != clientID;
            tradeButton.handle_message(WIN_HIDE, !show, 0);
        }
    }

    public override bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable())
        {
            return false;
        }
        GameObject? player = Space_GetPlayer();
        Ship? playerShip = player != null ? Ship.cast(player) : null;
        if (playerShip == null)
        {
            return false;
        }
        CShip? ship = CShip.cast(player);
        if (ship == null)
        {
            return false;
        }

        switch (@event)
        {
            case USER_FIRE_FORWARD:
                player!.fire_weapons(default, 0, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), (int)clientID);
                return true;

            case USER_PREV_ENEMY:
            {
                IObjRW? enemy = ship.previous_enemy();
                if (enemy != null)
                {
                    playerShip.target_object(enemy, SUBOBJ_ID_NONE);
                }
                return true;
            }
            case USER_NEXT_ENEMY:
            {
                IObjRW? enemy = ship.next_enemy();
                if (enemy != null)
                {
                    playerShip.target_object(enemy, SUBOBJ_ID_NONE);
                }
                return true;
            }
            case USER_CLOSEST_ENEMY:
            {
                IObjRW? enemy = playerShip.find_nearest_enemy(clientID);
                if (enemy != null)
                {
                    playerShip.target_object(enemy, SUBOBJ_ID_NONE);
                }
                return true;
            }

            case USER_TRACTOR_BEAM:
            {
                CShip? watched = CShip.cast(watched_object());
                if (watched != null)
                {
                    playerShip.tractor_object(watched.get_target());
                }
                return true;
            }

            case USER_MINIMIZE_HUD:
            case USER_TARGET:
                toggle();
                return true;

            case USER_SCAN_CARGO:
            {
                detailsTimer = REFRESH_TIME;
                Win3D? scanner = Win3D_Find("NN_Scanner");
                if (scanner == null)
                {
                    scan_cargo();
                }
                else
                {
                    scanner.handle_command(WIN_COMMAND_HIDE, 0, 0);
                }
                return true;
            }

            case USER_TARGET_CHANGED:
                detailsTimer = REFRESH_TIME;
                if (!shown)
                {
                    return false;
                }
                if (mode == TARGET_MODE_TARGET)
                {
                    show_names();
                }
                return false;

            case USER_NEXT_SUBTARGET:
                target_next_part();
                show_names();
                subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
                return true;
            case USER_PREV_SUBTARGET:
                target_previous_part();
                show_names();
                subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
                return true;

            case USER_CONTACT_LIST:
                mode = TARGET_MODE_CONTACT_LIST;
                if (!shown)
                {
                    toggle();
                }
                return true;
            case USER_FORMATION_LIST:
                mode = TARGET_MODE_FORMATION;
                if (!shown)
                {
                    toggle();
                }
                return true;
            case USER_SWITCH_TO_TARGET:
                mode = TARGET_MODE_TARGET;
                if (!shown)
                {
                    toggle();
                }
                detailsTimer = REFRESH_TIME;
                return true;

            case USER_GROUP_INVITE:
            {
                CShip? watched = CShip.cast(watched_object());
                IObjRW? @object = watched != null ? watched.get_target() : null;
                if (@object != null)
                {
                    CShip? other = CShip.cast(@object.cobject());
                    if (other != null)
                    {
                        uint owner = other.ownerPlayer;
                        if (owner != 0)
                        {
                            Chat_SendGroupMessage(0, new CHAT_ID(owner));
                        }
                    }
                }
                return true;
            }

            case USER_TRADE_REQUEST:
                if (!tradeRequestSent)
                {
                    CSimple? simple = CSimple.cast(view_object());
                    if (simple != null && simple.ownerPlayer != 0)
                    {
                        Globals.g_pServer.RequestTrade(clientID, simple.ownerPlayer);
                        tradeRequestSent = true;
                        RenderDisplayList? name = Chat_GetMemberName(new CHAT_ID(simple.GetOwnerPlayer()));
                        if (name != null)
                        {
                            RenderDisplayList? line = Chat_NewLogLine();
                            foreach (RDLNodePtr node in title.nodes)
                            {
                                line!.nodes.push_back(node.Clone());
                            }
                            foreach (RDLNodePtr node in name.nodes)
                            {
                                line!.nodes.push_back(node.Clone());
                            }
                            Chat_RebuildLog();
                        }
                    }
                }
                return true;

            case USER_CLEAR_TARGET:
                if (HUDItem_state.target.get() != null)
                {
                    HUDItem_state.target.get()!.set_target(null, SUBOBJ_ID_NONE, (int)clientID);
                }
                hostile = false;
                return false;
        }
        return false;
    }

    public override void toggle()
    {
        if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive())
        {
            return;
        }
        if (!shown)
        {
            ((ButtonMover)this).Begin(HUD_WINDOW_MOVE_TIME);
            ((ButtonMover)this).Add(openButton, openPosition, new Vector(-0.375f, -0.27f, 0.0f));
            ((ButtonMover)this).Add(nextEnemyButton, new Vector(-0.479f, -0.37f, 0.0f), new Vector(-0.479f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(scanButton, new Vector(-0.411f, -0.37f, 0.0f), new Vector(-0.411f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(tractorButton, new Vector(-0.411f, -0.37f, 0.0f), new Vector(-0.411f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(commButton, new Vector(-0.445f, -0.37f, 0.0f), new Vector(-0.445f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(requestGroupButton, new Vector(-0.445f, -0.37f, 0.0f), new Vector(-0.445f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(contactListButton, new Vector(-0.343f, -0.37f, 0.0f), new Vector(-0.343f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(targetButton, new Vector(-0.377f, -0.37f, 0.0f), new Vector(-0.377f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(minimizedFrame, new Vector(-0.4105f, -0.37f, -1.0f), new Vector(-0.4105f, -0.4f, -1.0f));
            detailsTimer = REFRESH_TIME;
            nameText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
            subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
        }
        else
        {
            set_buttons(true);
            ((ButtonScaler)this).Begin(HUD_WINDOW_MOVE_TIME);
            ((ButtonScaler)this).Add(frameWindow, 1.0f, 0.1f);
            formationList!.hide();
        }
    }

    public override void MoveDone()
    {
        if (!shown)
        {
            set_buttons(false);
            openButton!.hide();
            minimizedFrame!.hide();
            ((ButtonScaler)this).Begin(HUD_WINDOW_MOVE_TIME);
            ((ButtonScaler)this).Add(frameWindow, 0.1f, 1.0f);
            ((ButtonScaler)this).Update();
        }
        else
        {
            shown = false;
            HUD_SetInterfaceStateBits(INTERFACE_TARGET_OPEN, false);
            contactListButton!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
            targetButton!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);
            formationList!.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_FORMATION, 0);
            size = new Vector(0.109f, 0.02f, 0.0f);
            mouseAreaOffset = new Vector(-0.402f, -0.371f, 0.0f);
            detailsTimer = REFRESH_TIME;
        }
    }

    public virtual void ScaleDone()
    {
        if (!shown)
        {
            shown = true;
            HUD_SetInterfaceStateBits(INTERFACE_TARGET_OPEN, true);

            set_control_offset(nextEnemyButton, new Vector(-0.465f, -0.171f, 0.0f));
            set_control_offset(scanButton, new Vector(-0.397f, -0.171f, 0.0f));
            set_control_offset(tractorButton, new Vector(-0.397f, -0.171f, 0.0f));
            set_control_offset(commButton, new Vector(-0.431f, -0.171f, 0.0f));
            set_control_offset(requestGroupButton, new Vector(-0.431f, -0.171f, 0.0f));
            set_control_offset(contactListButton, new Vector(-0.295f, -0.171f, 0.0f));
            set_control_offset(targetButton, new Vector(-0.329f, -0.171f, 0.0f));
            set_control_offset(formationList, new Vector(-0.363f, -0.171f, 0.0f));
            if (mode != TARGET_MODE_TARGET)
            {
                set_hidden(true);
                show();
                frameWindow!.show();
                closeButton!.show();
                nameText!.hide();
                subTargetText!.hide();
                rankText!.hide();
                previousButton!.hide();
                nextButton!.hide();
                tradeButton!.hide();
            }
            else
            {
                openButton!.hide();
                minimizedFrame!.hide();
                show_names();
                rankText!.show();
                previousButton!.show();
                nextButton!.show();
                tradeButton!.show();
            }
            detailsTimer = REFRESH_TIME;
            contactListButton!.show();
            targetButton!.show();
            nextEnemyButton!.show();
            formationList!.handle_message(WIN_HIDE, !formationShown, 0);
            contactListButton.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
            targetButton.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);
            formationList.handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_FORMATION, 0);
            size = new Vector(0.131f, 0.117f, 0.0f);
            mouseAreaOffset = new Vector(-0.379f, -0.266f, 0.0f);
        }
        else
        {
            ((ButtonMover)this).Begin(HUD_WINDOW_MOVE_TIME);
            ((ButtonMover)this).Add(openButton, new Vector(-0.375f, -0.27f, 0.0f), openPosition);
            set_control_offset(nextEnemyButton, new Vector(-0.479f, -0.4f, 0.0f));
            set_control_offset(scanButton, new Vector(-0.411f, -0.4f, 0.0f));
            set_control_offset(tractorButton, new Vector(-0.411f, -0.4f, 0.0f));
            set_control_offset(commButton, new Vector(-0.445f, -0.4f, 0.0f));
            set_control_offset(requestGroupButton, new Vector(-0.445f, -0.4f, 0.0f));
            set_control_offset(contactListButton, new Vector(-0.343f, -0.4f, 0.0f));
            set_control_offset(targetButton, new Vector(-0.377f, -0.4f, 0.0f));
            minimizedFrame!.handle_message(WIN_HIDE, 0, 0);
            set_control_offset(minimizedFrame, new Vector(-0.4105f, -0.4f, -1.0f));
            ((ButtonMover)this).Add(nextEnemyButton, new Vector(-0.479f, -0.4f, 0.0f), new Vector(-0.479f, -0.37f, 0.0f));
            ((ButtonMover)this).Add(scanButton, new Vector(-0.411f, -0.4f, 0.0f), new Vector(-0.411f, -0.37f, 0.0f));
            ((ButtonMover)this).Add(tractorButton, new Vector(-0.411f, -0.4f, 0.0f), new Vector(-0.411f, -0.37f, 0.0f));
            ((ButtonMover)this).Add(requestGroupButton, new Vector(-0.445f, -0.4f, 0.0f), new Vector(-0.445f, -0.37f, 0.0f));
            ((ButtonMover)this).Add(commButton, new Vector(-0.445f, -0.4f, 0.0f), new Vector(-0.445f, -0.37f, 0.0f));
            ((ButtonMover)this).Add(contactListButton, new Vector(-0.343f, -0.4f, 0.0f), new Vector(-0.343f, -0.37f, 0.0f));
            ((ButtonMover)this).Add(targetButton, new Vector(-0.377f, -0.4f, 0.0f), new Vector(-0.377f, -0.37f, 0.0f));
            ((ButtonMover)this).Add(minimizedFrame, new Vector(-0.4105f, -0.4f, -1.0f), new Vector(-0.4105f, -0.37f, -1.0f));
        }
    }

    public IObjRW? verify_target()
    {
        CShip? ship = CShip.cast(watched_object());
        if (ship == null)
        {
            return null;
        }
        ship.VerifyTarget();
        if (viewObject.get() != null)
        {
            GameObject? @object = ObjDB_FindByID(viewObject.get()!.get_id(), (int)OBJDB_ANY);
            if (@object == null || @object.is_vanished())
            {
                HUDItem_state.target.get()!.set_target(null, SUBOBJ_ID_NONE, (int)clientID);
            }
        }
        return ship.get_target();
    }

    public void draw_sphere(CSimple? simple)
    {
        RGBA color = ScaleColor(colorLightBlueAlpha, 0.8f);
        glColor4ubv(stackalloc byte[] { color.r, color.g, color.b, color.a });
        Vector center = default;
        float radius = simple!.get_physical_radius_r(ref center);
        DrawWireSphere(camera, viewObject.get()!.get_transform(), radius, 16, 16);
    }

    public void draw_flash(CSimple? simple)
    {
        if (flash.subObj == SUBOBJ_ID_NONE)
        {
            return;
        }
        CEqObj? @object = CEqObj.cast(simple);
        if (@object == null)
        {
            return;
        }
        Vector position = default;
        if (!@object.get_sub_obj_center_of_mass(flash.subObj, ref position))
        {
            position = viewObject.get()!.get_position();
        }
        Vector screen = default;
        if (camera.vector_to_screen(ref screen, position))
        {
            flash.draw(interfaceCamera, ref screen);
        }
    }

    public override void draw_view()
    {
        if (viewObject.get() == null || HUDItem_state.target.get() == null || GetConfigOption((int)CONFIG_SHIP_WIRES) == 0 ||
            mode != TARGET_MODE_TARGET)
        {
            return;
        }

        global::System.Span<int> viewport = stackalloc int[4];
        glGetIntegerv(GL_VIEWPORT, viewport);
        set_view(GetConfigOption((int)CONFIG_TARGET_WINDOW_LOCK) != 0, -0.0125f);
        CSimple? simple = CSimple.cast(view_object());
        if (simple != null)
        {
            if ((simple.type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN)) != 0)
            {
                glDisable(GL_DEPTH_TEST);
                camera.set_fovy(45.0f);
                glPerspectiveCamera(camera);
                draw_sphere(simple);
            }
            else
            {
                show_wire_parts();
                wire.Draw(camera, viewObject.get()!.get_transform());
            }
            draw_scan_line();
        }
        glCamera(interfaceCamera);
        glViewport(viewport[0], viewport[1], viewport[2], viewport[3], "Lancer/space/HUD_Target.cpp", 971);
        draw_flash(simple);
    }

    public override void show_names()
    {
        if (nameText == null || subTargetText == null)
        {
            return;
        }
        nameText.handle_message(WIN_HIDE, 1, 0);
        subTargetText.handle_message(WIN_HIDE, 1, 0);
        nameText.handle_message(TEXT_SET_IDS, 1, 0);
        subTargetText.handle_message(TEXT_SET_IDS, 1, 0);
        if (viewObject.get() == null)
        {
            return;
        }
        CSimple? simple = CSimple.cast(view_object());
        if (simple == null)
        {
            return;
        }
        bool visible = shown && !((ButtonMover)this).IsActive() && !((ButtonScaler)this).IsActive();

        string type = "";
        if (HUD_IsUnvisitedSolar(simple))
        {
            if (LoadResourceString(HUD_GetTypeName(simple), ref type, 128) == 0)
            {
                type = "";
            }
            nameText.handle_message(TEXT_SET_TEXT, type, 0);
            nameText.handle_message(WIN_HIDE, !visible, 0);
            subTargetText.handle_message(WIN_HIDE, 1, 0);
            return;
        }

        bool playerShip = false;
        CShip? ship = CShip.cast(simple);
        if (ship != null && ship.player)
        {
            playerShip = true;
        }
        foreach (TextControl? text in new TextControl?[] { nameText, subTargetText })
        {
            text!.set_font(playerShip ? playerNameFont : smallFont);
            text.offset = text.homePosition;
            if (playerShip)
            {
                text.offset.Y -= 0.004f;
            }
            set_control_offset(text, text.offset);
        }

        string picked = "";
        WString label = new();
        if (HUD_Targetable_Objects_GetText(simple, label, 0, true))
        {
            nameText.handle_message(TEXT_SET_TEXT, label.str, 0);
            nameText.handle_message(WIN_HIDE, !visible, 0);
            if (flash.subObj != SUBOBJ_ID_NONE)
            {
                get_picked_name(ref picked);
                if (picked.Length != 0)
                {
                    subTargetText.handle_message(TEXT_SET_TEXT, picked, 0);
                    subTargetText.handle_message(WIN_HIDE, !visible, 0);
                    return;
                }
            }
            if (HUD_Targetable_Objects_GetText(simple, label, 1, true))
            {
                subTargetText.handle_message(TEXT_SET_TEXT, label.str, 0);
            }
            subTargetText.handle_message(WIN_HIDE, !visible, 0);
            return;
        }

        string name = "";
        string group = "";
        if (HUD_IsUnvisitedSolar(simple))
        {
            if (LoadResourceString(HUD_GetTypeName(simple), ref type, 128) == 0)
            {
                type = "";
            }
            name = Text.Fit(type, 255);
        }
        else
        {
            bool named = false;
            WString pilot = new();
            Ship_GetPilotName(simple, pilot);
            if (pilot.str != null && pilot.str.Length != 0)
            {
                name = Text.Fit(pilot.str, 255);
                named = true;
            }
            if (flash.subObj != SUBOBJ_ID_NONE)
            {
                get_picked_name(ref picked);
                if (picked.Length != 0)
                {
                    group = Text.Fit(picked, 255);
                }
            }
            else if (ship != null)
            {
                uint ids = ship.get_group_name();
                if (ids != 0)
                {
                    if (LoadResourceString(ids, ref type, 128) == 0)
                    {
                        type = "";
                    }
                    group = Text.Fit(type, 255);
                }
            }
            if (!named)
            {
                string objectName = "";
                if (LoadResourceString(Ship_GetObjectName(simple), ref objectName, 128) == 0)
                {
                    objectName = "";
                }
                name = Text.Fit(objectName, 255);
            }
        }
        nameText.handle_message(TEXT_SET_TEXT, name, 0);
        nameText.handle_message(WIN_HIDE, !visible, 0);
        subTargetText.handle_message(TEXT_SET_TEXT, group, 0);
        subTargetText.handle_message(WIN_HIDE, !visible, 0);
    }

    public override void object_changed()
    {
        flash.subObj = SUBOBJ_ID_NONE;
        Win3D? scanner = Win3D_Find("NN_Scanner");
        if (scanner != null)
        {
            scanner.handle_command(WIN_COMMAND_HIDE, 0, 0);
        }

        if (viewObject.get() != null)
        {
            NN_Help? help = (NN_Help?)Win3D_Find("NN_Help");
            if (help != null)
            {
                help.show_object(view_object());
            }

            if (HUDItem_state.target.get() != null && viewObject.get() != null && nameText != null &&
                subTargetText != null)
            {
                RGBA color = NeuroNet_GetObjectColor(watched_object(), view_object());
                nameText.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
                subTargetText.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
            }
            nameText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
            subTargetText!.handle_message(TEXT_TYPE, 1, TYPE_SPEED);
            partCount = list_parts(parts);

            hardpoints.clear();
            int instance = viewObject.get()!.get_index();
            int arch = DALib.Engine.GetInstanceArchetype(instance);
            DALib.Engine.ReleaseArchetype(arch);
            DALib.Hardpoint.EnumerateHardpoints(name => AddHardpoint(name, this), arch);
            int child = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            while ((child = DALib.Engine.GetInstanceChildNext(viewObject.get()!.get_index(), global::Liberty.Engine.Scene.EngineFlags.None, child)) !=
                global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                arch = DALib.Engine.GetInstanceArchetype(child);
                DALib.Engine.ReleaseArchetype(arch);
                DALib.Hardpoint.EnumerateHardpoints(name => AddHardpoint(name, this), arch);
            }
            scanPoints = hardpoints.size();
            scanNext = 0;

            hostile = false;
            GameObject? player = Space_GetPlayer();
            if (viewObject.get() != null && player != null && NeuroNet_GetAttitude(player, view_object()) == -1)
            {
                hostile = true;
            }

            if (scanner != null)
            {
                scan_cargo();
            }
        }
        if (tradeRequestSent || tradeWindow != null)
        {
            StopTrade();
        }
    }

    public void get_picked_name(ref string name)
    {
        name = "";
        if (flash.subObj == SUBOBJ_ID_NONE)
        {
            return;
        }
        CEqObj? @object = CEqObj.cast(view_object());
        if (@object == null)
        {
            return;
        }

        uint ids;
        CArchGroup? group = @object.archGroupManager.FindByID(flash.subObj);
        if (group != null)
        {
            ids = NeuroNet_GetTypeName(group.GetCollisionGroupType());
        }
        else
        {
            CAttachedEquip? equip = CAttachedEquip.cast(@object.equipManager.FindByID(flash.subObj));
            if (equip == null || !equip.IsConnected())
            {
                return;
            }
            ids = equip.EquipArch()!.idsName;
        }
        string buffer = "";
        if (LoadResourceString(ids, ref buffer, 128) == 0)
        {
            buffer = "";
        }
        name = buffer;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.key == KEY_BUTTON0)
        {
            ToolTip_Hide();

            if (pickedSubObj != SUBOBJ_ID_NONE && @event.type == WINEVENT_PRESSED && viewObject.get() != null)
            {
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SUBTARGET);
                HUD_TargetObject(view_object()!.get_id(), pickedSubObj);
            }
        }
        return true;
    }

    public void target_next_part()
    {
        if (partCount != list_parts(parts))
        {
            partCount = list_parts(parts);
            partIndex = 0;
        }
        if (partCount <= 0 || viewObject.get() == null)
        {
            return;
        }
        if (++partIndex >= partCount)
        {
            partIndex = 0;
        }
        ushort id = part_id(parts, partIndex);
        if (id != SUBOBJ_ID_NONE)
        {
            HUD_TargetObject(viewObject.get()!.get_id(), id);
        }
    }

    public void target_previous_part()
    {
        if (partCount != list_parts(parts))
        {
            partCount = list_parts(parts);
            partIndex = 0;
        }
        if (partCount <= 0 || viewObject.get() == null)
        {
            return;
        }
        if (--partIndex < 0)
        {
            partIndex = partCount - 1;
        }
        ushort id = part_id(parts, partIndex);
        if (id != SUBOBJ_ID_NONE)
        {
            HUD_TargetObject(viewObject.get()!.get_id(), id);
        }
    }

    public int list_parts(StdMap<ushort, int> parts)
    {
        parts.clear();
        CEqObj? @object = CEqObj.cast(view_object());
        if (@object != null)
        {
            CArchGrpTraverser groups = new();
            for (CArchGroup? group = @object.archGroupManager.Traverse(groups); group != null;
                 group = @object.archGroupManager.Traverse(groups))
            {
                parts[group.GetID()] = group.GetRootIndex();
            }

            CEquipTraverser equips = new((int)(CEquip.ATTACHED_TYPES & ~CEquip.SHIELD_TYPE));
            for (CEquip? equip = @object.equipManager.Traverse(equips); equip != null;
                 equip = @object.equipManager.Traverse(equips))
            {
                CAttachedEquip attached = (CAttachedEquip)equip;
                if (attached.IsConnected() && attached.EquipArch()!.idsName != 0)
                {
                    parts[attached.GetID()] = attached.GetRootIndex();
                }
            }
        }
        return parts.size();
    }

    public void next_scan_point(ref Vector point)
    {
        if (scanNext >= scanPoints)
        {
            scanNext = 0;
        }
        int index = scanNext++;
        if (scanNext >= scanPoints)
        {
            scanNext = 0;
        }

        int instance = 0;
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        if (!FindHardpoint_OS(viewObject.get()!.get_index(), hardpoints[index], ref instance, ref info) || instance == -1)
        {
            return;
        }

        Vector world = DALib.Engine.GetTransform(instance).RotateTranslate(info.Point);
        if (!camera.vector_to_screen(ref point, world))
        {
            point.X = camera.center_x;
            point.Y = camera.center_y;
        }
        else
        {
            global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
            point.X -= pane.X0;
            point.Y -= pane.Y0;
        }
    }

    public void draw_scan_line()
    {
        if (!scannerOpen || scanPoints == 0)
        {
            scanRestart = true;
            return;
        }
        if (scanRestart)
        {
            scanRestart = false;
            next_scan_point(ref scanFrom);
            next_scan_point(ref scanTo);
            scanTime = 0.0f;
            scanCount = 0;
        }

        scanTime += (float)Timing_GetDelta();
        while (scanTime >= SCAN_STEP_TIME)
        {
            scanTime -= SCAN_STEP_TIME;
            scanFrom = scanTo;
            next_scan_point(ref scanTo);
        }
        float t = scanTime / SCAN_STEP_TIME;
        Vector delta = scanTo - scanFrom;
        Vector point = default;
        point.X = global::System.MathF.Floor(delta.X * t + scanFrom.X + 0.49999f);
        point.Y = global::System.MathF.Floor(delta.Y * t + scanFrom.Y + 0.49999f);
        point.Z = 0.0f;

        glDisable(GL_TEXTURE_2D);
        glDisable(GL_DEPTH_TEST);
        glOrthoCamera(camera);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        RGBA red = new(255, 0, 0, 128);
        glColor4ubv(stackalloc byte[] { red.r, red.g, red.b, red.a });
        glBegin(GL_LINES);
        float height = (float)(camera.pane.Y1 - camera.pane.Y0 + 1);
        float width = (float)(camera.pane.X1 - camera.pane.X0 + 1);
        glVertex3f(point.X, 0.0f, 0.0f);
        glVertex3f(point.X, height, 0.0f);
        glVertex3f(0.0f, point.Y, 0.0f);
        glVertex3f(width, point.Y, 0.0f);
        float alpha = 128.0f;
        float step = (float)(128 / (scanCount + 1));
        for (int i = scanCount - 1; i >= 0; i--)
        {
            alpha -= step;
            RGBA fade = new(255, 0, 0, (byte)FloatToInt(alpha));
            glColor4ubv(new byte[] { fade.r, fade.g, fade.b, fade.a });
            glVertex3f(scanTrail[i].X, 0.0f, 0.0f);
            glVertex3f(scanTrail[i].X, height, 0.0f);
            glVertex3f(0.0f, scanTrail[i].Y, 0.0f);
            glVertex3f(width, scanTrail[i].Y, 0.0f);
        }
        glEnd();

        if (scanCount < 10)
        {
            scanTrail[scanCount++] = point;
        }
        else
        {
            global::System.Array.Copy(scanTrail, 1, scanTrail, 0, 9);
            scanTrail[9] = point;
        }
    }

    public void set_mode(int value)
    {
        mode = value;
    }

    public int get_mode(bool now)
    {
        if (now)
        {
            return mode;
        }
        if (shown && !((ButtonMover)this).IsActive() && !((ButtonScaler)this).IsActive())
        {
            return mode;
        }
        return TARGET_MODE_BUSY;
    }

    public void scan_cargo()
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }
        IObjRW? @object = null;
        player.get_target(ref @object);
        if (@object == null)
        {
            return;
        }
        uint type = 0;
        if (@object.get_type(ref type) != 0 || (type & OBJ_SHIPS) == 0)
        {
            return;
        }

        Messaging_Say(SCANNING_CARGO, false);
        EquipDescVector cargo = new();
        if (player.scan_cargo(@object, cargo) == 0)
        {
            uint archID = 0;
            CObject? cobj = @object.cobject();
            if (cobj != null)
            {
                archID = cobj.get_archetype()!.archID.id;
            }
            EquipDescList list = new(cargo);
            NN_Scanner_Open(list, archID);
        }
    }
}

internal static partial class HUD_Target_cpp
{
    internal static HUDFACTORY<HUD_Target> factory;
    internal static readonly uint SCANNING_CARGO = CreateID("scanning_cargo");
    internal const float REFRESH_TIME = 1.0f;
    internal const uint TYPE_SPEED = 20;
    internal const uint TITLE_INFOCARD = 0x60070;
    internal const float TRADE_RANGE = 1500.0f;
    internal const float TARGET_RANGE_SQUARED = 100000000.0f;
    internal const float SCAN_STEP_TIME = 0.3f;

    internal static void StopTrade()
    {
        Globals.g_pServer.StopTradeRequest(clientID);
        Globals.g_pServer.TerminateTrade(clientID, 0);
        tradeRequestSent = false;
    }

    internal static void AddHardpoint(string? name, object? misc)
    {
        ((HUD_Target)misc!).hardpoints.push_back(name!);
    }
}
