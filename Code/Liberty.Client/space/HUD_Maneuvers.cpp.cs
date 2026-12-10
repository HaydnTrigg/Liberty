
namespace Liberty.Client;
using static Liberty.Client.HUD_Maneuvers_cpp;

public partial class NameValue
{
    public static bool find(NameValue[] table, string? key, ref uint result, uint count)
    {
        for (uint i = 0; i < count; i++)
        {
            NameValue entry = table[i];
            if (entry.name != null && CRuntime.StrICmp(key, entry.name) == 0)
            {
                result = entry.value;
                return true;
            }
        }
        return false;
    }
}

public partial class HUD_Maneuvers
{
    public HUD_Maneuvers(INI_Reader ini)
    {
        hudManeuvers = this;
        while (ini.read_value())
        {
            if (!ini.is_value("maneuver"))
                continue;
            Maneuver maneuver = new Maneuver();
            maneuver.nickname = ini.get_value_string(0)!;
            maneuver.toolTip = FloatToInt(ini.get_value_float(1));
            maneuver.toolTip2 = FloatToInt(ini.get_value_float(2));
            maneuver.iconName = ini.get_value_string(3)!;
            uint key = 0;
            maneuver.key = NameValue.find(MANEUVER_KEYS, maneuver.nickname, ref key, 4) ? (int)key : 0;
            maneuver.behavior = BehaviorTypes.get_behavior_id(maneuver.nickname);
            maneuver.litIconName = ini.get_value_string(4)!;
            maneuver.icon = ButtonControl_FindIcon(maneuver.iconName);
            maneuver.litIcon = ButtonControl_FindIcon(maneuver.litIconName);
            maneuvers.push_back(maneuver);
        }
        HUDItem_state.name = "Maneuvers";
        setup(null, 0);
        name = "HUD_Maneuvers";
        type = "HUD_Maneuvers";
        requestState = 0;
        formationTarget.CopyFrom((IObjRW?)null);
        trailDistance = TRAIL_DISTANCE_START;
        unknown3B0 = 0;
        frameCount = 0;
        throttleRate = 0.0f;
        tabModel = 1;
    }

    protected override void Destruct()
    {
        hudManeuvers = null;
        formationTarget.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
        HUDItem_state.Delete();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        frame = create_static("ManeuverFrame", "Interface\\HUD\\HUD_maneuverbox9.cmp", new Vector(0.0f, 0.176f, -0.5f), null,
            new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
        frameCount = 9;
        frameSize.set(frame!.@object);

        for (int i = 0; i < 4; i++)
        {
            buttons[i] = null;
            if (i >= maneuvers.size())
                continue;
            string name = CFormat.Sprintf("ManeuverButton%d", i);
            Maneuver maneuver = maneuvers[i];
            ButtonControl? button = create_button_control(name, maneuver.iconName, null, "ui_select_item", null,
                BUTTON_POSITIONS[i], null, new Vector(0.014f, 0.014f, 0.0f), false, true, false, false, maneuver.toolTip, 0,
                maneuver.key);
            buttons[i] = button;
            button!.homePosition = BUTTON_POSITIONS[i];
            button.handle_message(WIN_HIDE, 1, 0);
        }

        tab = create_static("ManeuverTab", TAB_MODEL, new Vector(0.0f, 0.292f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false,
            false, false, true, false, false, true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
        tab!.handle_message(WIN_HIDE, 1, 0);
        tabSize.set(tab.@object);

        cruiseButton = create_button_control("ManeuverCruiseButton", "interface\\HUD\\hud_mnvrwarp.3db", null,
            "ui_select_item", null, new Vector(0.0f, 0.297f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true, false,
            false, 3065, 0, USER_CRUISE);
        cruiseButton!.handle_message(WIN_HIDE, 1, 0);

        foreach (int @event in MANEUVER_EVENTS)
            ((Event.Handler)this).add(@event);

        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        move_to(transform.Translation);
        return base.setup(parent, param);
    }

    public virtual bool handle(int @event)
    {
        if (@event == USER_MANEUVER_BRAKE_REVERSE && !KeyMap_GetState()!.down)
        {
            HUD_SetBrakeReverse(false);
            return true;
        }

        if (NeuroNet_IsUnavailable() || Letterbox_IsOn())
        {
            if (IsSlideKey(@event) && !KeyMap_GetState()!.down)
            {
                HUD_StrafeBurst(0);
                return true;
            }
            return false;
        }

        IBehaviorManager? behavior = ExistingPlayerBehavior();
        if (behavior == null)
            return false;
        int current = behavior.behaviorID;

        switch (@event)
        {
            case USER_MANEUVER_TRAIL_CLOSER:
                if (current == BEHAVIOR_TRAIL)
                {
                    trailDistance -= TRAIL_DISTANCE_STEP;
                    if (trailDistance < TRAIL_DISTANCE_MIN)
                        trailDistance = TRAIL_DISTANCE_MIN;
                    HUD_SetDirection(0.0f, 0.0f, trailDistance);
                }
                return true;

            case USER_MANEUVER_TRAIL_FARTHER:
                if (current == BEHAVIOR_TRAIL)
                {
                    trailDistance += TRAIL_DISTANCE_STEP;
                    if (trailDistance > TRAIL_DISTANCE_MAX)
                        trailDistance = TRAIL_DISTANCE_MAX;
                    HUD_SetDirection(0.0f, 0.0f, trailDistance);
                }
                return true;

            case USER_MANEUVER_CORKSCREW_EVADE:
                start_maneuver(BEHAVIOR_EVADE, false);
                return true;

            case USER_MANEUVER_SLIDE_EVADE_LEFT:
            case USER_MANEUVER_SLIDE_EVADE_RIGHT:
            case USER_MANEUVER_SLIDE_EVADE_UP:
            case USER_MANEUVER_SLIDE_EVADE_DOWN:
                if (KeyMap_GetState()!.down)
                    HUD_StrafeBurst(StrafeDirection(@event));
                else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_LEFT))
                    HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_LEFT));
                else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_RIGHT))
                    HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_RIGHT));
                else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_UP))
                    HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_UP));
                else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_DOWN))
                    HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_DOWN));
                else
                    HUD_StrafeBurst(0);
                return true;

            case USER_CRUISE:
                HUD_SetCruise(!HUD_IsCruiseEngaged());
                return true;

            case USER_CANCEL:
            {
                if (NeuroNet_IsWindowOpen())
                    return false;

                if (!hudStatus!.rearView && hudStatus.turretView)
                {
                    KeyMap_SendEvent(USER_AUTO_TURRET, false);
                    return true;
                }

                CShip? ship = CShip.cast(Space_GetPlayer());
                if (ship != null && !ship.is_launching())
                {
                    int running = ship.get_behavior_interface()!.behaviorID;
                    bool cancelled = false;
                    if (running != BEHAVIOR_NONE && running != BEHAVIOR_FREE_FLIGHT)
                    {
                        if (!start_maneuver(BEHAVIOR_FREE_FLIGHT, false))
                            return false;
                        cancelled = true;
                    }
                    if (HUD_IsCruiseEngaged())
                    {
                        HUD_SetCruise(false);
                        cancelled = true;
                    }
                    if (cancelled)
                        Messaging_Say(CreateID("cancelled"), false);
                }
                return true;
            }

            case USER_MANEUVER_ENGINEKILL:
                HUD_SetEngineEngaged(!HUD_IsEngineActive());
                return true;

            case USER_MANEUVER_BRAKE_REVERSE:
                HUD_SetBrakeReverse(KeyMap_GetState()!.down);
                return true;

            case USER_INC_THROTTLE:
                throttleRate = KeyMap_GetState()!.down ? 1.0f : 0.0f;
                return true;

            case USER_DEC_THROTTLE:
                if (HUD_IsCruiseEngaged())
                    HUD_SetCruise(false);
                throttleRate = KeyMap_GetState()!.down ? -1.0f : 0.0f;
                return true;

            case USER_WHEEL:
                if (mouseWheel < 0)
                {
                    float throttle = HUD_GetThrottle() - THROTTLE_WHEEL_STEP;
                    if (throttle < 0.0f)
                        throttle = 0.0f;
                    HUD_SetThrottle(throttle);
                }
                else if (mouseWheel > 0)
                {
                    float throttle = HUD_GetThrottle() + THROTTLE_WHEEL_STEP;
                    if (throttle > 1.0f)
                        throttle = 1.0f;
                    HUD_SetThrottle(throttle);
                }
                return true;

            case USER_MANEUVER_TRAIL:
            case USER_MANEUVER_EVADE:
            case USER_MANEUVER_DOCK:
            case USER_MANEUVER_GOTO:
            case USER_MANEUVER_FACE:
            case USER_MANEUVER_DRASTIC_EVADE:
            case USER_MANEUVER_FORMATION:
            case USER_MANEUVER_STRAFE:
            case USER_MANEUVER_FREE_FLIGHT:
                for (int i = 0; i < 4; i++)
                {
                    if (buttons[i] != null && maneuvers[i].key == @event)
                    {
                        choose_maneuver(maneuvers[i]);
                        break;
                    }
                }
                return true;

            default:
                return false;
        }
    }

    public override void update_disabled()
    {
        if (Mouse_IsEnabled() && Space_GetPlayer() != null && !Letterbox_IsOn())
            set_hidden(false);
        base.update_disabled();
    }

    public override void update()
    {
        if (throttleRate != 0.0f)
        {
            float throttle = HUD_GetThrottle() + (float)(Timing_GetDelta() * throttleRate);
            if (throttle > 1.0f)
                throttle = 1.0f;
            if (throttle < 0.0f)
                throttle = 0.0f;
            HUD_SetThrottle(throttle);
        }
        if (Mouse_IsEnabled() && GetConfigOption((int)CONFIG_INTERFACE) != 0 && GetConfigOption((int)CONFIG_HUD) != 0 &&
            Space_GetPlayer() != null && !Letterbox_IsOn())
            update_buttons();
        else
            set_hidden(true);
        base.update();
    }

    public override void draw()
    {
        if (Space_IsLoading())
            return;

        if (PerfOptions.FindCallback("autohide_maneuver_bar")!.applied > 0.999)
        {
            if (!frameSize.hit(AreaTransform(frame), Win3D_GetMousePosition()) &&
                !tabSize.hit(AreaTransform(tab), Win3D_GetMousePosition()))
                return;
        }
        base.draw();
    }

    public void update_buttons()
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
            return;
        IBehaviorManager behavior = CShip.cast(player)!.get_behavior_interface()!;
        int current = behavior.behaviorID;

        int[] order = new int[] { 0, 2, 1, 3 };
        int shown = 0;
        Maneuver? running = null;
        foreach (int i in order)
        {
            ButtonControl? button = buttons[i];
            if (button == null)
                continue;
            Maneuver maneuver = maneuvers[i];
            maneuver.running = false;
            bool offered = (maneuver.behavior != BEHAVIOR_NONE && maneuver.behavior != BEHAVIOR_DRASTIC_EVADE) ||
                current == maneuver.behavior;
            bool allowed = (int)behavior.external_player_evaluate(maneuver.behavior) != MANEUVER_REFUSED ||
                (maneuver.behavior == BEHAVIOR_DOCK && is_lane_disrupted()) || current == maneuver.behavior;
            shown++;
            button.handle_message(WIN_HIDE, 0, 0);
            if (offered && allowed)
            {
                running = maneuver;
                button.handle_message(WIN_SET_COLOR, MsgArg.Of(colorGrey), 0);
                bool lit = maneuver.behavior == current;
                button.handle_message(WIN_SET_SELECTED, lit, 0);
                if ((lit || (!NeuroNet_IsUnavailable() && button.hit_test(Win3D_GetMousePosition()))) &&
                    maneuver.litIconName.Length != 0)
                {
                    button.handle_message(WIN_SET_MODEL, maneuver.litIconName, 0);
                    button.icon = maneuver.litIcon;
                }
                else
                {
                    button.handle_message(WIN_SET_MODEL, maneuver.iconName, 0);
                    button.icon = maneuver.icon;
                }
            }
            else
            {
                button.handle_message(WIN_SET_MODEL, maneuver.litIconName, 0);
                button.icon = maneuver.litIcon;
                button.handle_message(WIN_SET_COLOR, MsgArg.Of(colorGrey), 1);
            }
        }
        if (running != null)
            running.running = true;

        set_frame_model(shown);
        float x = (shown & 1) != 0 ? 0.0f : 0.02f;
        x -= shown / 2 * 0.04f;
        foreach (ButtonControl? button in buttons)
        {
            if (button != null && button.visible)
            {
                Vector offset = new Vector(x, 0.1777f, 0.5f);
                button.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
                x += 0.04f;
            }
        }
        show_tab(current);
    }

    public void show_tab(int current)
    {
        if (current != BEHAVIOR_FREE_FLIGHT && current != BEHAVIOR_GOTO && current != BEHAVIOR_TRAIL &&
            current != BEHAVIOR_EVADE && current != BEHAVIOR_DOCK)
        {
            tab!.handle_message(WIN_HIDE, 1, 0);
            cruiseButton!.handle_message(WIN_HIDE, 1, 0);
            return;
        }

        tab!.handle_message(WIN_HIDE, 0, 0);
        int index = 0;
        if (current == BEHAVIOR_GOTO)
            index = 1;
        else if (current == BEHAVIOR_DOCK)
            index = 2;
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);
        if (buttons[index] != null)
        {
            var offsetBox = new global::System.Runtime.CompilerServices.StrongBox<Vector>(offset);
            buttons[index]!.handle_message(WIN_GET_OFFSET, MsgArg.Of(offsetBox), 0);
            offset = offsetBox.Value;
        }
        if (tabModel != 1)
        {
            tabModel = 1;
            tab.handle_message(WIN_SET_MODEL, TAB_MODEL, 0);
            tabSize.set(tab.@object);
        }
        offset.X *= 2.0f;
        offset.Y = 0.2938f;
        offset.Z = -1.0f;
        tab.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);

        cruiseButton!.handle_message(WIN_HIDE, 0, 0);
        if (current != BEHAVIOR_GOTO && current != BEHAVIOR_FREE_FLIGHT && current != BEHAVIOR_DOCK)
            offset.X -= 0.032f;
        offset.Y = 0.297f;
        offset.Z = 0.0f;
        cruiseButton.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
        cruiseButton.handle_message(WIN_SET_SELECTED, HUD_IsCruiseEngaged(), 0);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == WIN_CLICKED && Space_GetPlayer() != null)
        {
            for (int i = 0; i < 4; i++)
            {
                if (MsgArg.Of(buttons[i]) == arg1)
                {
                    choose_maneuver(maneuvers[i]);
                    break;
                }
            }
        }
        return 0;
    }

    public bool start_maneuver(int maneuver, bool answered)
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship == null)
            return false;
        IBehaviorManager behavior = ship.get_behavior_interface()!;
        bool result = false;
        IDirectiveInfo info = new IDirectiveInfo();
        info.behavior = maneuver;
        info.fireWeapons = 0;
        info.kind = 1;

        switch (maneuver)
        {
            case BEHAVIOR_NONE:
            case BEHAVIOR_FREE_FLIGHT:
            {
                IDirectiveInfo cancel = new IDirectiveInfo();
                cancel.fireWeapons = 0;
                cancel.kind = 1;
                cancel.behavior = BEHAVIOR_FREE_FLIGHT;
                result = behavior.set_current_directive(cancel, null);
                HUD_ResetDirection();
                break;
            }

            case BEHAVIOR_TRAIL:
            {
                IObjRW? target = ship.get_target();
                if (target == null)
                    return false;
                Pub.AI.DirectiveTrailOp op = new Pub.AI.DirectiveTrailOp();
                op.target = target.get_id();
                op.distance = trailDistance;
                op.unknown14 = unknown3B0;
                result = behavior.set_current_directive(info, op);
                break;
            }

            case BEHAVIOR_STRAFE:
            {
                IObjRW? target = ship.get_target();
                if (target == null)
                    return false;
                Pub.AI.DirectiveStrafeOp op = new Pub.AI.DirectiveStrafeOp();
                op.target = target.get_id();
                result = behavior.set_current_directive(info, op);
                break;
            }

            case BEHAVIOR_FACE:
            {
                Pub.AI.DirectiveFaceOp op = new Pub.AI.DirectiveFaceOp();
                IObjRW? target = ship.get_target();
                if (target != null)
                {
                    op.target = target.get_id();
                    op.faceType = 1;
                }
                else
                {
                    op.faceType = 2;
                    op.position = ship.get_orientation().GetK() * -FACE_AHEAD + ship.get_position();
                    op.target = 0;
                }
                op.engineKill = true;
                result = behavior.set_current_directive(info, op);
                break;
            }

            case BEHAVIOR_GOTO:
            {
                Pub.AI.DirectiveGotoOp op = new Pub.AI.DirectiveGotoOp();
                op.keepMoving = false;
                IObjRW? target = ship.get_target();
                if (target != null)
                {
                    op.gotoType = 0;
                    op.target = target.get_id();
                    float radius = 0.0f;
                    Vector center = default;
                    target.get_physical_radius(ref radius, ref center);
                    uint type = 0;
                    float factor = 1.0f;
                    target.get_type(ref type);
                    if ((type & (OBJ_FIGHTER | OBJ_FREIGHTER)) != 0)
                        factor = 5.0f;
                    else if ((type & (OBJ_GUNBOAT | OBJ_TRANSPORT)) != 0)
                        factor = 2.0f;
                    else if ((type & (OBJ_CRUISER | OBJ_CAPITAL | OBJ_MINING)) != 0)
                        factor = 1.0f;
                    else if ((type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN | OBJ_BLACKHOLE)) != 0)
                        factor = 0.5f;
                    else if ((type & OBJ_SOLARS) != 0)
                        factor = 1.0f;
                    op.range = factor * radius;
                    if (op.range < 100.0f)
                        op.range = 100.0f;
                    if (type == OBJ_WAYPOINT)
                        op.range = 100.0f;
                    else if (type == OBJ_TRADELANE_RING)
                        op.range = 750.0f;
                }
                else
                {
                    op.gotoType = 1;
                    op.position = ship.get_orientation().GetK() * -GOTO_AHEAD + ship.get_position();
                    op.range = 500.0f;
                }
                result = behavior.set_current_directive(info, op);
                if (target == null)
                    HUD_ResetDirection();
                break;
            }

            case BEHAVIOR_FORMATION:
            {
                if (answered)
                {
                    Pub.AI.DirectiveFormationOp op = new Pub.AI.DirectiveFormationOp();
                    behavior.set_current_directive(info, op);
                    break;
                }
                if (requestState == 1)
                    break;
                formationTarget.CopyFrom(ship.get_target());
                if (formationTarget.get() != null)
                {
                    IObjRW? leader = null;
                    formationTarget.get()!.get_formation_leader(ref leader);
                    if (leader != null)
                        formationTarget.CopyFrom(leader);
                    requestState = 1;
                    if (behavior.behaviorID == BEHAVIOR_DOCK)
                    {
                        info.kind = 0;
                        behavior.set_current_directive(info, null);
                    }
                    uint leaderID = formationTarget.get()!.get_id();
                    const uint param = 0;
                    HUDItem_state.target.get()!.request_event(REQUEST_FORMATION, leaderID, param, 0, this);
                }
                return true;
            }

            case BEHAVIOR_DOCK:
            {
                IObjRW? target = ship.get_target();
                if (target == null)
                    return false;
                Pub.AI.DirectiveDockOp op = new Pub.AI.DirectiveDockOp();
                op.target = target.get_id();
                result = behavior.set_current_directive(info, op);
                break;
            }

            case BEHAVIOR_CRUISE:
            case BEHAVIOR_LOOT:
                result = behavior.set_current_directive(info, null);
                break;
        }

        IObjRW? shipTarget = ship.get_target();
        if (shipTarget != null)
        {
            XSetManeuver set = new XSetManeuver();
            set.unknown00 = HUDItem_state.target.get()!.get_id();
            set.unknown04 = shipTarget.get_id();
            set.unknown08 = (uint)maneuver;
            Globals.g_pServer!.SetManeuver(clientID, set);
        }
        return result;
    }

    public virtual bool response(uint type, uint response, uint param)
    {
        if (type == REQUEST_FORMATION)
        {
            if (response == 0)
            {
                requestState = 2;
                start_maneuver(BEHAVIOR_FORMATION, true);
            }
            else if (response == unchecked((uint)-1))
                requestState = 2;
            else
            {
                requestState = 3;
                start_maneuver(BEHAVIOR_NONE, false);
            }
        }
        return false;
    }

    public void choose_maneuver(Maneuver maneuver)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null || NeuroNet_IsUnavailable())
            return;

        if (maneuver.behavior == BEHAVIOR_NONE)
        {
            start_maneuver(BEHAVIOR_NONE, false);
            Messaging_Say(CreateID("cancelled"), false);
            return;
        }

        IBehaviorManager behavior = CShip.cast(player)!.get_behavior_interface()!;
        int current = behavior.behaviorID;
        if (current == maneuver.behavior)
        {
            if (current != BEHAVIOR_NONE && current != BEHAVIOR_FREE_FLIGHT)
                start_maneuver(maneuver.behavior, false);
            return;
        }

        if ((int)behavior.external_player_evaluate(maneuver.behavior) != MANEUVER_REFUSED)
        {
            Messaging_SayByName(maneuver.nickname);
            start_maneuver(maneuver.behavior, false);
            if (maneuver.behavior == BEHAVIOR_TRAIL)
            {
                trailDistance = TRAIL_DISTANCE_START;
                unknown3B0 = 0;
            }
        }
        else if (maneuver.behavior == BEHAVIOR_DOCK && is_lane_disrupted())
            Messaging_Say(CreateID("nnvoice_trade_lane_disrupted"), false);
    }

    public void set_frame_model(int count)
    {
        if (count == -1)
        {
            count = 0;
            IBehaviorManager? behavior = ExistingPlayerBehavior();
            if (behavior == null)
                return;
            foreach (Maneuver maneuver in maneuvers)
            {
                if (maneuver.behavior != BEHAVIOR_NONE &&
                    (int)behavior.external_player_evaluate(maneuver.behavior) != MANEUVER_REFUSED)
                    count++;
            }
        }
        if (frameCount == count)
            return;
        frameCount = count;
        if (count > 9)
            frameCount = 9;

        if (frameCount > 0)
            frame!.handle_message(WIN_SET_MODEL, FRAME_MODELS[frameCount - 1], 0);
        frameSize.set(frame!.@object);
        frameSize.y *= 2.5f;
        size = new WinSize(0.174f, 0.036f, 0.0f);
        frameSize.x *= 1.1f;
        mouseAreaOffset = new Vector(0.002f, 0.351f, 0.0f);
    }

    public bool is_lane_disrupted()
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship == null)
            return false;
        IObjRW? target = ship.get_target();
        if (target == null)
            return false;
        uint type = 0;
        if (target.get_type(ref type) != 0 || (type & OBJ_TRADELANE_RING) == 0)
            return false;
        CEqObj? @object = CEqObj.cast(target.cobject());
        if (@object == null)
            return false;
        float capacity = 0.0f;
        float strength = 0.0f;
        HUD_GetShieldPoints(@object, ref capacity, ref strength, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<bool>());
        return !(strength > 0.0f);
    }

    public override bool hit_test(in Vector mouse)
    {
        if (base.hit_test(mouse))
            return true;
        return tabSize.hit(AreaTransform(tab), mouse);
    }

    public void end_mouse_steering(uint unknown)
    {
    }
}

internal static partial class HUD_Maneuvers_cpp
{
    internal static HUDFACTORY<HUD_Maneuvers> factory;
    internal const float TRAIL_DISTANCE_MIN = 20.0f;
    internal const float TRAIL_DISTANCE_MAX = 2000.0f;
    internal const float TRAIL_DISTANCE_STEP = 20.0f;
    internal const float TRAIL_DISTANCE_START = 100.0f;
    internal const float THROTTLE_WHEEL_STEP = 0.2f;
    internal const float GOTO_AHEAD = 100000.0f;
    internal const float FACE_AHEAD = 10000.0f;
    internal const int MANEUVER_REFUSED = 2;
    internal const uint REQUEST_FORMATION = 1;
    internal static readonly Vector[] BUTTON_POSITIONS = new Vector[]
    {
        new Vector(0.0f, 0.231f, 0.3f),
        new Vector(-0.12f, 0.231f, 0.015f),
        new Vector(-0.07f, 0.231f, 0.015f),
        new Vector(-0.03f, 0.231f, 0.015f)
    };
    internal static readonly string? TAB_MODEL = "Interface\\Baseside\\CITY_maneuvertab1.cmp";
    internal static readonly NameValue[] MANEUVER_KEYS = new NameValue[]
    {
        new() { name = "Dock", value = USER_MANEUVER_DOCK },
        new() { name = "Goto", value = USER_MANEUVER_GOTO },
        new() { name = "Formation", value = USER_MANEUVER_FORMATION },
        new() { name = "FreeFlight", value = USER_MANEUVER_FREE_FLIGHT }
    };
    internal static readonly string?[] FRAME_MODELS = new string?[] { "Interface\\HUD\\HUD_maneuverbox2.cmp", "Interface\\HUD\\HUD_maneuverbox3.cmp", "Interface\\HUD\\HUD_maneuverbox4.cmp", "Interface\\HUD\\HUD_maneuverbox5.cmp", "Interface\\HUD\\HUD_maneuverbox6.cmp", "Interface\\HUD\\HUD_maneuverbox7.cmp", "Interface\\HUD\\HUD_maneuverbox8.cmp", "Interface\\HUD\\HUD_maneuverbox9.cmp", "Interface\\HUD\\HUD_maneuverbox9.cmp" };
    internal static readonly int[] MANEUVER_EVENTS = new int[]
    {
        USER_MANEUVER_TRAIL, USER_MANEUVER_EVADE, USER_MANEUVER_DOCK, USER_MANEUVER_GOTO, USER_MANEUVER_FACE,
        USER_MANEUVER_ENGINEKILL, USER_MANEUVER_BRAKE_REVERSE, USER_MANEUVER_DRASTIC_EVADE, USER_MANEUVER_FORMATION,
        USER_MANEUVER_STRAFE, USER_MANEUVER_FREE_FLIGHT, USER_CRUISE, USER_MANEUVER_TRAIL_CLOSER,
        USER_MANEUVER_TRAIL_FARTHER, USER_MANEUVER_CORKSCREW_EVADE, USER_MANEUVER_SLIDE_EVADE,
        USER_MANEUVER_SLIDE_EVADE_RIGHT, USER_MANEUVER_SLIDE_EVADE_LEFT, USER_MANEUVER_SLIDE_EVADE_UP,
        USER_MANEUVER_SLIDE_EVADE_DOWN, USER_INC_THROTTLE, USER_DEC_THROTTLE, USER_WHEEL, USER_CANCEL
    };

    internal static IBehaviorManager? ExistingPlayerBehavior()
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        return ship != null ? ship.get_behavior_interface() : null;
    }

    internal static Transform AreaTransform(StaticControl? control)
    {
        Transform t = Transform.Identity;
        if (control!.@object.is_valid())
            t = DALib.Engine.GetTransform(control.@object.instance);
        else
            t.Translation = control.get_position();
        t.Translation += control.mouseAreaOffset;
        return t;
    }

    internal static int StrafeDirection(int @event)
    {
        switch (@event)
        {
            case USER_MANEUVER_SLIDE_EVADE_LEFT:
                return 1;
            case USER_MANEUVER_SLIDE_EVADE_RIGHT:
                return 2;
            case USER_MANEUVER_SLIDE_EVADE_UP:
                return 3;
            case USER_MANEUVER_SLIDE_EVADE_DOWN:
                return 4;
            default:
                return 0;
        }
    }

    internal static bool IsSlideKey(int @event)
    {
        return StrafeDirection(@event) != 0;
    }
}
