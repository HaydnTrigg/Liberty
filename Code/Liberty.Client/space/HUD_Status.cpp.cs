
namespace Liberty.Client;
using static Liberty.Client.HUD_Status_cpp;

public partial class HUD_Status
{
    private static readonly int[] ctor_EVENTS = new int[]
    {
        USER_STATUS, USER_LAUNCH_MISSILES, USER_LAUNCH_TORPEDOS, USER_LAUNCH_CRUISE_DISRUPTORS, USER_LAUNCH_MINES,
        USER_LAUNCH_COUNTERMEASURES, USER_AFTERBURN, USER_AFTERBURN_ON, USER_AFTERBURN_OFF, USER_TOGGLE_AUTO_LEVEL,
        USER_TOGGLE_AUTO_AVOIDANCE, USER_SWITCH_TO_PLAYER_SHIP, USER_SWITCH_TO_WEAPON_LIST,
        USER_FIRE_WEAPON1, USER_FIRE_WEAPON2, USER_FIRE_WEAPON3, USER_FIRE_WEAPON4, USER_FIRE_WEAPON5,
        USER_FIRE_WEAPON6, USER_FIRE_WEAPON7, USER_FIRE_WEAPON8, USER_FIRE_WEAPON9, USER_FIRE_WEAPON10,
        USER_TOGGLE_WEAPON1, USER_TOGGLE_WEAPON2, USER_TOGGLE_WEAPON3, USER_TOGGLE_WEAPON4, USER_TOGGLE_WEAPON5,
        USER_TOGGLE_WEAPON6, USER_TOGGLE_WEAPON7, USER_TOGGLE_WEAPON8, USER_TOGGLE_WEAPON9, USER_TOGGLE_WEAPON10,
        USER_FIRE_WEAPON_GROUP1, USER_FIRE_WEAPON_GROUP2, USER_FIRE_WEAPON_GROUP3, USER_FIRE_WEAPON_GROUP4,
        USER_FIRE_WEAPON_GROUP5, USER_FIRE_WEAPON_GROUP6,
        USER_ASSIGN_WEAPON_GROUP1, USER_ASSIGN_WEAPON_GROUP2, USER_ASSIGN_WEAPON_GROUP3, USER_ASSIGN_WEAPON_GROUP4,
        USER_ASSIGN_WEAPON_GROUP5, USER_ASSIGN_WEAPON_GROUP6,
        USER_WEAPON_GROUP1, USER_WEAPON_GROUP2, USER_WEAPON_GROUP3, USER_WEAPON_GROUP4, USER_WEAPON_GROUP5,
        USER_WEAPON_GROUP6,
        USER_REPAIR_HEALTH, USER_REPAIR_SHIELD, USER_CANCEL,
        USER_REMAPPABLE_LEFT, USER_REMAPPABLE_RIGHT, USER_REMAPPABLE_UP, USER_REMAPPABLE_DOWN, USER_COLLECT_LOOT
    };

    public HUD_Status(INI_Reader ini)
    {
        hudStatus = this;
        openPosition = new Vector(0.295f, -0.367f, 0.0f);
        weaponListShown = 1;
        weaponListState = 1;
        HUDItem_state.name = "Test_Status";
        setup(null, 0);
        name = "HUD_Status";
        viewCenter = new Vector(0.418f, -0.29f, -1.0f);
        type = "HUD_Status";
        viewHalfWidth = 0.11f;
        viewHalfHeight = 0.11f;
        groupsPending = true;
        fireAllGroup = 0;
        refreshTimer = REFRESH_TIME;
        turretView = false;
        rearView = false;
        firstWeapon = 0;

        foreach (int @event in ctor_EVENTS)
        {
            ((Event.Handler)this).add(@event);
        }

        modeTextShown = false;
        firstUpdate = true;
    }

    protected override void Destruct()
    {
        hudStatus = null;
        cancelName.Delete();
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        frameWindow = create_static("StatusBackground", "Interface\\hud\\HUD_shipinfo.cmp",
            new Vector(0.3387f, -0.243f, -0.91f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
            true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
        minimizedFrame = create_static("StatusMinimizedFrame", "Interface\\hud\\HUD_shipinfo_min.cmp",
            new Vector(0.4101f, -0.37f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
            true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
        size = new WinSize(0.105f, 0.02f, 0.0f);
        mouseAreaOffset = new Vector(0.4f, -0.371f, 0.0f);
        openButton = create_button_control("HudStatusOpen", "interface\\hud\\hud_ShipInfo_button.3db", null,
            "ui_window_open", null, openPosition, null, new Vector(0.02f, 0.02f, 0.0f), false, true, false, false, 0x3FF,
            0, 0);
        openButton!.handle_message(BUTTON_SET_ROTATE, 1, 0);

        string name;
        for (int i = 0; i < 10; i++)
        {
            float y = -0.199f - i * 0.018f;
            name = Text.Fit(CFormat.Sprintf("WeaponNumberText%d", i), 255);
            numberTexts[i] = create_text(name, "HudSmall", new Vector(0.27f, y, 0.0f), null, 0.02f, 0.018f - 0.001f, 1.0f,
                0x515 + i, 1, 0, true);
            numberTexts[i]!.handle_message(TEXT_SET_CLICKABLE, 1, 0);
            name = Text.Fit(CFormat.Sprintf("WeaponText%d", i), 255);
            nameTexts[i] = create_text(name, "HudSmall", new Vector(0.288f, y, 0.0f), null, 0.165f, 0.018f - 0.001f, 1.0f, 0,
                0, 0, true);
            nameTexts[i]!.handle_message(TEXT_SET_CLICKABLE, 1, 0);
            name = Text.Fit(CFormat.Sprintf("AmmoText%d", i), 255);
            ammoTexts[i] = create_text(name, "HudSmall", new Vector(0.458f, y, 0.0f), null, 0.04f, 0.017f, 1.0f, 0x514, 0,
                0, true);
            ammoTexts[i]!.handle_message(TEXT_SET_CLICKABLE, 1, 0);
            numberTexts[i]!.handle_message(WIN_HIDE, 1, 0);
            nameTexts[i]!.handle_message(WIN_HIDE, 1, 0);
            ammoTexts[i]!.handle_message(WIN_HIDE, 1, 0);
        }

        closeButton = create_button_control("StatusCloseButton", "interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(0.383f, -0.307f, -0.5f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, (int)IDS_CLOSE, 0, 0);
        repairButton = create_button_control("HudRepairButton", "interface\\hud\\HUD_repairactivate.3db", null,
            "ui_item_select", null, new Vector(0.341f, -0.371f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x43E, 0, USER_REPAIR_HEALTH);
        repairCount = create_text("RepairCountText", "HudSmall", new Vector(0.347f, -0.359f, 0.0f), null, 0.034f, 0.03f,
            0.8f, 0, 1, 0x4B2, true);
        repairCount!.handle_message(TEXT_SET_TEXT, "123", 0x10);
        batteryButton = create_button_control("UseBatteryButton", "interface\\hud\\HUD_shieldgaugeicon.3db", null,
            "ui_item_select", null, new Vector(0.397f, -0.371f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true,
            false, false, 0x4B5, 0, USER_REPAIR_SHIELD);
        batteryCount = create_text("BatteryCountText", "HudSmall", new Vector(0.404f, -0.359f, 0.0f), null, 0.034f, 0.03f,
            0.8f, 0, 1, 0x4B3, true);
        batteryCount!.handle_message(TEXT_SET_TEXT, "123", 0x10);
        weaponScroll = create_scroll("WeaponListScroll", new Vector(0.49f, -0.234f, -1.0f), 0.016f, 0.118f, 0, 5, 10, false);
        set_buttons(true);

        modeText = create_text("SpecialModeText", "PageHeader", new Vector(-0.513f, -0.29f, 0.0f), null, 1.022f, 0.03f, 1.5f,
            0, 1, 0, true);
        cancelText = create_text("SpecialModeTextCancel", "Normal", new Vector(-0.513f, -0.321f, 0.0f), null, 1.028f, 0.03f,
            1.3f, 0, 1, 0, true);
        modeText!.hide();
        cancelText!.hide();
        list_weapons();

        lootButton = create_button_control("LootButton", "interface\\HUD\\HUD_loot_bw.3db", null, "ui_select_item",
            null, new Vector(0.21f, -0.37f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true, false, false, 0x3A2,
            0, USER_COLLECT_LOOT);
        lootButton!.hide();
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        move_to(transform.Translation);
        return setup_Own(parent, param);
    }

    public virtual void set_target(IObjRW? @object)
    {
        HUDItem_state.target.CopyFrom(@object);
        set_object(@object);
        weaponGroups.set_ship(viewObject.get());
    }

    public override void set_buttons(bool on)
    {
        if (weaponListShown != 0)
        {
            for (int i = 0; i < 10; i++)
            {
                nameTexts[i]!.handle_message(WIN_HIDE, on, 0);
                numberTexts[i]!.handle_message(WIN_HIDE, on, 0);
                ammoTexts[i]!.handle_message(WIN_HIDE, on, 0);
            }
            weaponScroll!.handle_message(WIN_HIDE, on, 0);
        }
        frameWindow!.handle_message(WIN_HIDE, on, 0);
        closeButton!.handle_message(WIN_HIDE, on, 0);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_CLICKED:
                if (arg1 == MsgArg.Of(closeButton))
                {
                    toggle();
                    return 1;
                }

                for (uint i = 0; i < 10; i++)
                {
                    if (arg1 == MsgArg.Of(nameTexts[i]) ||
                        arg1 == MsgArg.Of(numberTexts[i]) ||
                        arg1 == MsgArg.Of(ammoTexts[i]))
                    {
                        if (firstWeapon + i < (uint)weapons.size())
                        {
                            toggle_weapon(weapons[(int)(firstWeapon + i)].subObj);
                            refreshTimer = REFRESH_TIME;
                        }
                        break;
                    }
                }
                break;

            case SCROLL_CHANGED:
                if (!NeuroNet_IsUnavailable() && arg1 == MsgArg.Of(weaponScroll))
                {
                    firstWeapon = arg2.AsUInt();
                    refreshTimer = REFRESH_TIME;
                }
                break;
        }
        return base.handle_message(message, arg1, arg2);
    }

    public override void draw()
    {
        if (Space_IsLoading() || Letterbox_IsOn())
        {
            return;
        }

        if ((((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive()) && lootButton != null && lootButton.visible)
        {
            lootButton.draw();
        }
        if (((ButtonScaler)this).IsActive())
        {
            frameWindow!.draw();
        }
        else
        {
            color_weapon_rows();
            base.draw();
        }
    }

    public override void update()
    {
        if (firstUpdate && viewObject.get() != null)
        {
            firstUpdate = false;
            if (HUD_HasInterfaceState(INTERFACE_STATUS_OPEN) != shown)
            {
                toggle();
            }
        }
        if (HUD_IsShown() != hudShown)
        {
            show_mode_texts();
            hudShown = HUD_IsShown();
        }
        if (HUD_IsMouseSteering() != hudMouseSteering)
        {
            show_mode_texts();
            hudMouseSteering = HUD_IsMouseSteering();
        }

        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship != null)
        {
            IBehaviorManager? behavior = ship.get_behavior_interface();
            if (behavior != null)
            {
                if (!behavior.port.steerable && !ship.is_using_tradelane() && behavior.port.kind != 0)
                {
                    modeText!.handle_message(TEXT_SET_IDS, 0x63B, 0);
                    modeText.show();
                    cancelText!.hide();
                    modeTextShown = true;
                    IObjRW? target = ship.get_target();
                    if (target != null)
                    {
                        CSimple? simple = CSimple.cast(target.cobject());
                        if ((simple!.type & OBJ_TRADELANE_RING) != 0 &&
                            HUD_Targetable_Objects_GetText(simple, cancelName, 1, false))
                        {
                            cancelText.handle_message(TEXT_SET_TEXT, cancelName.str, 0);
                            cancelText.show();
                        }
                    }
                }
                else if (modeTextShown || ship.is_using_tradelane())
                {
                    if (ship.is_using_tradelane())
                    {
                        cancelText!.handle_message(TEXT_SET_TEXT, cancelName.str, 0);
                        cancelText.show();
                        modeTextShown = true;
                    }
                    else
                    {
                        modeTextShown = false;
                        modeText!.hide();
                        cancelText!.hide();
                        show_mode_texts();
                    }
                }
            }
        }

        base.update();
        ((ButtonScaler)this).Update();
        if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive())
        {
            openButton!.handle_message(WIN_HIDE, shown && !((ButtonMover)this).IsActive(), 0);
            return;
        }

        if (weaponListShown != weaponListState)
        {
            weaponListState = weaponListShown;
            refreshTimer = REFRESH_TIME;
            int hide = weaponListShown != 0 ? 0 : 1;
            for (int i = 0; i < 10; i++)
            {
                numberTexts[i]!.handle_message(WIN_HIDE, hide, 0);
                nameTexts[i]!.handle_message(WIN_HIDE, hide, 0);
                ammoTexts[i]!.handle_message(WIN_HIDE, hide, 0);
            }
            weaponScroll!.handle_message(WIN_HIDE, hide, 0);
        }

        if (groupsPending && viewObject.get() != null)
        {
            groupsPending = false;
            if (weaponGroups.find(0) == -1)
            {
                weaponGroups.store(0);
                weaponGroups.set_current(0);
            }
            else
            {
                weaponGroups.activate(0);
            }
        }

        if (HUDItem_state.target.get() != null)
        {
            refreshTimer += (float)Timing_GetDelta();
            if (refreshTimer > REFRESH_TIME)
            {
                refreshTimer -= REFRESH_TIME;
                if (!((ButtonMover)this).IsActive() && !((ButtonScaler)this).IsActive())
                {
                    show_repair_counts();
                    if (has_loot_in_range())
                    {
                        lootButton!.show();
                    }
                    else
                    {
                        lootButton!.hide();
                    }
                    if (shown)
                    {
                        show_weapon_list();
                    }
                }
            }
        }
        openButton!.handle_message(WIN_HIDE, shown && !((ButtonMover)this).IsActive(), 0);
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.key == KEY_BUTTON0)
        {
            ToolTip_Hide();
            if (pickedSubObj != SUBOBJ_ID_NONE && @event.type == WINEVENT_PRESSED)
            {
                toggle_weapon(pickedSubObj);
            }
        }
        return true;
    }

    public void toggle_weapon(ushort id)
    {
        CEquip? equip = get_equipment(id);
        if (equip == null || CELauncher.cast(equip) == null)
        {
            return;
        }

        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WEAPON_SELECT);
        ShipKeyCommand command = new();
        command.@event = USER_ACTIVATE_ITEM;
        command.subTarget = ACTIVATE_TOGGLE;
        command.target = id;
        Space_KeyCommand(command);

        CShip? ship = CShip.cast(watched_object());
        CSimple? simple = null;
        if (ship!.get_target() != null)
        {
            simple = CSimple.cast(ship.get_target()!.cobject());
        }
        CEGun? gun = CEGun.cast(equip);
        if (equip.IsActive() && gun != null)
        {
            gun.SetTarget(simple, ship.get_sub_target());
        }
        weaponGroups.store(weaponGroups.get_current());
    }

    public void fire_kind(uint kind)
    {
        GameObject? @object = Space_GetPlayer();
        if (@object == null)
        {
            return;
        }
        CEqObj? eqobj = CEqObj.cast(@object.CBase_state.cobj);
        if (eqobj == null)
        {
            return;
        }

        global::System.Span<ushort> ids = stackalloc ushort[32];
        int count = 0;
        CEquipTraverser traverser = new((int)kind);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null && count < 32;
             equip = eqobj.equipManager.Traverse(traverser))
        {
            ids[count++] = equip.GetID();
        }
        if (count != 0)
        {
            @object.fire_weapons(ids, (uint)count, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), (int)clientID);
        }
    }

    public void fire_weapon(uint index)
    {
        if ((uint)weapons.size() <= index)
        {
            return;
        }
        GameObject? @object = Space_GetPlayer();
        if (@object == null)
        {
            return;
        }
        ushort id = weapons[(int)index].subObj;
        Vector aim = targetableObjects!.get_aim();
        @object.fire_weapons(new global::System.ReadOnlySpan<ushort>(in id), 1, in aim, (int)clientID);
    }

    public void pick_weapon(uint index)
    {
        if ((uint)weapons.size() <= index)
        {
            return;
        }
        toggle_weapon(weapons[(int)index].subObj);
        refreshTimer = REFRESH_TIME;
    }

    public void choose_group(int group)
    {
        weaponGroups.store(weaponGroups.get_current());
        weaponGroups.set_current(group);
        weaponGroups.activate(group);
        fireAllGroup = group;
        refreshTimer = REFRESH_TIME;
    }

    public void store_group(int group)
    {
        weaponGroups.store(group);
    }

    public override bool handle(int @event)
    {
        if (Globals.g_pServer == null)
        {
            return false;
        }
        if (NeuroNet_IsUnavailable())
        {
            if (@event == USER_AFTERBURN && !KeyMap_GetState()!.down)
            {
                HUD_SetAfterburner(false);
            }
            return false;
        }
        GameObject? player = Space_GetPlayer();
        if (player == null || Ship.cast(player) == null)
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
            case USER_COLLECT_LOOT:
                tractor_loot();
                return true;

            case USER_REMAPPABLE_LEFT:
                if (!rearView)
                {
                    KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_LEFT : USER_Y_ROTATE, true);
                }
                return true;
            case USER_REMAPPABLE_RIGHT:
                if (!rearView)
                {
                    KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_RIGHT : USER_Y_UNROTATE, true);
                }
                return true;
            case USER_REMAPPABLE_UP:
                if (!rearView)
                {
                    KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_UP : USER_X_ROTATE, true);
                }
                return true;
            case USER_REMAPPABLE_DOWN:
                if (!rearView)
                {
                    KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_DOWN : USER_X_UNROTATE, true);
                }
                return true;

            case USER_MINIMIZE_HUD:
            case USER_STATUS:
                toggle();
                return true;

            case USER_LAUNCH_MISSILES:
                fire_seeking(0);
                return true;
            case USER_LAUNCH_TORPEDOS:
                fire_seeking(1);
                return true;
            case USER_LAUNCH_CRUISE_DISRUPTORS:
                fire_seeking(2);
                return true;
            case USER_LAUNCH_MINES:
                fire_kind(CEquip.MINE_DROPPER_TYPE);
                return true;
            case USER_LAUNCH_COUNTERMEASURES:
                fire_kind(CEquip.COUNTERMEASURE_DROPPER_TYPE);
                return true;

            case USER_AFTERBURN:
                KeyMap_SendEvent(KeyMap_GetState()!.down ? USER_AFTERBURN_ON : USER_AFTERBURN_OFF, false);
                return true;
            case USER_AFTERBURN_ON:
                HUD_SetAfterburner(true);
                return true;
            case USER_AFTERBURN_OFF:
                HUD_SetAfterburner(false);
                return true;
            case USER_TOGGLE_AUTO_LEVEL:
                autoLevel = !autoLevel;
                HUD_SetAutoLevel(autoLevel);
                return true;
            case USER_TOGGLE_AUTO_AVOIDANCE:
                autoAvoidance = !autoAvoidance;
                HUD_SetAutoAvoidance(autoAvoidance);
                return true;

            case USER_SWITCH_TO_PLAYER_SHIP:
                if (!shown)
                {
                    toggle();
                }
                weaponListShown = 0;
                HUD_SetInterfaceStateBits(INTERFACE_WEAPON_LIST, false);
                return true;
            case USER_SWITCH_TO_WEAPON_LIST:
                if (!shown)
                {
                    toggle();
                }
                weaponListShown = 1;
                HUD_SetInterfaceStateBits(INTERFACE_WEAPON_LIST, true);
                return true;

            case USER_FIRE_WEAPON1:
            case USER_FIRE_WEAPON2:
            case USER_FIRE_WEAPON3:
            case USER_FIRE_WEAPON4:
            case USER_FIRE_WEAPON5:
            case USER_FIRE_WEAPON6:
            case USER_FIRE_WEAPON7:
            case USER_FIRE_WEAPON8:
            case USER_FIRE_WEAPON9:
            case USER_FIRE_WEAPON10:
                fire_weapon((uint)(@event - USER_FIRE_WEAPON1));
                return true;

            case USER_TOGGLE_WEAPON1:
            case USER_TOGGLE_WEAPON2:
            case USER_TOGGLE_WEAPON3:
            case USER_TOGGLE_WEAPON4:
            case USER_TOGGLE_WEAPON5:
            case USER_TOGGLE_WEAPON6:
            case USER_TOGGLE_WEAPON7:
            case USER_TOGGLE_WEAPON8:
            case USER_TOGGLE_WEAPON9:
            case USER_TOGGLE_WEAPON10:
                pick_weapon((uint)(@event - USER_TOGGLE_WEAPON1));
                return true;

            case USER_WEAPON_GROUP1:
            case USER_WEAPON_GROUP2:
            case USER_WEAPON_GROUP3:
            case USER_WEAPON_GROUP4:
            case USER_WEAPON_GROUP5:
            case USER_WEAPON_GROUP6:
                choose_group(@event - USER_WEAPON_GROUP1);
                return true;

            case USER_FIRE_WEAPON_GROUP1:
            case USER_FIRE_WEAPON_GROUP2:
            case USER_FIRE_WEAPON_GROUP3:
            case USER_FIRE_WEAPON_GROUP4:
            case USER_FIRE_WEAPON_GROUP5:
            case USER_FIRE_WEAPON_GROUP6:
                fire_group(@event - USER_FIRE_WEAPON_GROUP1);
                return true;

            case USER_ASSIGN_WEAPON_GROUP1:
            case USER_ASSIGN_WEAPON_GROUP2:
            case USER_ASSIGN_WEAPON_GROUP3:
            case USER_ASSIGN_WEAPON_GROUP4:
            case USER_ASSIGN_WEAPON_GROUP5:
            case USER_ASSIGN_WEAPON_GROUP6:
                store_group(@event - USER_ASSIGN_WEAPON_GROUP1);
                return true;

            case USER_REPAIR_HEALTH:
            {
                EquipDesc? nanobots = Player_FindCargo(nanobotsID);
                if (nanobots != null && ship.get_relative_health() != 1.0f)
                {
                    player.use_item(nanobots.get_id(), (uint)nanobots.get_count(), (int)clientID);
                    InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_NANOBOTS_SUCCESS);
                }
                else
                {
                    InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_NANOBOTS_FAILURE);
                }
                return true;
            }

            case USER_REPAIR_SHIELD:
            {
                EquipDesc? batteries = Player_FindCargo(batteriesID);
                CEquip? shield = null;
                if (batteries != null)
                {
                    CEquipTraverser traverser = new((int)CEquip.SHIELD_TYPE);
                    for (shield = ship.equipManager.Traverse(traverser); shield != null;
                         shield = ship.equipManager.Traverse(traverser))
                    {
                        if (shield.GetRelativeHealth() < 1.0f && shield.GetMaxHitPoints() > 0.0f)
                        {
                            break;
                        }
                    }
                }
                if (shield != null)
                {
                    player.use_item(batteries!.get_id(), (uint)batteries.get_count(), (int)clientID);
                    InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_SHIELD_BATTERY_SUCCESS);
                }
                else
                {
                    InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_SHIELD_BATTERY_FAILURE);
                }
                return true;
            }

            default:
                return false;
        }
    }

    public void show_mode_texts()
    {
        bool tradelane = false;
        bool formation = false;
        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship != null)
        {
            if (ship.is_using_tradelane())
            {
                tradelane = true;
            }
            IBehaviorManager? behavior = ship.get_behavior_interface();
            if (behavior != null && behavior.behaviorID == BEHAVIOR_FORMATION)
            {
                formation = true;
            }
        }

        bool hide;
        bool hideCancel;
        if (!turretView && (HUD_IsShown() || formation) && !tradelane)
        {
            hideCancel = true;
            hide = !rearView && (!HUD_IsMouseSteering() || formation);
        }
        else
        {
            hideCancel = false;
            hide = false;
        }
        modeText!.handle_message(WIN_HIDE, hide, 0);
        cancelText!.handle_message(WIN_HIDE, hideCancel, 0);
        if (hide)
        {
            return;
        }

        if (turretView)
        {
            modeText.handle_message(TEXT_SET_IDS, HUD_IsShown() ? 0x615 : 0x633, 0);
        }
        else if (rearView)
        {
            modeText.handle_message(TEXT_SET_IDS, 0x62B, 0);
        }
        else if (tradelane)
        {
            modeText.hide();
        }
        else
        {
            modeText.handle_message(TEXT_SET_IDS, 0x62C, 0);
        }
        if (tradelane)
        {
            return;
        }

        string buffer = "";
        LoadResourceString(0x62D, ref buffer, neuroNetBufferSize);
        string key = "???";
        int command;
        if (turretView)
        {
            command = USER_AUTO_TURRET;
        }
        else if (!HUD_IsShown())
        {
            command = USER_TURN_SHIP;
        }
        else
        {
            command = USER_CANCEL;
        }
        KeyBinding binding = new();
        if (KeyMap_FindBinding(command, binding))
        {
            KeyMap_GetKeyName(binding, ref key, 256);
        }
        string text = Text.Fit(CFormat.Swprintf(buffer, key), neuroNetBufferSize - 1);
        cancelText.handle_message(TEXT_SET_TEXT, text, 0);
    }

    public void fire_group(int group)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }
        Vector aim = targetableObjects!.get_aim();
        if (group == fireAllGroup)
        {
            player.fire_weapons(default, 0, in aim, (int)clientID);
        }
        else
        {
            global::System.Span<ushort> ids = stackalloc ushort[16];
            int count = weaponGroups.get_weapons(group, ids, 16);
            if (count > 0)
            {
                player.fire_weapons(ids, (uint)count, in aim, (int)clientID);
            }
        }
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
            ((ButtonMover)this).Add(openButton, openPosition, new Vector(0.371f, -0.27f, 0.0f));
            ((ButtonMover)this).Add(minimizedFrame, new Vector(0.4101f, -0.37f, -1.0f), new Vector(0.4101f, -0.4f, -1.0f));
            ((ButtonMover)this).Add(repairButton, new Vector(0.341f, -0.371f, 0.0f), new Vector(0.341f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(repairCount, new Vector(0.347f, -0.359f, 0.0f), new Vector(0.347f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(batteryButton, new Vector(0.397f, -0.371f, 0.0f), new Vector(0.397f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(batteryCount, new Vector(0.404f, -0.359f, 0.0f), new Vector(0.404f, -0.4f, 0.0f));
            refreshTimer = REFRESH_TIME;
        }
        else
        {
            set_buttons(true);
            ((ButtonScaler)this).Begin(HUD_WINDOW_MOVE_TIME);
            ((ButtonScaler)this).Add(frameWindow, 1.0f, 0.1f);
            for (int i = 0; i < 10; i++)
            {
                numberTexts[i]!.handle_message(WIN_HIDE, 1, 0);
                nameTexts[i]!.handle_message(WIN_HIDE, 1, 0);
                ammoTexts[i]!.handle_message(WIN_HIDE, 1, 0);
            }
            weaponScroll!.handle_message(WIN_HIDE, 1, 0);
        }
    }

    public override void MoveDone()
    {
        refreshTimer = REFRESH_TIME;
        if (!shown)
        {
            set_buttons(true);
            openButton!.hide();
            minimizedFrame!.hide();
            ((ButtonScaler)this).Begin(HUD_WINDOW_MOVE_TIME);
            ((ButtonScaler)this).Add(frameWindow, 0.1f, 1.0f);
            ((ButtonScaler)this).Update();
        }
        else
        {
            shown = false;
            HUD_SetInterfaceStateBits(INTERFACE_STATUS_OPEN, false);
            size = new Vector(0.105f, 0.02f, 0.0f);
            mouseAreaOffset = new Vector(0.4f, -0.371f, 0.0f);
        }
    }

    public virtual void ScaleDone()
    {
        if (!shown)
        {
            shown = true;
            HUD_SetInterfaceStateBits(INTERFACE_STATUS_OPEN, true);
            set_buttons(false);
            set_control_offset(repairButton, new Vector(0.3f, -0.171f, 0.0f));
            set_control_offset(repairCount, new Vector(0.306f, -0.16f, 0.0f));
            set_control_offset(batteryButton, new Vector(0.357f, -0.171f, 0.0f));
            set_control_offset(batteryCount, new Vector(0.365f, -0.16f, 0.0f));
            if (weaponListShown != 0)
            {
                for (int i = 0; i < 10; i++)
                {
                    numberTexts[i]!.handle_message(WIN_HIDE, 0, 0);
                    nameTexts[i]!.handle_message(WIN_HIDE, 0, 0);
                    ammoTexts[i]!.handle_message(WIN_HIDE, 0, 0);
                }
                weaponScroll!.handle_message(WIN_HIDE, 0, 0);
            }
            minimizedFrame!.handle_message(WIN_HIDE, 1, 0);
            size = new Vector(0.131f, 0.117f, 0.0f);
            mouseAreaOffset = new Vector(0.376f, -0.267f, 0.0f);
        }
        else
        {
            minimizedFrame!.handle_message(WIN_HIDE, 0, 0);
            ((ButtonMover)this).Begin(HUD_WINDOW_MOVE_TIME);
            ((ButtonMover)this).Add(openButton, new Vector(0.371f, -0.27f, 0.0f), openPosition);
            set_control_offset(repairButton, new Vector(0.341f, -0.4f, 0.0f));
            set_control_offset(repairCount, new Vector(0.347f, -0.4f, 0.0f));
            set_control_offset(batteryButton, new Vector(0.397f, -0.4f, 0.0f));
            set_control_offset(batteryCount, new Vector(0.404f, -0.4f, 0.0f));
            ((ButtonMover)this).Add(repairButton, new Vector(0.341f, -0.4f, 0.0f), new Vector(0.341f, -0.371f, 0.0f));
            ((ButtonMover)this).Add(repairCount, new Vector(0.347f, -0.4f, 0.0f), new Vector(0.347f, -0.359f, 0.0f));
            ((ButtonMover)this).Add(batteryButton, new Vector(0.397f, -0.4f, 0.0f), new Vector(0.397f, -0.371f, 0.0f));
            ((ButtonMover)this).Add(batteryCount, new Vector(0.404f, -0.4f, 0.0f), new Vector(0.404f, -0.359f, 0.0f));
            ((ButtonMover)this).Add(minimizedFrame, new Vector(0.4101f, -0.4f, -1.0f), new Vector(0.4101f, -0.37f, -1.0f));
            refreshTimer = REFRESH_TIME;
        }
    }

    public void fire_seeking(int kind)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }
        CShip? ship = CShip.cast(player.CBase_state.cobj);
        if (ship == null)
        {
            return;
        }

        int count = 0;
        global::System.Span<ushort> weapons = stackalloc ushort[32];
        CEquipTraverser traverser = new((int)CEquip.GUN_TYPE);
        for (CEGun? gun = CEGun.cast(ship.equipManager.Traverse(traverser)); gun != null && count < 32;
             gun = CEGun.cast(ship.equipManager.Traverse(traverser)))
        {
            if (gun.MunitionArch()!.seeker == Archetype.Munition.SeekerType.None)
            {
                continue;
            }

            bool torpedo = false;
            bool disruptor = false;
            if (gun.MunitionArch()!.cruiseDisruptor)
            {
                disruptor = true;
            }
            else
            {
                CacheString hardpoint = gun.GetParentHPName();
                Archetype.Ship? arch = ship.shiparch();
                foreach (Archetype.Ship.HpType hpType in arch!.hpTypes)
                {
                    foreach (CacheString name in hpType.hardpoints)
                    {
                        if (CRuntime.StrICmp(name, hardpoint) == 0)
                        {
                            HpAttachmentType type = hpType.type;
                            if (type == HP_TORPEDO || type == HP_TORPEDO_SPECIAL_1 || type == HP_TORPEDO_SPECIAL_2)
                            {
                                torpedo = true;
                            }
                        }
                    }
                }
            }

            bool fire = false;
            switch (kind)
            {
                case 0:
                    fire = !torpedo && !disruptor;
                    break;
                case 1:
                    fire = torpedo;
                    break;
                case 2:
                    fire = disruptor;
                    break;
            }
            if (fire)
            {
                weapons[count++] = gun.GetID();
            }
        }

        if (count != 0)
        {
            Vector aim = targetableObjects!.get_aim();
            player.fire_weapons(weapons, (uint)count, in aim, (int)clientID);
        }
    }

    public int find_weapon_group(string? hardpoint)
    {
        foreach (HardpointGroup known in groups)
        {
            if (string.CompareOrdinal(known.hardpoint, hardpoint) == 0)
            {
                return known.group;
            }
        }

        if (hardpoint == null)
        {
            return 0;
        }
        uint archID = Player_GetShipArch();
        if (archID == 0)
        {
            return 0;
        }
        Archetype.Ship? ship = Archetype.GetShip(archID);
        if (ship == null)
        {
            return 0;
        }

        StdVector<HpAttachmentType> types = new();
        foreach (Archetype.Ship.HpType hpType in ship.hpTypes)
        {
            foreach (CacheString name in hpType.hardpoints)
            {
                if (CRuntime.StrICmp(hardpoint, name) == 0)
                {
                    types.push_back(hpType.type);
                }
            }
        }
        if (types.empty())
        {
            return 0;
        }

        int group = 0;
        int best = 0;
        int count = GetHardpointTypeCount();
        for (int i = 0; i < count; i++)
        {
            int type = GetHardpointType(i);
            foreach (HpAttachmentType known in types)
            {
                if (type == (int)known && type > best)
                {
                    best = type;
                    group = i;
                }
            }
        }
        groups.push_back(new HardpointGroup(hardpoint, group));
        return group;
    }

    public void list_weapons()
    {
        weapons.clear();
        StdVector<WeaponEntry> list = new();
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            CEqObj? ship = CEqObj.cast(player.CBase_state.cobj);
            if (ship != null)
            {
                CEquipTraverser traverser = new((int)CEquip.LAUNCHER_TYPES);
                CEquipManager equipment = ship.equipManager;
                for (CELauncher? launcher = CELauncher.cast(equipment.Traverse(traverser)); launcher != null;
                     launcher = CELauncher.cast(equipment.Traverse(traverser)))
                {
                    Archetype.Equipment? arch = launcher.EquipArch();
                    string? hardpoint = null;
                    EquipDesc desc = new();
                    if (launcher.GetEquipDesc(desc))
                    {
                        hardpoint = desc.get_hardpoint().value;
                    }
                    int group = find_weapon_group(hardpoint);
                    list.push_back(new WeaponEntry(launcher.GetID(), launcher.GetAmmoCount(), arch!.idsName,
                        launcher.IsActive(), hardpoint, group));
                }
            }
        }

        int count = list.size();
        StdVector<int> order = new();
        for (int i = 0; i < count; i++)
        {
            order.push_back(i);
        }
        bool sorted;
        do
        {
            sorted = true;
            for (int i = 0; i < count - 1; i++)
            {
                WeaponEntry a = list[order[i]];
                WeaponEntry b = list[order[i + 1]];
                if (a.group < b.group || (a.group == b.group && CRuntime.StrICmp(a.hardpoint, b.hardpoint) < 0))
                {
                    (order[i], order[i + 1]) = (order[i + 1], order[i]);
                    sorted = false;
                }
            }
        }
        while (!sorted);

        for (int i = count - 1; i >= 0; i--)
        {
            weapons.push_back(list[order[i]]);
        }
    }

    public void show_weapon_list()
    {
        list_weapons();
        int count = weapons.size();
        int last = count > 10 ? count - 10 : 0;
        if ((int)firstWeapon > last)
        {
            firstWeapon = (uint)last;
        }

        int row = 0;
        for (int i = (int)firstWeapon; i < count; i++)
        {
            WeaponEntry entry = weapons[i];
            string text = "";
            LoadResourceString(entry.idsName, ref text, neuroNetBufferSize);
            nameTexts[row]!.handle_message(WIN_HIDE, 0, 0);
            numberTexts[row]!.handle_message(WIN_HIDE, 0, 0);
            nameTexts[row]!.handle_message(TEXT_SET_TEXT, text, 0);

            string number = Text.Fit(CFormat.Sprintf("%d", i + 1), 31);
            ((TextControl)numberTexts[row]!).set_text_ascii(number);
            if (entry.ammo >= 0)
            {
                ammoTexts[row]!.handle_message(WIN_HIDE, 0, 0);
                string ammo = Text.Fit(CFormat.Sprintf("%d", entry.ammo), 31);
                ((TextControl)ammoTexts[row]!).set_text_ascii(ammo);
            }
            else
            {
                ammoTexts[row]!.handle_message(WIN_HIDE, 1, 0);
            }
            if (++row >= 10)
            {
                break;
            }
        }
        weaponScroll!.handle_message(SCROLL_SET_RANGE, 0, count - 1);
        for (; row < 10; row++)
        {
            numberTexts[row]!.handle_message(WIN_HIDE, 1, 0);
            ammoTexts[row]!.handle_message(WIN_HIDE, 1, 0);
            nameTexts[row]!.handle_message(WIN_HIDE, 1, 0);
        }
    }

    public void color_weapon_rows()
    {
        list_weapons();
        int count = weapons.size();
        int last = count > 10 ? count - 10 : 0;
        if ((int)firstWeapon > last)
        {
            firstWeapon = (uint)last;
        }

        Vector dir = default;
        PixelDirection(ref dir);
        int row = 0;
        for (int i = (int)firstWeapon; i < count; i++)
        {
            RGBA color = weapons[i].active ? colorGreen : colorLightBlue;
            if ((numberTexts[row]!.hit_test(dir) || nameTexts[row]!.hit_test(dir) || ammoTexts[row]!.hit_test(dir)) &&
                !NeuroNet_IsUnavailable())
            {
                color = BlinkColor(color);
            }
            numberTexts[row]!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
            nameTexts[row]!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
            ammoTexts[row]!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
            if (++row >= 10)
            {
                break;
            }
        }
    }

    public void show_repair_counts()
    {
        string text;
        EquipDesc? nanobots = Player_FindCargo(nanobotsID);
        int count = 0;
        if (nanobots != null)
        {
            count = nanobots.count > 999 ? 999 : nanobots.count;
        }
        text = Text.Fit(CFormat.Swprintf("%d", count), 31);
        repairCount!.handle_message(TEXT_SET_TEXT, text, 16);

        EquipDesc? batteries = Player_FindCargo(batteriesID);
        count = 0;
        if (batteries != null)
        {
            count = batteries.count > 999 ? 999 : batteries.count;
        }
        text = Text.Fit(CFormat.Swprintf("%d", count), 31);
        batteryCount!.handle_message(TEXT_SET_TEXT, text, 16);
    }

    public bool has_loot_in_range()
    {
        GameObject? player = Space_GetPlayer();
        if (player == null || HUD_IsCruiseEngaged())
        {
            return false;
        }
        CShip? ship = CShip.cast(player);
        if (ship == null)
        {
            return false;
        }
        IBehaviorManager? behavior = ship.get_behavior_interface();
        if (behavior == null || !behavior.port.steerable || ship.is_using_tradelane())
        {
            return false;
        }

        for (GameObject? loot = ObjDB_First((int)OBJDB_LOOT); loot != null; loot = loot.next)
        {
            Vector offset = loot.get_position() - player.get_position();
            if (offset.MagnitudeSquared() < LOOT_RANGE_SQUARED &&
                ship.get_space_for_cargo_type(CLoot.cast(loot)!.contents_arch()) > 0)
            {
                return true;
            }
        }
        return false;
    }

    public void tractor_loot()
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }

        StdVector<IObjRW?> loot = new();
        for (GameObject? @object = ObjDB_First((int)OBJDB_LOOT); @object != null; @object = @object.next)
        {
            Vector offset = @object.get_position() - player.get_position();
            if (offset.MagnitudeSquared() < LOOT_RANGE_SQUARED)
            {
                loot.push_back(@object);
            }
        }

        int count = loot.size();
        StdVector<float> values = new();
        for (int i = 0; i < count; i++)
        {
            float value = 0.0f;
            CLoot? item = CLoot.cast(loot[i]!.cobject());
            if (item != null)
            {
                Archetype.Equipment? arch = item.contents_arch();
                uint id = arch!.archID.get_id();
                if (arch.volume == 0.0f)
                {
                    value = 1.0e30f;
                }
                else if (id == nanobotsID || id == batteriesID)
                {
                    value = 1.0e20f;
                }
                else
                {
                    GoodInfo? good = GoodList.find_by_id(Arch2Good(id));
                    if (good != null)
                    {
                        value = good.price;
                    }
                }
            }
            values.push_back(value);
        }

        bool sorted;
        do
        {
            sorted = true;
            for (int i = 0; i < count - 1; i++)
            {
                if (values[i] < values[i + 1])
                {
                    (values[i], values[i + 1]) = (values[i + 1], values[i]);
                    (loot[i], loot[i + 1]) = (loot[i + 1], loot[i]);
                    sorted = false;
                }
            }
        }
        while (!sorted);

        Ship? ship = Ship.cast(player);
        if (ship != null)
        {
            ship.tractor_all(loot);
        }
    }
}

internal static partial class HUD_Status_cpp
{
    internal static HUDFACTORY<HUD_Status> factory;
    internal const float REFRESH_TIME = 1.0f;
    internal const float LOOT_RANGE_SQUARED = 1000000.0f;
    internal static bool autoLevel = true;
    internal static bool autoAvoidance = false;
    internal static bool hudShown = false;
    internal static bool hudMouseSteering = false;
}
