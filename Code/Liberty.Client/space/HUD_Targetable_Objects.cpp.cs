
namespace Liberty.Client;
using static Liberty.Client.HUD_Targetable_Objects_cpp;

public partial class HUD_Targetable_Objects
{
    public HUD_Targetable_Objects(INI_Reader ini)
    {
        targetableObjects = this;
        HUDItem_state.name = "Targetable_Objects";
        setup(null, 0);
        name = "Targetable_Objects";
        type = "Targetable_Objects";
        waypointPlace.waypoint = true;
        waypointPlace.flags = OBJ_WAYPOINT;
        objectivePlace.objective = true;
        objectivePlace.flags = OBJ_WAYPOINT;
        hoverIndex = -1;
        hoverSize = 0.0f;
        scanner = null;
        list = null;
        pickedObject = null;
        alarmTime = ALARM_MIN_PERIOD;
        alarmPeriod = ALARM_MIN_PERIOD;
        alarmOn = true;
        trailTime = TRAIL_PERIOD;
        trailPeriod = TRAIL_PERIOD;
        trailOff = true;
        radiationTime = RADIATION_PERIOD;
        radiationOn = true;
        lagTime = LAG_PERIOD;
        lagOff = false;
        targetSubObj = SUBOBJ_ID_NONE;
        targetID = 0;
        alarmSaid = false;

        rangeText = create_text("ReticleRangeText", "HudSmall", new Vector(0.003f, 0.0f, 0.0f), null, LABEL_WIDTH, 0.03f,
            1.0f, (int)IDS_RANGE_TEXT, 1, 0, false);
        rangeText!.handle_message(WIN_HIDE, 1, 0);
        rangeText.handle_message(WIN_SET_COLOR, MsgArg.Of(colorWhite), 1);

        Vector alertSize = new Vector(0.018f, 0.018f, 0.0f);
        Vector noStart = new Vector(0.0f, 0.0f, 0.0f);
        missileAlarm = create_static("MissileAlert", "Interface\\hud\\HUD_missilealert.3db", new Vector(0.126f, 0.213f, -0.6f),
            null, alertSize, false, false, false, true, false, false, true, 0, 0, false, noStart);
        trailingIndicator = create_static("TrailAlert", "Interface\\hud\\HUD_trailalert.3db",
            new Vector(-0.126f, 0.213f, -0.6f), null, alertSize, false, false, false, true, false, false, true, 0, 0, false,
            noStart);
        radiationAlarm = create_static("RadiationAlert", "Interface\\hud\\HUD_radiationalert.3db",
            new Vector(0.126f, 0.177f, -0.6f), null, alertSize, false, false, false, true, false, false, true, 0, 0, false,
            noStart);
        lagIndicator = create_static("LagAlert", "Interface\\multiplayer\\MULTI_lag.3db", new Vector(-0.126f, 0.177f, -0.6f),
            null, alertSize, false, false, false, true, false, false, true, 0, 0, false, noStart);
        (WinControl? window, uint toolTip)[] alerts =
        {
            (missileAlarm, IDS_MISSILE_ALERT),
            (trailingIndicator, IDS_TRAIL_ALERT),
            (radiationAlarm, IDS_RADIATION_ALERT),
            (lagIndicator, 0),
        };
        foreach (var alert in alerts)
        {
            alert.window!.handle_message(STATIC_SET_COLORS, MsgArg.Of(colorRed),
                MsgArg.Of(colorRed));
            if (alert.toolTip != 0)
            {
                alert.window.handle_message(WIN_SET_TOOLTIP, alert.toolTip, 0);
            }
            alert.window.handle_message(WIN_HIDE, 1, 0);
        }

        targetArrowModel.load("interface\\hud\\hud_targetarrow.3db", null, true);
        targetArrowHatModel.load("interface\\hud\\hud_targetarrowhat.3db", null, true);
        targetArrowPlayerModel.load("interface\\hud\\hud_targetarrowplayer.3db", null, true);
        targetHealthModel.load("interface\\hud\\hud_targethealth.3db", null, true);
        targetShieldsModel.load("interface\\hud\\hud_targetshields.3db", null, true);
        targetArrowQuotesModel.load("interface\\hud\\hud_targetarrowquotes.3db", null, true);
        nonSelectedArrowModel.load("interface\\hud\\hud_nonselectedarrow.3db", null, true);
        nonSelectedArrowHatModel.load("interface\\hud\\hud_nonselectedarrowhat.3db", null, true);
        nonSelectedPlayerArrowModel.load("interface\\hud\\hud_nonselectedplayerarrow.3db", null, true);
        lootArrowModel.load("interface\\hud\\hud_lootarrow.3db", null, true);
        nonSelectedArrowQuotesModel.load("interface\\hud\\hud_nonselectedarrowquotes.3db", null, true);
        global::System.Span<float> box = stackalloc float[6];
        targetHealthModel.get_bounding_box(box);
        arrowHullBar[0] = box[1];
        arrowHullBar[1] = box[5];
        arrowHullBar[2] = box[0] - box[1];
        arrowHullBar[3] = box[4];
        targetShieldsModel.get_bounding_box(box);
        arrowShieldBar[0] = box[1];
        arrowShieldBar[1] = box[5];
        arrowShieldBar[2] = box[0] - box[1];
        arrowShieldBar[3] = box[4];

        reticleModel.load("interface\\hud\\hud_reticle.3db", null, true);
        reticleQuotesModel.load("interface\\hud\\hud_reticle_quotes.3db", null, true);
        reticleArrowsModel.load("interface\\hud\\hud_reticle_arrows.3db", null, true);
        reticleHealthModel.load("interface\\hud\\hud_reticle_health.3db", null, true);
        reticleShieldsModel.load("interface\\hud\\hud_reticle_shields.3db", null, true);
        waypointReticleModel.load("interface\\hud\\hud_waypointreticle.3db", null, true);
        selectedWaypointModel.load("interface\\hud\\hud_selectedwaypoint.3db", null, true);
        nonSelectedWaypointModel.load("interface\\hud\\hud_nonselectedwaypoint.3db", null, true);
        waypointReticleModel.get_bounding_box(box);
        waypointReticleWidth = box[0] - box[1];
        waypointReticleHeight = box[2] - box[3];
        reticleModel.get_bounding_box(box);
        reticleBox[0] = box[1];
        reticleBox[1] = box[3];
        reticleBox[2] = box[0] - box[1];
        reticleBox[3] = box[2] - box[3];
        reticleHealthModel.get_bounding_box(box);
        reticleHullBar[0] = box[1];
        reticleHullBar[1] = box[3];
        reticleHullBar[2] = box[0] - box[1];
        reticleHullBar[3] = box[2];
        reticleShieldsModel.get_bounding_box(box);
        reticleShieldBar[0] = box[1];
        reticleShieldBar[1] = box[3];
        reticleShieldBar[2] = box[0] - box[1];
        reticleShieldBar[3] = box[2];

        currentTargetCorner = ButtonControl_FindIcon("CurrentTargetCorner");
        currentTargetHat = ButtonControl_FindIcon("CurrentTargetHat");
        waypointTarget = ButtonControl_FindIcon("WaypointTarget");
        waypointArrow = ButtonControl_FindIcon("WaypointArrow");
        lootArrow = ButtonControl_FindIcon("LootArrow");
        nsTargetArrow = ButtonControl_FindIcon("NSTargetArrow");
        nsTargetHat = ButtonControl_FindIcon("NSTargetHat");
        playerArrow = ButtonControl_FindIcon("PlayerArrow");
        currentTargetArrow = ButtonControl_FindIcon("CurrentTargetArrow");
        currentTargetArrowOutline = ButtonControl_FindIcon("CurrentTargetArrowOutline");
        currentTargetArrowHat = ButtonControl_FindIcon("CurrentTargetArrowHat");
        nsArrowBackground = ButtonControl_FindIcon("NSArrowBackground");
        lootArrowBackground = ButtonControl_FindIcon("LootArrowBackground");
        waypointArrowBackground = ButtonControl_FindIcon("WaypointArrowBackground");
        playerArrowBackground = ButtonControl_FindIcon("PlayerArrowBackground");
        smallFont = Font.FindFont("HudSmall");
        playerNameFont = Font.FindFont("PlayerName");

        string buffer = "";
        if (LoadResourceString(IDS_WAYPOINT, ref buffer, 128) == 0)
        {
            buffer = "";
        }
        SetUpLabel(waypointLabel, smallFont, waypointReticleWidth * 2.0f, buffer);
        if (LoadResourceString(IDS_OBJECTIVE_LABEL, ref buffer, 128) == 0)
        {
            buffer = "";
        }
        SetUpLabel(objectiveLabel, smallFont, waypointReticleWidth * 2.0f, buffer);

        nameObject = 0;
        nameUnits = -1;
        nameVisited = -1;
        rank = -1;
        nameTime = 0.0f;
        aim = new Vector(0.0f, 0.0f, 0.0f);
        aimAtMark = false;
        aimAttitude = 0;
        lastTargetID = 0;
        zoomTime = 0.0f;
        clickTaken = false;
    }

    protected override void Destruct()
    {
        targetableObjects = null;
        foreach (var mark in leadMarks)
        {
            mark.Delete();
        }
        leadMarks.clear();
        for (var it = playerLabels.rbegin(); it != playerLabels.rend(); ++it)
        {
            it.Value.second.Delete();
        }
        playerLabels.clear();
        rankLabel.Delete();
        playerNameLabel.Delete();
        nameLabel.Delete();
        objectiveLabel.Delete();
        waypointLabel.Delete();
        nonSelectedWaypointModel.Delete();
        selectedWaypointModel.Delete();
        waypointReticleModel.Delete();
        reticleShieldsModel.Delete();
        reticleHealthModel.Delete();
        reticleArrowsModel.Delete();
        reticleQuotesModel.Delete();
        reticleModel.Delete();
        lootArrowModel.Delete();
        nonSelectedPlayerArrowModel.Delete();
        nonSelectedArrowQuotesModel.Delete();
        nonSelectedArrowHatModel.Delete();
        nonSelectedArrowModel.Delete();
        targetArrowQuotesModel.Delete();
        targetShieldsModel.Delete();
        targetHealthModel.Delete();
        targetArrowPlayerModel.Delete();
        targetArrowHatModel.Delete();
        targetArrowModel.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
        HUDItem_state.Delete();
    }

    public virtual void set_target(IObjRW? @object)
    {
        HUDItem_state.target.CopyFrom(@object);
        scanner = null;
        if (HUDItem_state.target.get() != null)
        {
            CShip? ship = CShip.cast(((GameObject)HUDItem_state.target.get()!).CBase_state.cobj);
            scanner = CEScanner.cast(ship!.equipManager.FindFirst(CEquip.SCANNER_TYPE));
        }
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        move_to(transform.Translation);
        if (!base.setup(parent, param))
        {
            return false;
        }
        ((Event.Handler)this).add(USER_BUTTON0);
        return true;
    }

    public Vector get_aim()
    {
        return aim;
    }

    public void hide_indicators()
    {
        missileAlarm!.hide();
        trailingIndicator!.hide();
        radiationAlarm!.hide();
        lagIndicator!.hide();
    }

    public virtual void render(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_HUD) == 0 || !Mouse_IsEnabled() || Space_GetPlayer() == null)
        {
            hide_indicators();
            return;
        }

        hoverPlace = null;
        GameObject? player = Space_GetPlayer();
        pick = Space_PickScreen(GetCurrentCamera(), (float)MousePosition.X,
            (float)MousePosition.Y, player!.CBase_state.cobj, true);
        foreach (var mark in leadMarks)
        {
            mark.Delete();
        }
        leadMarks.clear();
        make_places();
        draw_listed();
        draw_places();
        gather_lead_marks();
        CShip? ship = CShip.cast(player.CBase_state.cobj);
        if (ship != null && !ship.is_using_tradelane() && !ship.is_cruise_active())
        {
            draw_lead_marks();
        }
        update_aim();
        update_missile_alarm();
        update_trailing_indicator();
        update_radiation();
        update_lag_indicator();

        float range = defaultScannerRange;
        if (scanner != null)
        {
            range = scanner.GetRadarRange();
        }
        bool limited = false;
        float reach = 1.0e30f;
        if (range < defaultScannerRange)
        {
            reach = range;
            limited = true;
        }

        Win3D? over = Win3D_GetMouseOver();
        int attitude = 0;
        bool cross = true;
        if (over == null)
        {
            if (hoverIndex < 0)
            {
                if (pickedObject != null)
                {
                    GameObject? @object = ObjDB_FindByID(pickedObject.get_id(), (int)OBJDB_ANY);
                    if (@object != null)
                    {
                        attitude = NeuroNet_GetAttitude(Ship.cast(player), @object);
                        cross = false;
                    }
                    if (limited && SurfaceDistance(pickedObject, player) > reach)
                    {
                        cross = true;
                    }
                    CEqObj? eq = CEqObj.cast(pickedObject);
                    if (eq != null && eq.is_cloaked() != 0)
                    {
                        cross = true;
                    }
                }
            }
            else
            {
                GameObject? @object = (GameObject?)list!.list[hoverIndex].get();
                if (@object != null)
                {
                    CSolar? solar = CSolar.cast(@object.CBase_state.cobj);
                    if (solar != null && !solar.GetParentNickname().IsEmpty())
                    {
                        GameObject? parent = ObjDB_FindByID(solar.GetParentNickname().get_id(), (int)OBJDB_SOLAR);
                        if (parent != null)
                        {
                            @object = parent;
                        }
                    }
                    attitude = NeuroNet_GetAttitude(Ship.cast(player), @object);
                    CEqObj? eq = CEqObj.cast(@object.CBase_state.cobj);
                    if (eq == null || eq.is_cloaked() == 0)
                    {
                        cross = false;
                    }
                }
            }
        }
        if (cross && over != null)
        {
            Mouse_SetCursor("Arrow", false);
        }
        else
        {
            if (cross)
            {
                if (!aimAtMark)
                {
                    Mouse_SetCursor("Cross", false);
                }
            }
            else if (attitude == -1)
            {
                Mouse_SetCursor("hostile", false);
            }
            else if (attitude == 0)
            {
                Mouse_SetCursor("neutral", false);
            }
            else if (attitude == 1)
            {
                Mouse_SetCursor("friendly", false);
            }
            if (aimAtMark)
            {
                if (aimAttitude == -1)
                {
                    Mouse_SetCursor("fire", false);
                }
                else if (aimAttitude == 0)
                {
                    Mouse_SetCursor("fire_neutral", false);
                }
                else if (aimAttitude == 1)
                {
                    Mouse_SetCursor("fire_friendly", false);
                }
            }
        }

        if (ToolTip_IsRequested() || over != null || NeuroNet_IsUnavailable() || !HUD_IsShown() || HUD_IsMouseSteering())
        {
            return;
        }
        using ToolTipInfo tip = new();
        if (hoverIndex < 0)
        {
            if (pickedObject == null)
            {
                return;
            }
            if (limited && SurfaceDistance(pickedObject, player) > reach)
            {
                return;
            }
            CEqObj? eq2 = CEqObj.cast(pickedObject);
            if (eq2 != null && eq2.is_cloaked() != 0)
            {
                return;
            }
            if (HUD_IsUnvisitedSolar(pickedObject))
            {
                tip.ids = HUD_GetTypeName(pickedObject);
                if (tip.ids != 0)
                {
                    tip.id = (int)~pickedObject.get_id();
                    ToolTip_Request(tip);
                }
            }
            else if (HUD_Targetable_Objects_GetText(pickedObject, tip.text, pickedObject.GetOwnerPlayer() != 0 ? 1 : 2, true))
            {
                tip.id = (int)pickedObject.get_id();
                tip.ids = Ship_GetObjectName(pickedObject);
                ToolTip_Request(tip);
            }
            return;
        }
        GameObject? object2 = (GameObject?)list!.list[hoverIndex].get();
        if (object2 == null)
        {
            return;
        }
        CSimple? simple = CSimple.cast(object2.CBase_state.cobj);
        if (simple == null)
        {
            return;
        }
        simple = ParentOf(simple);
        if (simple == null)
        {
            return;
        }
        CEqObj? eq3 = CEqObj.cast(simple);
        if (eq3 != null && eq3.is_cloaked() != 0)
        {
            return;
        }
        if (HUD_IsUnvisitedSolar(simple))
        {
            tip.ids = HUD_GetTypeName(simple);
            if (tip.ids != 0)
            {
                tip.id = (int)simple.get_id();
                ToolTip_Request(tip);
            }
        }
        else if (HUD_Targetable_Objects_GetText(simple, tip.text, simple.GetOwnerPlayer() != 0 ? 1 : 2, true))
        {
            tip.id = (int)simple.get_id();
            tip.ids = Ship_GetObjectName(simple);
            ToolTip_Request(tip);
        }
    }

    public bool get_screen_place(in Vector position, float radius, ref Vector screen, ref float size, ref float distance)
    {
        global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
        Vector view = camera!.InverseTransform.RotateTranslate(position);
        bool onScreen = false;
        if (-view.Z >= camera.ZNear && ((EngineCamera)camera).vector_to_screen(ref screen, position))
        {
            onScreen = ClampToScreen(ref screen);
            screen.Z = 0.0f;
        }
        distance = (Space_GetPlayer()!.get_position() - position).Magnitude();
        if (onScreen)
        {
            float radii = distance / radius * 10.0f;
            float scale = radii < 100.0f ? 10.0f * radii + 2000.0f : 3000.0f;
            size = scale / radii;
            if (size < MARK_MIN_SIZE)
            {
                size = MARK_MIN_SIZE;
            }
            else if (size > MARK_MAX_SIZE)
            {
                size = MARK_MAX_SIZE;
            }
        }
        return onScreen;
    }

    public void make_places()
    {
        list = scanner!.scanList;
        places.clear();
        GameObject? player = Space_GetPlayer();
        CShip? ship = player != null ? CShip.cast(player.CBase_state.cobj) : null;

        waypointPlace.shown = false;
        waypointPlace.valid = false;
        waypointPlace.id = 0;
        if (Player_GetWaypointCount() > 0)
        {
            PlayerWaypoint? waypoint = Player_GetWaypoint(0);
            if (waypoint != null && waypoint.system == Player_GetSystem())
            {
                Vector position = waypoint.pos;
                float radius = 40.0f;
                if (waypoint.@object != 0)
                {
                    GameObject? @object = ObjDB_FindByID(waypoint.@object, (int)OBJDB_ANY);
                    if (@object != null)
                    {
                        waypointPlace.id = waypoint.@object;
                        radius = @object.CBase_state.cobj!.radius;
                        position = @object.CBase_state.cobj.transform.Translation;
                    }
                }
                waypointPlace.valid = true;
                waypointPlace.worldPosition = position;
                waypointPlace.shown = get_screen_place(position, radius, ref waypointPlace.position, ref waypointPlace.radius,
                    ref waypointPlace.depth);
                if (waypointPlace.radius < 30.0f)
                {
                    waypointPlace.radius = 30.0f;
                }
            }
        }

        objectivePlace.shown = false;
        objectivePlace.valid = false;
        objectivePlace.id = 0;
        if (Player_GetObjectiveCount() > 0)
        {
            MissionObjective? objective = Player_GetObjective(0);
            Vector position = default;
            uint system = 0;
            if (objective != null && objective.get_location(ref position, ref system) && system == Player_GetSystem())
            {
                objectivePlace.valid = true;
                objectivePlace.worldPosition = position;
                GameObject? @object = objective.get_object();
                objectivePlace.id = @object != null ? @object.get_id() : 0;
                objectivePlace.shown = get_screen_place(position, 40.0f, ref objectivePlace.position, ref objectivePlace.radius,
                    ref objectivePlace.depth);
                if (objectivePlace.radius < 30.0f)
                {
                    objectivePlace.radius = 30.0f;
                }
            }
        }

        float bestDistance = 0.0f;
        hoverSize = 1e8f;
        hoverIndex = -1;
        pickedObject = null;
        for (int i = 0; i < list.count; i++)
        {
            places.emplace_back();
            TargetablePlace place = places.back();
            IObjRW? @object = list.list[i].get();
            if (@object == null)
            {
                continue;
            }
            if (ship == null)
            {
                continue;
            }

            place.worldPosition = @object.get_position();
            place.objective = objectivePlace.valid && @object.get_id() == objectivePlace.id;
            place.waypoint = waypointPlace.valid && @object.get_id() == waypointPlace.id;
            place.id = @object.get_id();
            uint type = 0;
            if (@object.get_type(ref type) != 0)
            {
                continue;
            }
            CShip? other = CShip.cast(@object.cobject());
            if (other != null && other.is_player())
            {
                place.playerShip = true;
            }
            if ((type & (OBJ_ASTEROID | OBJ_NON_TARGETABLE)) != 0)
            {
                continue;
            }
            int kind = (int)OBJDB_ANY;
            if ((type & OBJ_SHIPS) != 0)
            {
                kind = (int)OBJDB_SHIP;
            }
            else if ((type & OBJ_SOLARS) != 0)
            {
                kind = (int)OBJDB_SOLAR;
            }
            else if ((type & OBJ_LOOT) != 0)
            {
                kind = (int)OBJDB_LOOT;
            }
            if (kind != (int)OBJDB_ANY)
            {
                Simple? simple2 = (Simple?)ObjDB_FindByID(@object.get_id(), kind);
                if (simple2 != null)
                {
                    place.listed = simple2.listed;
                }
            }

            Vector position = @object.get_center_of_mass();
            float radius = @object.cobject()!.hierarchy_radius();
            Vector screen = default;
            float size = 0.0f;
            float distance = 0.0f;
            place.flags = type;
            if (get_screen_place(position, radius, ref screen, ref size, ref distance))
            {
                place.position = screen;
                place.radius = size;
                place.depth = distance;
                place.shown = true;
                if (MousePosition.X >= screen.X - size && MousePosition.X <= screen.X + size &&
                    MousePosition.Y >= screen.Y - size && MousePosition.Y <= screen.Y + size)
                {
                    if (size == hoverSize && distance > bestDistance)
                    {
                        continue;
                    }
                    hoverIndex = i;
                    bestDistance = distance;
                    hoverSize = size;
                }
            }
            else
            {
                place.shown = false;
                place.depth = distance;
            }
        }

        if (hoverIndex >= 0)
        {
            places[hoverIndex].underMouse = true;
            return;
        }

        if (ship == null)
        {
            return;
        }
        CSimple? simple = CSimple.cast(pick.@object);
        if (simple == null || (simple.type & (OBJ_ASTEROID | OBJ_NON_TARGETABLE)) != 0)
        {
            return;
        }
        Vector center = default;
        float radius2 = simple.get_physical_radius_r(ref center);
        float distance2 = (center - player!.get_position()).Magnitude();
        if (!(distance2 / radius2 < PICK_RADII))
        {
            return;
        }
        simple = ParentOf(simple);
        if (simple == null)
        {
            return;
        }
        pickedObject = simple;
        uint id = simple.get_id();
        for (int j = 0; j < list.count; j++)
        {
            IObjRW? object2 = list.list[j].get();
            if (object2 != null && object2.get_id() == id)
            {
                hoverIndex = j;
                places[j].underMouse = true;
                return;
            }
        }
    }

    public void draw_listed()
    {
        GameObject? player = Space_GetPlayer();
        if (scanner == null || player == null)
        {
            return;
        }
        CShip? ship = CShip.cast(player.CBase_state.cobj);
        if (ship == null)
        {
            return;
        }
        IObjRW? target = ship.get_target();
        uint targetId = target != null ? target.get_id() : 0;

        glDisable(GL_LIGHTING);
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_CULL_FACE);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_FOG);
        EngineLight.disable_all();
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFFu);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);

        for (int i = 0; i < list!.count; i++)
        {
            IObjRW? @object = list.list[i].get();
            if (@object == null)
            {
                continue;
            }
            TargetablePlace place = places[i];
            if (place.flags == 0 || @object.get_id() == targetId || place.objective)
            {
                continue;
            }

            RGBA color = colorLightBlue;
            uint flags = place.flags;
            bool hostile = false;
            if (player.kind == (int)OBJDB_SHIP)
            {
                color = NeuroNet_GetObjectColor(player, (GameObject?)@object);
                if (NeuroNet_GetAttitude(player, (GameObject?)@object) == -1)
                {
                    hostile = true;
                }
            }
            if ((flags & OBJ_LOOT) != 0)
            {
                color = colorWhite;
            }
            if (place.underMouse)
            {
                if (!NeuroNet_IsUnavailable())
                {
                    color = BlinkColor(color);
                }
            }
            else
            {
                if (HUD_Comm_IsSpeaker(@object.get_id()))
                {
                    color = colorYellow;
                }
                float alpha = 1.25f - place.depth * 0.0004f;
                if ((flags & OBJ_LOOT) != 0)
                {
                    alpha *= 0.5f;
                }
                if (alpha < 0.0f)
                {
                    alpha = 0.0f;
                }
                else if (alpha > 1.0f)
                {
                    alpha = 1.0f;
                }
                color.a = (byte)FloatToInt(color.a * alpha);
            }
            if ((flags & (OBJ_SHIPS | OBJ_LOOT)) != 0 || place.objective || place.listed)
            {
                draw_mark(place, color, hostile, place.listed);
            }

            if (!place.shown)
            {
                continue;
            }
            if ((flags & OBJ_SHIPS) != 0)
            {
                if (!hostile)
                {
                    continue;
                }
            }
            else if ((flags & OBJ_GUIDED) != 0)
            {
                IObjRW? itsTarget = null;
                @object.get_target(ref itsTarget);
                if (itsTarget == null || itsTarget.get_id() != player.get_id())
                {
                    continue;
                }
            }
            else if ((flags & OBJ_MINE) == 0)
            {
                continue;
            }
            AddLeadMark(leadMarks, ship, @object);
        }
    }

    public void draw_mark(TargetablePlace place, in RGBA color, bool hostile, bool listed)
    {
        float radius = place.radius;
        if (radius == 0.0f)
        {
            return;
        }
        Vector position = place.position;
        Vector[] corners =
        {
            new Vector(-radius, -radius, 0.0f) + position,
            new Vector(radius, -radius, 0.0f) + position,
            new Vector(radius, radius, 0.0f) + position,
            new Vector(-radius, radius, 0.0f) + position,
        };
        uint argb = ColorToARGB(color);
        uint rgb = argb & 0x00FFFFFF;

        float f = 0.2f - (radius - MARK_MIN_SIZE) * 0.15f / (MARK_MAX_SIZE - MARK_MIN_SIZE);
        Vector along(in Vector from, in Vector to)
        {
            return (to - from) * f + from;
        }
        if (hostile)
        {
            Vector left1 = along(corners[0], corners[3]);
            WireControls_AddScreenLine(along(corners[0], corners[1]), left1, argb, rgb, 2.0f);
            Vector right2 = along(corners[2], corners[1]);
            WireControls_AddScreenLine(along(corners[2], corners[3]), right2, argb, rgb, 2.0f);
            right2.Y += 1.0f;
            Vector right1 = along(corners[1], corners[2]);
            WireControls_AddScreenLine(along(corners[1], corners[0]), right1, argb, rgb, 2.0f);
            Vector left2 = along(corners[3], corners[0]);
            WireControls_AddScreenLine(left2, along(corners[3], corners[2]), argb, rgb, 2.0f);
            left2.Y += 1.0f;
            if (listed)
            {
                WireControls_AddScreenLine(left1, left2, argb, rgb, 2.0f);
                WireControls_AddScreenLine(right1, right2, argb, rgb, 2.0f);
            }
        }
        else
        {
            void bracket(int corner, int first, int second)
            {
                WireControls_AddScreenLine(along(corners[corner], corners[first]), corners[corner], argb, rgb, 2.0f);
                WireControls_AddScreenLine(corners[corner], along(corners[corner], corners[second]), argb, rgb, 2.0f);
            }
            bracket(0, 1, 3);
            bracket(2, 3, 1);
            bracket(1, 0, 2);
            bracket(3, 0, 2);
        }

        float half = f * radius;
        float width = half + half;
        if (place.playerShip)
        {
            if (listed)
            {
                argb = (uint)(((color.a & 0xff) << 24) | ((0 & 0xff) << 16) | ((0 & 0xff) << 8) | (0xFF & 0xff));
                rgb = (uint)(((0 & 0xff) << 24) | ((0 & 0xff) << 16) | ((0 & 0xff) << 8) | (0xFF & 0xff));
            }
            float height = width * 0.25f;
            DrawChevron(position, -radius, half, width, height, argb, rgb);
            DrawChevron(position, radius, half, -width, height, argb, rgb);
        }
        else if (listed)
        {
            DrawChevron(position, -radius, half, width, half, argb, rgb);
            DrawChevron(position, radius, half, -width, half, argb, rgb);
        }
    }

    public void draw_diamond(TargetablePlace place, in RGBA color)
    {
        float radius = place.radius;
        ref readonly Vector position = ref place.position;
        global::System.Span<Vector> points = stackalloc Vector[4]
        {
            position + new Vector(0.0f, radius, 0.0f),
            position + new Vector(radius, 0.0f, 0.0f),
            position + new Vector(0.0f, -radius, 0.0f),
            position + new Vector(-radius, 0.0f, 0.0f),
        };
        uint argb = ColorToARGB(color);
        uint rgb = argb & 0x00FFFFFF;
        for (int i = 0; i < 4; i++)
        {
            WireControls_AddScreenLine(points[i], points[(i + 1) % 4], argb, rgb, 2.0f);
        }
    }

    public void draw_places()
    {
        rangeText!.handle_message(WIN_HIDE, 0, 0);
        hoverObjectID = 0;
        glCamera(interfaceCamera);
        GameObject? player = Space_GetPlayer();
        if (scanner != null && player != null)
        {
            CShip? ship = CShip.cast(player.CBase_state.cobj);
            if (ship == null)
            {
                return;
            }

            bool waypointTarget = false;
            bool objectiveTarget = false;
            bool special = false;
            bool listed = false;
            IObjRW? target = ship.get_target();
            uint targetId = 0;
            if (target != null)
            {
                targetId = target.get_id();
                if (lastTargetID != targetId)
                {
                    zoomTime = 0.0f;
                    lastTargetID = targetId;
                }
                if (waypointPlace.valid && target.get_position() == waypointPlace.worldPosition)
                {
                    waypointTarget = listed = special = true;
                }
                if (objectivePlace.valid && target.get_position() == objectivePlace.worldPosition)
                {
                    objectiveTarget = listed = special = true;
                }
            }
            else
            {
                lastTargetID = 0;
            }

            if (!waypointTarget && waypointPlace.valid)
            {
                if (waypointPlace.shown)
                {
                    draw_diamond(waypointPlace, waypointColor);
                    Vector position = interfaceCamera.screen_to_view(waypointPlace.position.X,
                        waypointPlace.position.Y - waypointPlace.radius * 1.1f);
                    position *= -1.0f / position.Z;
                    DrawLabel(rangeText, waypointLabel, position);
                }
                else
                {
                    draw_edge_arrow(waypointPlace);
                }
            }
            if (!objectiveTarget && objectivePlace.valid)
            {
                if (objectivePlace.shown)
                {
                    draw_diamond(objectivePlace, waypointColor);
                    Vector position = interfaceCamera.screen_to_view(objectivePlace.position.X,
                        objectivePlace.position.Y - objectivePlace.radius * 1.1f);
                    position *= -1.0f / position.Z;
                    DrawLabel(rangeText, objectiveLabel, position);
                }
                else
                {
                    draw_edge_arrow(objectivePlace);
                }
            }

            for (int i = 0; i < list!.count; i++)
            {
                IObjRW? @object = list.list[i].get();
                TargetablePlace place = places[i];
                if (@object == null)
                {
                    continue;
                }
                bool isTarget = @object.get_id() == targetId;
                if (isTarget)
                {
                    listed = true;
                }
                if (!place.shown)
                {
                    draw_object_arrow(@object, place, isTarget);
                    continue;
                }
                if (isTarget)
                {
                    if (!special)
                    {
                        draw_target_place(@object, place);
                    }
                    continue;
                }
                if (!place.playerShip || !(place.depth < 3000.0f))
                {
                    continue;
                }
                Vector position = interfaceCamera.screen_to_view(place.position.X, place.position.Y - place.radius - 2.0f);
                position *= -1.0f / position.Z;
                CShip? other = CShip.cast(@object.cobject());
                if (other == null)
                {
                    continue;
                }

                var emplaced = playerLabels.try_emplace(other.get_id());
                var it = emplaced.first;
                bool added = emplaced.second;
                if (added)
                {
                    uint shortName = 0;
                    uint affiliation = 0;
                    if (Reputation.Vibe.GetAffiliation(other.get_vibe(), ref affiliation, false) == 0)
                    {
                        shortName = Reputation.get_short_name(affiliation);
                    }
                    string name = "";
                    if (HUD_IsShownFaction(shortName))
                    {
                        AppendFaction(ref name, shortName);
                    }
                    name = Text.Fit(name + other.get_pilot_name(), 255);
                    SetUpLabel(it.Value.second, playerNameFont, LABEL_WIDTH, name);
                }
                DrawLabel(rangeText, it.Value.second, position);
            }

            if (!listed || special)
            {
                target = ship.get_target();
                if (target != null)
                {
                    TargetablePlace place = new();
                    target.get_type(ref place.flags);
                    place.worldPosition = target.get_position();
                    if ((place.flags & (OBJ_SOLARS | OBJ_SHIPS | OBJ_LOOT)) != 0)
                    {
                        Simple? simple = ObjDB_FindByID(target.get_id(), (int)OBJDB_ANY) as Simple;
                        if (simple != null)
                        {
                            place.listed = simple.listed;
                        }
                    }
                    CShip? other = CShip.cast(target.cobject());
                    if (other != null && other.is_player())
                    {
                        place.playerShip = true;
                    }
                    Vector position = target.get_center_of_mass();
                    float radius = target.cobject()!.hierarchy_radius();
                    Vector screen = default;
                    float size = 0.0f;
                    float distance = 0.0f;
                    bool shown = get_screen_place(position, radius, ref screen, ref size, ref distance);
                    if (shown)
                    {
                        place.position = screen;
                        place.radius = size;
                    }
                    place.depth = distance;
                    place.objective = objectivePlace.valid && target.get_position() == objectivePlace.worldPosition;
                    place.waypoint = waypointPlace.valid && target.get_position() == waypointPlace.worldPosition;
                    if (shown)
                    {
                        draw_target_place(target, place);
                    }
                    else
                    {
                        draw_object_arrow(target, place, true);
                    }
                }
            }
        }
        rangeText.handle_message(WIN_HIDE, 1, 0);
    }

    public void draw_distance(float closing, int distance, in Vector position)
    {
        int range = distance;
        if (closing > 0.0f)
        {
            range = FloatToInt(distance - closing);
            if (range < 0)
            {
                range = 0;
            }
        }
        string text;
        if (range <= 2000)
        {
            text = Text.Fit(CFormat.Sprintf("%d M", range), 255);
        }
        else
        {
            int thousands = range / 1000;
            text = Text.Fit(CFormat.Sprintf("%d.%d K", thousands, (range - thousands * 1000) / 100), 255);
        }
        rangeText!.set_text_ascii(text);
        rangeText.handle_message(WIN_SET_POSITION, MsgArg.Of(position), 0);
        rangeText.draw();
    }

    public void draw_target_place(IObjRW? @object, TargetablePlace? place)
    {
        uint flags = place!.flags;
        if ((flags & OBJ_SHIPS) != 0)
        {
            CShip? ship2 = CShip.cast(@object!.cobject());
            if (ship2 == null)
            {
                return;
            }
            uint affiliation = 0;
            if (Reputation.Vibe.GetAffiliation(ship2.get_vibe(), ref affiliation, false) != 0)
            {
                return;
            }
        }
        bool marked = false;
        if (ContactList_IsWaypointOrObjective(@object!.get_id()))
        {
            flags = OBJ_WAYPOINT;
            marked = true;
        }
        GameObject? player = Space_GetPlayer();
        bool speaking = HUD_Comm_IsSpeaker(@object.get_id());
        bool hats = place.listed || place.objective;

        Vector corner = new Vector(0.08f, 0.05f, 0.0f);
        Vector offset = new Vector(0.091f, 0.0f, 0.0f);
        float scale = 1.0f - (1.0f - place.radius / MARK_MAX_SIZE) * 0.25f;
        if (zoomTime < ZOOM_TIME)
        {
            if (zoomTime == 0.0f)
            {
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_TARGET_EXPAND_BRACKETS);
            }
            zoomTime += (float)Timing_GetDelta();
            float zoom = zoomTime / ZOOM_TIME;
            if (zoom < 1.0f)
            {
                if (scale > 0.25f)
                {
                    scale = (scale - 0.25f) * zoom + 0.25f;
                }
                corner *= zoom;
                offset *= zoom;
            }
        }

        Vector position = interfaceCamera.screen_to_view(place.position.X, place.position.Y);
        position *= -1.0f / position.Z;
        Transform transform = Transform.Identity;
        transform.Orientation.Scale(scale);
        transform.Translation = position;

        bool waypoint = (flags & OBJ_WAYPOINT) != 0;
        RGBA color = waypoint || place.objective ? waypointColor : MarkColor(@object);
        if (speaking)
        {
            color = colorYellow;
        }

        if (!waypoint && currentTargetCorner != null)
        {
            Vector mirrored = new Vector(-corner.X, corner.Y, corner.Z);
            float size = scale * 0.04f;
            ButtonControl_DrawIcon(currentTargetCorner, corner + position, color, size, 1, 0.0f);
            ButtonControl_DrawIcon(currentTargetCorner, position - corner, color, size, 2, 0.0f);
            ButtonControl_DrawIcon(currentTargetCorner, mirrored + position, color, size, 0, 0.0f);
            ButtonControl_DrawIcon(currentTargetCorner, position - mirrored, color, size, 3, 0.0f);
        }
        else if (waypoint && waypointTarget != null)
        {
            float size = scale * 0.25f;
            float fade = ((position.X * position.X + position.Y * position.Y) * 4.0f - 0.01f) / 0.29f;
            if (fade > 1.0f)
            {
                fade = 1.0f;
            }
            else if (fade < 0.0f)
            {
                fade = 0.0f;
            }
            RGBA faded = color;
            faded.a = (byte)FloatToInt(fade * 255.0f + (1.0f - fade) * 150.0f);
            ButtonControl_DrawIcon(waypointTarget, position, faded, size, 0, 0.0f);
        }
        if (hats && !waypoint)
        {
            ButtonControl_DrawIcon(currentTargetHat, position - offset, color, 0.04f, 0, 0.0f);
            ButtonControl_DrawIcon(currentTargetHat, position + offset, color, 0.04f, 1, 0.0f);
        }

        Bars bars = new(@object);
        if (waypoint)
        {
            transform.Translation += new Vector(0.003f, -0.04f, 0.0f);
        }
        glWorldTransform(null, transform * interfaceCamera.transform);
        bars.draw(reticleHullBar, reticleShieldBar, false);

        float height = reticleBox[3];
        if ((place.flags & OBJ_WAYPOINT) != 0)
        {
            Vector at2 = position;
            at2.Y = scale * (height * 0.4f) + position.Y;
            draw_distance(0.0f, FloatToInt(place.depth), at2);
            Vector label = position;
            label.Y = scale * (height * 0.8f) + position.Y;
            DrawLabel(rangeText, place.waypoint ? waypointLabel : objectiveLabel, label);
            return;
        }

        Vector at = position;
        at.Y = height * 0.4f * scale + position.Y;
        float closing = 0.0f;
        if (@object.cobject() != null)
        {
            closing = @object.cobject()!.hierarchy_radius();
        }
        draw_distance(closing, FloatToInt(place.depth), at);

        CShip? ship = CShip.cast(@object.cobject());
        CSimple? simple = CSimple.cast(@object.cobject());
        bool isPlayer = ship != null && ship.ownerPlayer != 0;
        if (simple != null)
        {
            int units = 1;
            CLoot? loot = CLoot.cast(simple);
            if (loot != null)
            {
                units = (int)loot.units;
            }
            int visited = HUD_IsUnvisitedSolar(simple) ? 0 : 1;
            bool ring = (simple.type & OBJ_TRADELANE_RING) != 0;
            bool gate = (simple.type & OBJ_JUMP_GATE) != 0;
            if (nameObject != simple.get_id() || nameUnits != units || visited != nameVisited)
            {
                CEqObj? eq = CEqObj.cast(simple);
                bool based = eq != null && eq.is_base();
                WString name = new();
                if (HUD_Targetable_Objects_GetText(simple, name, ship != null || based || ring || gate ? 1 : 0, false))
                {
                    string text = "";
                    if (ship == null)
                    {
                        if (visited == 0)
                        {
                            string buffer = "";
                            if (LoadResourceString(HUD_GetTypeName(simple), ref buffer, 128) == 0)
                            {
                                buffer = "";
                            }
                            text = buffer;
                        }
                        else
                        {
                            text = Text.Fit(text + name.str, 255);
                        }
                    }
                    else
                    {
                        uint affiliation = 0;
                        if (Reputation.Vibe.GetAffiliation(ship.get_vibe(), ref affiliation, false) == 0)
                        {
                            uint shortName = Reputation.get_short_name(affiliation);
                            if (HUD_IsShownFaction(shortName))
                            {
                                AppendFaction(ref text, shortName);
                            }
                        }
                        text = Text.Fit(text + name.str, 255);
                    }
                    nameObject = simple.get_id();
                    nameUnits = units;
                    nameVisited = visited;
                    nameTime = 0.0f;
                    if (isPlayer)
                    {
                        SetUpLabel(playerNameLabel, playerNameFont, LABEL_WIDTH, text);
                    }
                    else
                    {
                        SetUpLabel(nameLabel, smallFont, LABEL_WIDTH, text);
                    }
                }
                else
                {
                    nameUnits = -1;
                    nameVisited = -1;
                    nameObject = 0;
                    nameTime = 0.0f;
                    (isPlayer ? playerNameLabel : nameLabel).clear();
                }
            }
            if (ring)
            {
                nameTime += (float)Timing_GetDelta();
                if (nameTime > 10.0f)
                {
                    nameObject = 0;
                }
            }
            Vector named = position;
            named.Y = height * 0.55f * scale + position.Y;
            if (marked)
            {
                named.Y += 0.03f;
            }
            DrawLabel(rangeText, isPlayer ? playerNameLabel : nameLabel, named);
            if (place.objective)
            {
                named = position;
                named.Y = (marked ? height : height * 0.7f) * scale + position.Y;
                DrawLabel(rangeText, objectiveLabel, named);
            }
        }
        if (ship != null)
        {
            int toughness = @object.get_toughness();
            if (toughness != rank)
            {
                string buffer = "";
                if (toughness >= 0 && toughness < 10000)
                {
                    buffer = Text.Fit(CFormat.Sprintf("%d", toughness), 127);
                    rank = toughness;
                }
                SetUpLabel(rankLabel, smallFont, LABEL_WIDTH, buffer);
            }
            Vector ranked = position;
            ranked.Y = height * 0.34f * scale + position.Y;
            ranked.X = reticleBox[2] * 0.37f * scale + ranked.X;
            DrawLabel(rangeText, rankLabel, ranked);
        }
        if ((place.flags & OBJ_SOLARS) == 0)
        {
            AddLeadMark(leadMarks, CShip.cast(player!.CBase_state.cobj), @object);
        }
    }

    public void draw_edge_arrow(TargetablePlace? place)
    {
        global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
        Vector local = CameraTransform(camera).InverseRotateTranslate(place!.worldPosition);
        Vector edge = EdgePoint(local, ARROW_DEPTH, EDGE_ARROW_REACH, EDGE_ARROW_REACH);
        if (waypointArrow != null && waypointArrowBackground != null)
        {
            ButtonControl_DrawIcon(waypointArrowBackground, edge, ARROW_BACK_COLOR, 0.06f, 0, 0.0f);
            ButtonControl_DrawIcon(waypointArrow, edge, waypointColor, 0.06f, 0, 0.0f);
        }
        if (IsMouseOn(edge, ARROW_DEPTH, ARROW_MOUSE_SIZE))
        {
            hoverPlace = place;
            hoverObjectID = 0;
        }
    }

    public void draw_object_arrow(IObjRW? @object, TargetablePlace? place, bool selected)
    {
        if ((place!.flags & OBJ_SHIPS) != 0)
        {
            CShip? ship = CShip.cast(@object!.cobject());
            if (ship == null)
            {
                return;
            }
            uint affiliation = 0;
            if (Reputation.Vibe.GetAffiliation(ship.get_vibe(), ref affiliation, false) != 0)
            {
                return;
            }
        }

        uint flags = place.flags;
        bool player = place.playerShip;
        bool loot = (flags & OBJ_LOOT) != 0;
        bool speaking = HUD_Comm_IsSpeaker(@object!.get_id());
        bool hostile = place.listed || place.objective;
        bool waypoint = (flags & OBJ_WAYPOINT) != 0;
        float attitude = 0.0f;
        if (Space_GetPlayer() != null)
        {
            @object.get_attitude_towards(ref attitude, Space_GetPlayer());
        }

        if (!selected)
        {
            if (!hostile && !player && !(attitude <= Reputation.HOSTILE_REPUTATION))
            {
                return;
            }
            if ((flags & (OBJ_PLANET | OBJ_DOCKING_RING | OBJ_JUMP_GATE)) != 0 || place.objective || place.waypoint)
            {
                return;
            }
        }
        else
        {
            if (ContactList_IsWaypointOrObjective(@object.get_id()))
            {
                waypoint = true;
            }
            zoomTime = 0.0f;
        }

        float fade = 1.0f;
        if (!selected)
        {
            float from = loot ? 500.0f : 1500.0f;
            if (place.depth > from)
            {
                fade = 1.0f - (place.depth - from) * 0.001f;
            }
        }
        if (fade < 0.0f)
        {
            fade = 0.0f;
        }
        if (fade > 1.0f)
        {
            fade = 1.0f;
        }
        byte alpha = (byte)FloatToInt(fade * 255.0f);
        RGBA dark = ARROW_BACK_COLOR;
        dark.a = alpha;
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        EngineLight.disable_all();
        RGBA color = waypoint ? waypointColor : MarkColor(@object);
        if (speaking)
        {
            color = colorYellow;
        }
        color.a = alpha;

        global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
        Vector local = CameraTransform(camera).InverseRotateTranslate(@object.get_center_of_mass());
        Transform arrow = default;
        Matrix3 rotate = RotateMatrix(new Vector(0.0f, 0.0f, 180.0f));
        Matrix3 orientation = LookMatrix(new Vector(local.X, local.Y, 0.0f)) * rotate;
        arrow.Orientation = orientation;
        arrow.Translation = EdgePoint(local, ARROW_DEPTH, OBJECT_ARROW_REACH_X, OBJECT_ARROW_REACH_Y);
        float heading = 0.0f;
        if (!waypoint)
        {
            Vector k = orientation.GetK();
            heading = HeadingAngle(k.X, k.Y);
        }
        float angle = heading + MathConstants.Pi - MathConstants.Pi / 4.0f;

        if (!selected)
        {
            if (loot)
            {
                if (lootArrow != null && lootArrowBackground != null)
                {
                    ButtonControl_DrawIcon(lootArrowBackground, arrow.Translation, dark, 0.05f, 0, angle);
                    ButtonControl_DrawIcon(lootArrow, arrow.Translation, color, 0.05f, 0, angle);
                }
            }
            else if (!waypoint && !player)
            {
                if (nsTargetArrow != null && nsArrowBackground != null)
                {
                    ButtonControl_DrawIcon(nsArrowBackground, arrow.Translation, dark, 0.05f, 0, angle);
                    ButtonControl_DrawIcon(nsTargetArrow, arrow.Translation, color, 0.05f, 0, angle);
                }
            }
            if (player && playerArrow != null && playerArrowBackground != null)
            {
                ButtonControl_DrawIcon(playerArrowBackground, arrow.Translation, dark, 0.05f, 0, angle);
                ButtonControl_DrawIcon(playerArrow, arrow.Translation, color, 0.05f, 0, angle);
            }
        }

        if (!waypoint && !selected)
        {
            if (hostile && nsTargetHat != null)
            {
                ButtonControl_DrawIcon(nsTargetHat, arrow.Translation, color, 0.05f, 0, angle);
            }
        }
        else if (waypoint)
        {
            if (waypointArrow != null && waypointArrowBackground != null)
            {
                float size = selected ? 0.1f : 0.05f;
                ButtonControl_DrawIcon(waypointArrowBackground, arrow.Translation, dark, size, 0, 0.0f);
                ButtonControl_DrawIcon(waypointArrow, arrow.Translation, color, size, 0, 0.0f);
                if (IsMouseOn(arrow.Translation, ARROW_DEPTH, ARROW_MOUSE_SIZE))
                {
                    hoverPlace = place;
                    hoverObjectID = 0;
                }
            }
        }
        else
        {
            if (currentTargetArrow != null && currentTargetArrowOutline != null && playerArrow != null && currentTargetArrowHat != null)
            {
                if (hostile)
                {
                    ButtonControl_DrawIcon(currentTargetArrowHat, arrow.Translation, color, 0.1f, 0, angle);
                }
                if (player)
                {
                    ButtonControl_DrawIcon(playerArrowBackground, arrow.Translation, dark, 0.1f, 0, angle);
                    ButtonControl_DrawIcon(playerArrow, arrow.Translation, color, 0.1f, 0, angle);
                }
                else
                {
                    ButtonControl_DrawIcon(currentTargetArrow, arrow.Translation, dark, 0.1f, 0, angle);
                    ButtonControl_DrawIcon(currentTargetArrowOutline, arrow.Translation, color, 0.1f, 0, angle);
                }
            }
            Bars bars = new(@object);
            glWorldTransform(null, arrow * interfaceCamera.transform);
            bars.draw(arrowHullBar, arrowShieldBar, true);
            return;
        }

        if (!selected && IsMouseOn(arrow.Translation, ARROW_DEPTH, OBJECT_ARROW_MOUSE_SIZE))
        {
            hoverObjectID = place.id;
            hoverPlace = null;
        }
    }

    public virtual bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable() || Win3D_GetMouseOver() != null || @event != USER_BUTTON0)
        {
            return false;
        }
        if (HUD_IsMouseSteering() && !HUD_IsHidden())
        {
            return false;
        }
        if (KeyMap_GetState()!.down)
        {
            clickTaken = choose_click_target(true);
            return false;
        }
        if (KeyMap_GetState()!.dblclick)
        {
            return false;
        }
        if (targetID == 0 && !clickTaken)
        {
            choose_click_target(false);
        }
        clickTaken = false;
        if (targetID == 0)
        {
            return false;
        }
        HUD_TargetObject(targetID, targetSubObj);
        return true;
    }

    public bool choose_click_target(bool test)
    {
        targetSubObj = SUBOBJ_ID_NONE;
        targetID = 0;
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return false;
        }
        CObject? cobj = player.CBase_state.cobj;
        if (cobj == null || (cobj.objectClass & CObject.Class.CSHIP_OBJECT) != CObject.Class.CSHIP_OBJECT)
        {
            return false;
        }

        if (hoverObjectID != 0)
        {
            targetID = hoverObjectID;
            targetSubObj = SUBOBJ_ID_NONE;
            return true;
        }

        if (hoverPlace == waypointPlace || (hoverPlace != null && hoverPlace.waypoint))
        {
            if (test)
            {
                return false;
            }
            ContactList_ShowWaypoint(0);
            return true;
        }
        if (hoverPlace == objectivePlace || (hoverPlace != null && hoverPlace.objective))
        {
            if (test)
            {
                return false;
            }
            ContactList_ShowObjective(0);
            return true;
        }

        make_places();
        static bool isUnderMouse(TargetablePlace place)
        {
            return place.shown && MousePosition.X >= place.position.X - place.radius &&
                MousePosition.X <= place.position.X + place.radius && MousePosition.Y >= place.position.Y - place.radius &&
                MousePosition.Y <= place.position.Y + place.radius;
        }
        TargetablePlace? place = null;
        if (isUnderMouse(waypointPlace))
        {
            place = waypointPlace;
        }
        else if (isUnderMouse(objectivePlace))
        {
            place = objectivePlace;
        }
        if (place != null && (hoverIndex < 0 || hoverSize > place.radius))
        {
            if (!test)
            {
                if (place == waypointPlace)
                {
                    ContactList_ShowWaypoint(0);
                }
                else
                {
                    ContactList_ShowObjective(0);
                }
            }
            return !test;
        }

        if (hoverIndex >= 0 && list!.list[hoverIndex].get() != null)
        {
            IObjRW? @object = list.list[hoverIndex].get();
            targetID = @object!.get_id();
            targetSubObj = SUBOBJ_ID_NONE;
            CObject? picked = @object.cobject();
            if (picked != null && (picked.objectClass & CObject.Class.CSOLAR_OBJECT) == CObject.Class.CSOLAR_OBJECT)
            {
                CSolar solar = (CSolar)picked;
                if (!solar.GetParentNickname().IsEmpty())
                {
                    GameObject? parent = ObjDB_FindByID(solar.GetParentNickname().get_id(), (int)OBJDB_SOLAR);
                    if (parent != null)
                    {
                        targetID = parent.get_id();
                    }
                }
            }
        }
        else
        {
            float nearest = float.MaxValue;
            global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
            PickResult picked = Space_PickScreen(camera, (float)MousePosition.X,
                (float)MousePosition.Y, cobj, true);
            get_pick_target(picked, ref targetID, ref targetSubObj);
            if (targetID != 0)
            {
                nearest = picked.distance * picked.distance;
            }
            else
            {
                GameObject? ring = find_ring_under_mouse();
                if (ring != null)
                {
                    targetID = ring.get_id();
                    nearest = (ring.get_position() - camera!.Position).MagnitudeSquared();
                }
            }
            GameObject? hostile = find_hostile_under_mouse();
            if (hostile != null && (hostile.get_position() - camera!.Position).MagnitudeSquared() < nearest)
            {
                targetID = hostile.get_id();
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/HUD_Targetable_Objects.cpp", 2209,
                    "Used Hostile Pick Assistance!");
            }
        }
        return targetID != 0;
    }

    public void get_pick_target(PickResult pick, ref uint id, ref ushort subObj)
    {
        id = 0;
        subObj = SUBOBJ_ID_NONE;
        GameObject? player = Space_GetPlayer();
        CShip? ship = player != null ? CShip.cast(player.CBase_state.cobj) : null;
        if (ship == null)
        {
            return;
        }
        CSimple? simple = CSimple.cast(pick.@object);
        if (simple == null)
        {
            return;
        }

        float range = defaultScannerRange;
        bool outOfRange = false;
        if (scanner != null)
        {
            range = scanner.GetRadarRange();
        }
        if (range < defaultScannerRange)
        {
            Vector center = default;
            float radius = simple.get_physical_radius_r(ref center);
            float distance = (center - ship.get_position()).Magnitude();
            if (global::System.MathF.Abs(distance - radius) > range)
            {
                outOfRange = true;
            }
        }
        if (!outOfRange && (simple.type & (OBJ_ASTEROID | OBJ_NON_TARGETABLE)) == 0)
        {
            if ((simple.type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN)) != 0)
            {
                id = simple.get_id();
            }
            else
            {
                Vector center = default;
                float radius = simple.get_physical_radius_r(ref center);
                if ((center - ship.get_position()).Magnitude() / radius < PICK_RADII)
                {
                    id = simple.get_id();
                }
            }
        }

        CEqObj? eq = CEqObj.cast(pick.@object);
        if (eq == null || outOfRange)
        {
            return;
        }
        CSolar? solar = CSolar.cast(eq);
        if (solar != null && !solar.GetParentNickname().IsEmpty())
        {
            GameObject? parent = ObjDB_FindByID(solar.GetParentNickname().get_id(), (int)OBJDB_SOLAR);
            if (parent != null)
            {
                id = parent.get_id();
                return;
            }
        }
        subObj = eq.inst_to_subobj_id(pick.instance);
        if (subObj == SUBOBJ_ID_ROOT)
        {
            subObj = SUBOBJ_ID_NONE;
        }
    }

    public GameObject? find_ring_under_mouse()
    {
        GameObject? found = null;
        float nearest = 1e20f;
        for (GameObject? @object = ObjDB_First((int)OBJDB_SOLAR); @object != null; @object = @object.next)
        {
            CSimple? simple = CSimple.cast(@object.CBase_state.cobj);
            if (simple == null || (simple.type & OBJ_TRADELANE_RING) == 0)
            {
                continue;
            }
            Vector position = @object.get_center_of_mass();
            float radius = @object.CBase_state.cobj!.hierarchy_radius();
            Vector screen = default;
            float size = 0.0f;
            float distance = 0.0f;
            if (get_screen_place(position, radius, ref screen, ref size, ref distance))
            {
                size += size;
                if (MousePosition.X >= screen.X - size && MousePosition.X <= screen.X + size &&
                    MousePosition.Y >= screen.Y - size && MousePosition.Y <= screen.Y + size && distance < nearest)
                {
                    found = @object;
                    nearest = distance;
                }
            }
        }
        if (nearest < 11000.0f)
        {
            return found;
        }
        return null;
    }

    public GameObject? find_hostile_under_mouse()
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return null;
        }

        GameObject? found = null;
        float nearest = float.MaxValue;
        float halfWidth = screenWidth * 0.5f;
        float halfHeight = screenHeight * 0.5f;
        float mouseX = (MousePosition.X - halfWidth) / screenWidth;
        float mouseY = (MousePosition.Y - halfHeight) / screenHeight;
        for (int i = 0; i < list!.count; i++)
        {
            GameObject? @object = (GameObject?)list.list[i].get();
            if (@object == null)
            {
                continue;
            }
            TargetablePlace place = places[i];
            if (place.shown && (place.flags & OBJ_FIGHTER) != 0 && NeuroNet_GetAttitude(player, @object) == -1)
            {
                float dx = mouseX - (place.position.X - halfWidth) / screenWidth;
                float dy = mouseY - (place.position.Y - halfHeight) / screenHeight;
                float radius = place.radius / screenWidth;
                if (dx * dx + dy * dy < radius * radius + HOSTILE_PICK_SLACK && place.depth < nearest)
                {
                    found = @object;
                    nearest = place.depth;
                }
            }
        }
        return found;
    }

    public void gather_lead_marks()
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }
        global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
        for (GameObject? @object = ObjDB_First((int)OBJDB_DYNAMIC_ASTEROID); @object != null; @object = @object.next)
        {
            if (@object.is_vanished())
            {
                continue;
            }
            if (!PhySys.GetCollisionState(@object.CBase_state.cobj))
            {
                continue;
            }
            Vector screen = new Vector(0.0f, 0.0f, 0.0f);
            if (!((EngineCamera)camera!).vector_to_screen(ref screen, @object.get_position()))
            {
                continue;
            }
            if (!ClampToScreen(ref screen))
            {
                continue;
            }
            AddLeadMark(leadMarks, CShip.cast(player.CBase_state.cobj), @object);
        }
    }

    public void draw_lead_marks()
    {
        GameObject? player = Space_GetPlayer();
        IObjRW? target = null;
        player!.get_target(ref target);
        uint argb = ColorToARGB(colorRed);
        uint rgb = argb & 0x00FFFFFF;
        foreach (var mark in leadMarks)
        {
            IObjRW? @object = mark.@object.get();
            if (@object == null)
            {
                continue;
            }
            uint type = 0;
            @object.get_type(ref type);
            float size = 0.0f;
            if (@object == target)
            {
                size = screenWidth * LEAD_MARK_UNIT * 6.0f;
            }
            else if ((type & ((OBJ_SHIPS & ~OBJ_CAPITAL) | OBJ_GUIDED | OBJ_MINE)) != 0)
            {
                size = screenWidth * LEAD_MARK_UNIT * 2.0f;
            }
            if (size != 0.0f)
            {
                ref readonly Vector at = ref mark.screen;
                WireControls_AddScreenLine(new Vector(at.X - size, at.Y, 0.0f), new Vector(at.X + size, at.Y, 0.0f), argb, rgb,
                    2.0f);
                WireControls_AddScreenLine(new Vector(at.X, at.Y - size, 0.0f), new Vector(at.X, at.Y + size, 0.0f), argb, rgb,
                    2.0f);
            }
        }
    }

    public void update_aim()
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }
        aimAttitude = 0;
        uint targetId = 0;
        IObjRW? target = null;
        player.get_target(ref target);
        if (target != null)
        {
            targetId = target.get_id();
        }

        bool stopAt = false;
        CSimple? simple = pick.@object != null ? CSimple.cast(pick.@object) : null;
        if (simple != null && simple.get_velocity().MagnitudeSquared() < 25.0f &&
            (simple.type & (OBJ_SOLARS | OBJ_SHIPS | OBJ_LOOT)) != 0)
        {
            stopAt = true;
            GameObject? @object = ObjDB_FindByID(simple.get_id(), (int)OBJDB_ANY);
            if (@object != null)
            {
                aimAttitude = NeuroNet_GetAttitude(player, @object);
            }
        }

        global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
        LeadMark? found = null;
        float nearest = float.MaxValue;
        float range = stopAt ? pick.distance * pick.distance : float.MaxValue;
        int attitude = 0;
        float halfWidth = screenWidth * 0.5f;
        float halfHeight = screenHeight * 0.5f;
        float mouseX = (MousePosition.X - halfWidth) / screenWidth;
        float mouseY = (MousePosition.Y - halfHeight) / screenHeight;
        foreach (var mark in leadMarks)
        {
            float reach = mark.@object.get()!.get_id() == targetId ? LEAD_REACH_TARGET : LEAD_REACH;
            float dx = mouseX - (mark.screen.X - halfWidth) / screenWidth;
            float dy = mouseY - (mark.screen.Y - halfHeight) / screenHeight;
            float d = dx * dx + dy * dy;
            if (d < reach)
            {
                float distance = (mark.lead - camera!.Position).MagnitudeSquared();
                if (distance < range)
                {
                    range = distance;
                    nearest = d;
                    found = mark;
                    attitude = NeuroNet_GetAttitude(player, (GameObject?)mark.@object.get());
                }
            }
        }

        aimAtMark = found != null;
        Vector ray = default;
        if (found != null)
        {
            aimAttitude = attitude;
            if ((GetConfigOption((int)CONFIG_PLAYER) <= 0 || GetConfigOption((int)CONFIG_AUTO_AIM) != 5) &&
                nearest < LEAD_REACH_EXACT)
            {
                aim = found.lead;
                return;
            }
            camera!.ScreenToPoint(ref ray, (float)MousePosition.X, (float)MousePosition.Y);
            ray.Normalize();
            aim = ray * (found.lead - camera.Position).Magnitude() + camera.Position;
        }
        else
        {
            camera!.ScreenToPoint(ref ray, (float)MousePosition.X, (float)MousePosition.Y);
            ray.Normalize();
            float gunRange = 0.0f;
            if (!CShip.cast(player.CBase_state.cobj)!.get_farthest_active_gun_range(ref gunRange))
            {
                gunRange = 1e10f;
            }
            if (stopAt && pick.distance < gunRange)
            {
                aim = ray * pick.distance + camera.Position;
            }
            else
            {
                aim = ray * gunRange + camera.Position;
            }
        }
    }

    public void update_trailing_indicator()
    {
        trailTime += (float)Timing_GetDelta();
        if (trailTime < TRAIL_PERIOD)
        {
            return;
        }
        if (trailTime >= trailPeriod)
        {
            trailTime = 0.0f;
            trailPeriod = TRAIL_PERIOD;
            trailOff = !trailOff;
        }
        bool trailed = false;
        GameObject? player = Space_GetPlayer();
        CShip? ship = player != null ? CShip.cast(player.CBase_state.cobj) : null;
        if (ship != null)
        {
            IBehaviorManager? behavior = ship.get_behavior_interface();
            if (behavior != null && behavior.get_closest_trailing_ship() < TRAIL_DISTANCE)
            {
                trailed = true;
            }
        }
        trailingIndicator!.handle_message(WIN_HIDE, trailed && !trailOff ? 0 : 1, 0);
    }

    private static uint update_missile_alarm_incomingTorpedo;
    private static bool update_missile_alarm_incomingTorpedo_guard;

    private static uint update_missile_alarm_incomingMissile;
    private static bool update_missile_alarm_incomingMissile_guard;

    public void update_missile_alarm()
    {
        if (!update_missile_alarm_incomingTorpedo_guard)
        {
            update_missile_alarm_incomingTorpedo = CreateID("incoming_torpedo");
            update_missile_alarm_incomingTorpedo_guard = true;
        }
        if (!update_missile_alarm_incomingMissile_guard)
        {
            update_missile_alarm_incomingMissile = CreateID("incoming_missile");
            update_missile_alarm_incomingMissile_guard = true;
        }

        alarmTime += (float)Timing_GetDelta();
        if (alarmTime < ALARM_MIN_PERIOD)
        {
            return;
        }
        bool blink = false;
        if (alarmTime >= alarmPeriod)
        {
            alarmTime = 0.0f;
            alarmOn = !alarmOn;
            blink = true;
        }
        float nearest = 1.0e12f;
        bool incoming = false;
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            for (int i = 0; i < list!.count; i++)
            {
                GameObject? @object = (GameObject?)list.list[i].get();
                if (@object == null || (places[i].flags & OBJ_GUIDED) == 0)
                {
                    continue;
                }
                IObjRW? target = null;
                if (@object.get_target(ref target) != 0 || target == null || target.get_id() != player.get_id())
                {
                    continue;
                }
                float distance = (player.get_position() - @object.get_position()).MagnitudeSquared();
                if (distance < nearest)
                {
                    nearest = distance;
                    incoming = true;
                    if (!alarmSaid)
                    {
                        alarmSaid = true;
                        Archetype.Munition? munition =
                            (Archetype.Munition?)@object.CBase_state.cobj!.get_archetype();
                        if (munition != null && munition.hpType == HP_TORPEDO)
                        {
                            Messaging_Say(update_missile_alarm_incomingTorpedo, false);
                        }
                        else
                        {
                            Messaging_Say(update_missile_alarm_incomingMissile, false);
                        }
                    }
                }
            }
        }
        missileAlarm!.handle_message(WIN_HIDE, incoming && !alarmOn ? 0 : 1, 0);
        alarmSaid = incoming;
        if (!incoming)
        {
            alarmPeriod = ALARM_MIN_PERIOD;
            return;
        }
        if (blink)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_INCOMING_MISSILE);
        }
        alarmPeriod = global::System.MathF.Sqrt(nearest) * 0.001f;
        if (alarmPeriod < ALARM_MIN_PERIOD)
        {
            alarmPeriod = ALARM_MIN_PERIOD;
        }
    }

    public void update_radiation()
    {
        radiationTime += (float)Timing_GetDelta();
        if (radiationTime < RADIATION_PERIOD)
        {
            return;
        }
        radiationTime -= RADIATION_PERIOD;
        radiationOn = !radiationOn;
        radiationAlarm!.handle_message(WIN_HIDE, HUD_Warnings_InRadiation() && !radiationOn ? 0 : 1, 0);
    }

    public void update_lag_indicator()
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return;
        }
        lagTime += (float)Timing_GetDelta();
        if (lagTime < LAG_PERIOD)
        {
            return;
        }
        lagTime -= LAG_PERIOD;
        bool lag = DPClient.GetPingDelay() > 600;
        if (DPClient.GetPingDelay() > 1200)
        {
            lagOff = !lagOff;
            lagIndicator!.handle_message(STATIC_SET_COLORS, MsgArg.Of(colorRed),
                MsgArg.Of(colorRed));
        }
        else
        {
            lagOff = false;
            lagIndicator!.handle_message(STATIC_SET_COLORS, MsgArg.Of(colorYellow),
                MsgArg.Of(colorYellow));
        }
        lagIndicator.handle_message(WIN_HIDE, lag && !lagOff ? 0 : 1, 0);
    }
}

public static partial class Globals
{
    public static bool HUD_Targetable_Objects_GetText(CSimple? @object, WString text, int mode, bool withFaction)
    {
        string @out = "";
        string buffer = "";
        bool nameLine = mode == 0 || mode == 2;
        bool details = mode == 1 || mode == 2;
        uint type = @object!.type;
        uint name = Ship_GetObjectName(@object);
        @out = "";

        bool listed = false;
        Simple? simple = ObjDB_FindByID(@object.get_id(), (int)OBJDB_ANY) as Simple;
        if (simple != null && (type & OBJ_SOLARS) != 0)
        {
            listed = simple.listed;
        }

        if (((type & OBJ_MISSION_SATELLITE) != 0 || listed) && name != 0)
        {
            if (nameLine)
            {
                LoadResourceString(name, ref @out, neuroNetBufferSize);
            }
            if (mode == 2)
            {
                @out += "\n";
            }
            if (details)
            {
                AppendLocation(@object, ref @out);
            }
            text.CopyFrom(@out);
            return true;
        }

        CEqObj? eq = CEqObj.cast(@object);
        uint affiliation = 0;
        if (eq == null || Reputation.Vibe.GetAffiliation(eq.get_vibe(), ref affiliation, false) != 0 ||
            affiliation == unchecked((uint)-1))
        {
            if (name == 0)
            {
                return false;
            }
            if (eq != null && (type & OBJ_SHIPS) != 0)
            {
                if (details)
                {
                    FmtStr first = new();
                    FmtStr second = new();
                    string? player = null;
                    if (Reputation.Vibe.GetName(eq.get_vibe(), first, second, ref player) == 0 && @object.ownerPlayer != 0 && player != null)
                    {
                        text.CopyFrom(player);
                        return true;
                    }
                }
                return false;
            }
            if (nameLine)
            {
                LoadResourceString(name, ref @out, neuroNetBufferSize);
            }
            if (type == OBJ_LOOT)
            {
                if (!nameLine)
                {
                    return false;
                }
                AppendUnits(@object, ref @out);
                text.CopyFrom(@out);
                return true;
            }
            if (mode == 2)
            {
                @out += "\n";
            }
            if (details)
            {
                AppendLocation(@object, ref @out);
            }
            text.CopyFrom(@out);
            return true;
        }

        uint shortName = Reputation.get_short_name(affiliation);
        if ((type & OBJ_SHIPS) != 0)
        {
            FmtStr first = new();
            FmtStr second = new();
            string? player = null;
            if (Reputation.Vibe.GetName(eq.get_vibe(), first, second, ref player) == 0)
            {
                bool empty = first.strid == 0;
                if (nameLine && !empty)
                {
                    first.sprintf(ref @out, neuroNetBufferSize);
                }
                if (mode == 2 && !empty)
                {
                    @out += "\n";
                }
                if (details)
                {
                    if (@object.ownerPlayer != 0 && player != null)
                    {
                        @out += player;
                    }
                    else
                    {
                        if (empty && shortName != 0 && shortName != unchecked((uint)-1) && withFaction)
                        {
                            AppendFaction(ref @out, shortName);
                        }
                        second.sprintf(ref buffer, neuroNetBufferSize);
                        @out += buffer;
                    }
                }
                text.CopyFrom(@out);
                return true;
            }
        }

        if (eq.is_base() && shortName != 0)
        {
            if (nameLine)
            {
                LoadResourceString(shortName, ref @out, neuroNetBufferSize);
                LoadResourceString(IDS_BASE_SUFFIX, ref buffer, neuroNetBufferSize);
                @out += buffer;
            }
            if (mode == 2)
            {
                @out += "\n";
            }
            if (details)
            {
                LoadResourceString(name, ref buffer, neuroNetBufferSize);
                @out += buffer;
            }
            text.CopyFrom(@out);
            return true;
        }

        uint typeName = TypeName(type);
        uint ids = typeName != 0 ? typeName : name;
        if (nameLine)
        {
            uint baseName = shortName;
            if ((type & OBJ_DOCKING_RING) != 0 && eq.get_dock_target() != 0)
            {
                baseName = DockBaseName(eq.get_dock_target(), baseName);
            }
            LoadResourceString(baseName, ref @out, neuroNetBufferSize);
            LoadResourceString(ids, ref buffer, neuroNetBufferSize);
            @out += " ";
            @out += buffer;
        }
        if (type == OBJ_LOOT)
        {
            if (!nameLine)
            {
                return false;
            }
            AppendUnits(@object, ref @out);
            text.CopyFrom(@out);
            return true;
        }
        if (mode == 2)
        {
            @out += "\n";
        }
        if (details)
        {
            if ((type & OBJ_TRADELANE_RING) != 0 && GetLaneName(@object, ref buffer, neuroNetBufferSize))
            {
                @out += buffer;
                text.CopyFrom(@out);
                return true;
            }
            if ((type & (OBJ_TRADELANE_RING | OBJ_JUMP_GATE | OBJ_JUMP_HOLE)) != 0)
            {
                LoadResourceString(name, ref buffer, neuroNetBufferSize);
                @out += buffer;
                text.CopyFrom(@out);
                return true;
            }
            AppendLocation(@object, ref @out);
        }
        text.CopyFrom(@out);
        return true;
    }

    public static bool HUD_IsShownFaction(uint shortName)
    {
        const uint HIDDEN_SHORT_NAME_1 = 0x30386;
        const uint HIDDEN_SHORT_NAME_2 = 0x303B8;
        return shortName != 0 && shortName != unchecked((uint)-1) && shortName != HIDDEN_SHORT_NAME_1 &&
            shortName != HIDDEN_SHORT_NAME_2;
    }

    public static void HUD_Targetable_Objects_HideIndicators()
    {
        if (targetableObjects != null && Letterbox_IsOn())
        {
            targetableObjects.hide_indicators();
        }
    }
}

internal static partial class HUD_Targetable_Objects_cpp
{
    internal const uint IDS_OBJECTIVE_LABEL = 0x443;
    internal const uint IDS_RANGE_TEXT = 0x453;
    internal const uint IDS_MISSILE_ALERT = 0x4D0;
    internal const uint IDS_TRAIL_ALERT = 0x616;
    internal const uint IDS_RADIATION_ALERT = 0x617;
    internal const uint IDS_SYSTEM_SEPARATOR = 0x561;
    internal const uint IDS_BASE_SUFFIX = 0x562;
    internal const float MARK_MIN_SIZE = 10.0f;
    internal const float MARK_MAX_SIZE = 100.0f;
    internal const float PICK_RADII = 45.0f;
    internal const float LABEL_WIDTH = 0.171f;
    internal const float ARROW_DEPTH = -1.3f;
    internal const float EDGE_ARROW_REACH = 0.945f;
    internal const float OBJECT_ARROW_REACH_X = 0.89f;
    internal const float OBJECT_ARROW_REACH_Y = 0.855f;
    internal const float ARROW_MOUSE_SIZE = 0.02733f;
    internal const float OBJECT_ARROW_MOUSE_SIZE = 0.03f;
    internal const float ZOOM_TIME = 0.3f;
    internal const float ALARM_MIN_PERIOD = 0.1f;
    internal const float TRAIL_PERIOD = 0.5f;
    internal const float TRAIL_DISTANCE = 500.0f;
    internal const float RADIATION_PERIOD = 0.7f;
    internal const float LAG_PERIOD = 1.0f;
    internal const float LEAD_MARK_UNIT = (float)(1.0f / 640.0f);
    internal const float LEAD_REACH_TARGET = 0.003f;
    internal const float LEAD_REACH = 0.002f;
    internal const float LEAD_REACH_EXACT = 0.001f;
    internal const float HOSTILE_PICK_SLACK = 0.003f;
    internal static readonly RGBA ARROW_BACK_COLOR = new(0x0C, 0x3E, 0x7A, 0xFF);
    internal static uint hoverObjectID = 0;
    internal static TargetablePlace? hoverPlace;
    internal static uint lastDockTarget = 0;
    internal static uint lastDockName = 0;

    internal static bool ClampToScreen(ref Vector screen)
    {
        float right = (float)(screenWidth - 1);
        float bottom = (float)(screenHeight - 1);
        bool clamped = false;
        if (screen.X < 0.0f)
        {
            screen.X = 0.0f;
            clamped = true;
        }
        else if (screen.X > right)
        {
            screen.X = right;
            clamped = true;
        }
        if (screen.Y < 0.0f)
        {
            screen.Y = 0.0f;
            clamped = true;
        }
        else if (screen.Y > bottom)
        {
            screen.Y = bottom;
            clamped = true;
        }
        return !clamped;
    }

    internal static readonly (uint mask, uint ids)[] TypeName_names =
    {
        (OBJ_MOON, 0x563),
        (OBJ_PLANET, 0x44B),
        (OBJ_SUN, 0x564),
        (OBJ_BLACKHOLE, 0x565),
        (OBJ_SATELLITE | OBJ_MISSION_SATELLITE, 0x566),
        (OBJ_DOCKING_RING, 0x567),
        (OBJ_JUMP_GATE, 0x568),
        (OBJ_TRADELANE_RING, 0x4FA),
        (OBJ_STATION, 0x44C),
        (OBJ_WAYPOINT, IDS_WAYPOINT),
        (OBJ_AIRLOCK_GATE, 0x56A),
        (OBJ_JUMP_HOLE, 0x56B),
        (OBJ_WEAPONS_PLATFORM, 0x56C),
        (OBJ_DESTROYABLE_DEPOT, 0x56D),
    };

    internal static uint TypeName(uint type)
    {
        foreach (var name in TypeName_names)
        {
            if ((type & name.mask) != 0)
            {
                return name.ids;
            }
        }
        return 0;
    }

    internal static void AppendFaction(ref string text, uint shortName)
    {
        string faction = "";
        if (LoadResourceString(shortName, ref faction, 128) == 0)
        {
            faction = "";
        }
        if (faction.Length > 1 || CRuntime.CharAt(faction, 0) != ' ')
        {
            text += faction;
            text += " - ";
        }
    }

    internal static void AppendUnits(CSimple? @object, ref string text)
    {
        CLoot? loot = CLoot.cast(@object);
        if (loot != null && loot.units > 1)
        {
            string units = Text.Fit(CFormat.Sprintf(" (%d)", (int)loot.units), 127);
            text += units;
        }
    }

    internal static void AppendLocation(CSimple? @object, ref string text)
    {
        string buffer = "";
        Universe.ISystem? system = Universe.get_system(Player_GetSystem());
        if (system != null)
        {
            LoadResourceString(system.get_name(), ref buffer, neuroNetBufferSize);
            text += buffer;
            LoadResourceString(IDS_SYSTEM_SEPARATOR, ref buffer, neuroNetBufferSize);
            text += buffer;
        }
        NavMap_GetGridSquare(@object!.get_position(), ref buffer, neuroNetBufferSize);
        text += buffer;
    }

    internal static uint DockBaseName(uint target, uint name)
    {
        if (target == lastDockTarget)
        {
            return lastDockName;
        }
        for (GameObject? other = ObjDB_First((int)OBJDB_SOLAR); other != null; other = other.next)
        {
            uint @base = 0;
            other.get_base(ref @base);
            if (@base == target)
            {
                CSimple? solar = CSimple.cast(other.CBase_state.cobj);
                if (solar != null)
                {
                    name = Ship_GetObjectName(solar);
                    lastDockTarget = target;
                    lastDockName = name;
                }
                break;
            }
        }
        return name;
    }

    internal static bool GetLaneEndName(CSolar? ring, bool next, ref uint name)
    {
        for (;;)
        {
            uint id = next ? ring!.get_next_trade_ring() : ring!.get_prev_trade_ring();
            if (id == 0)
            {
                break;
            }
            GameObject? @object = ObjDB_FindByID(id, (int)OBJDB_ANY);
            ring = @object != null ? CSolar.cast(@object.CBase_state.cobj) : null;
            if (ring == null)
            {
                return false;
            }
        }
        name = ring.get_tradelane_space_name();
        return true;
    }

    internal static bool GetLaneName(CSimple? @object, ref string name, int size)
    {
        CSolar? solar = CSolar.cast(@object);
        GameObject? player = Space_GetPlayer();
        if (player == null || solar == null)
        {
            return false;
        }

        Vector forward = @object!.get_orientation() * new Vector(0.0f, 0.0f, -1.0f);
        forward.Normalize();
        ref readonly Vector center = ref @object.get_position();
        float offset = -(forward.X * center.X + forward.Y * center.Y + forward.Z * center.Z);
        ref readonly Vector position = ref player.get_position();
        bool ahead = position.X * forward.X + position.Y * forward.Y + position.Z * forward.Z + offset > 0.0f;

        uint from = 0;
        if (!GetLaneEndName(solar, false, ref from))
        {
            return false;
        }
        uint to = 0;
        if (!GetLaneEndName(solar, true, ref to))
        {
            return false;
        }
        if (from == 0 || to == 0)
        {
            return false;
        }
        if (ahead)
        {
            uint swap = from;
            from = to;
            to = swap;
        }

        string buffer = "";
        LoadResourceString(from, ref buffer, 255);
        int length = buffer.Length + 2;
        if (length >= size)
        {
            return false;
        }
        name = buffer;
        name += "->";
        LoadResourceString(to, ref buffer, 255);
        if (buffer.Length + length >= size)
        {
            return false;
        }
        name += buffer;
        return true;
    }

    internal static float SurfaceDistance(CSimple? @object, GameObject? player)
    {
        Vector center = default;
        float radius = @object!.get_physical_radius_r(ref center);
        return global::System.MathF.Abs((center - player!.get_position()).Magnitude() - radius);
    }

    internal static CSimple? ParentOf(CSimple? @object)
    {
        CSolar? solar = CSolar.cast(@object);
        if (solar != null && !solar.GetParentNickname().IsEmpty())
        {
            GameObject? parent = ObjDB_FindByID(solar.GetParentNickname().get_id(), (int)OBJDB_SOLAR);
            if (parent != null)
            {
                return CSolar.cast(parent.CBase_state.cobj);
            }
        }
        return @object;
    }

    internal static void SetUpLabel(TextBlock block, IFont? font, float width, string? text)
    {
        block.set_font(font);
        block.set_size(width, -1.0f);
        block.set_text(text);
    }

    internal static void DrawLabel(TextControl? control, TextBlock? block, in Vector position)
    {
        TextBlock? old = control!.get_block();
        control.set_block(block);
        control.handle_message(WIN_SET_POSITION, MsgArg.Of(position), 0);
        control.draw();
        control.set_block(old);
    }

    internal static RGBA MarkColor(IObjRW? @object)
    {
        RGBA color = colorLightBlue;
        uint type = 0;
        if (@object!.get_type(ref type) == 0)
        {
            if ((type & OBJ_WAYPOINT) != 0)
            {
                color = waypointColor;
            }
            else if ((type & OBJ_LOOT) != 0)
            {
                color = colorWhite;
            }
            else if ((type & (OBJ_GUIDED | OBJ_MINE)) != 0)
            {
                color = colorRed;
            }
            else
            {
                GameObject? player = Space_GetPlayer();
                if (player != null && player.kind == (int)OBJDB_SHIP)
                {
                    color = NeuroNet_GetObjectColor(player, (GameObject?)@object);
                }
            }
        }
        return color;
    }

    public partial class Bars
    {
        public Bars(IObjRW? @object)
        {
            hull = false;
            shield = false;
            health = 0.0f;
            shieldRatio = 0.0f;
            CSimple? simple = CSimple.cast(@object!.cobject());
            if (simple == null)
            {
                return;
            }
            CSolar? solar = CSolar.cast(simple);
            hull = (solar == null || solar.solararch() == null || solar.solararch()!.destructible) &&
                (simple.type & (OBJ_MOON | OBJ_PLANET)) == 0;
            health = simple.get_relative_health();
            CEqObj? eq = CEqObj.cast(simple);
            if (eq != null)
            {
                float capacity = 0.0f;
                float strength = 0.0f;
                HUD_GetShieldPoints(eq, ref capacity, ref strength, ref shield);
                if (capacity > 0.0f)
                {
                    shieldRatio = strength / capacity;
                }
            }
        }

        public void draw(global::System.ReadOnlySpan<float> hullBar, global::System.ReadOnlySpan<float> shieldBar, bool flat)
        {
            void vertex(float x, float y)
            {
                if (flat)
                {
                    glVertex3f(x, 0.0f, y);
                }
                else
                {
                    glVertex3f(x, y, 0.0f);
                }
            }
            void quad(global::System.ReadOnlySpan<float> bar, float share)
            {
                vertex(bar[0], bar[1]);
                vertex(bar[0] + share * bar[2], bar[1]);
                vertex(bar[0] + share * bar[2], bar[3]);
                vertex(bar[0], bar[3]);
            }

            glBegin(GL_QUADS);
            glColor4ub(0, 0, 0, 0xFF);
            if (hull)
            {
                quad(hullBar, 1.0f);
            }
            if (shield)
            {
                quad(shieldBar, 1.0f);
            }
            if (hull && health > 0.0f)
            {
                glColor4ub(colorRed.r, colorRed.g, colorRed.b, 0xFF);
                quad(hullBar, health);
            }
            if (shield && shieldRatio > 0.0f)
            {
                glColor4ub(colorBlue.r, colorBlue.g, colorBlue.b, 0xFF);
                quad(shieldBar, shieldRatio);
            }
            glEnd();
            if (hull)
            {
                glBegin(GL_LINE_LOOP);
                glColor4ub((byte)(colorRed.r * 3 / 4), (byte)(colorRed.g * 3 / 4), (byte)(colorRed.b * 3 / 4), 0xFF);
                quad(hullBar, 1.0f);
                glEnd();
            }
            if (shield)
            {
                glBegin(GL_LINE_LOOP);
                glColor4ub((byte)(colorBlue.r * 3 / 4), (byte)(colorBlue.g * 3 / 4), (byte)(colorBlue.b * 3 / 4), 0xFF);
                quad(shieldBar, 1.0f);
                glEnd();
            }
        }

        public bool hull;
        public bool shield;
        public float health;
        public float shieldRatio;
    }

    internal static void DrawChevron(in Vector position, float x, float half, float inward, float rise, uint argb, uint rgb)
    {
        Vector top = position + new Vector(x, half, 0.0f);
        Vector bottom = position + new Vector(x, -half, 0.0f);
        WireControls_AddScreenLine(bottom, top, argb, rgb, 2.0f);
        WireControls_AddScreenLine(bottom, bottom + new Vector(inward, rise, 0.0f), argb, rgb, 2.0f);
        WireControls_AddScreenLine(top, top + new Vector(inward, -rise, 0.0f), argb, rgb, 2.0f);
    }

    internal static Vector EdgePoint(in Vector local, float depth, float reachX, float reachY)
    {
        Vector edge = default;
        if (global::System.MathF.Abs(local.X) > global::System.MathF.Abs(local.Y) * interfaceCamera.aspect)
        {
            float x = global::System.MathF.Tan(interfaceCamera.fovx * (MathConstants.Pi / 180.0f)) * -depth * reachX;
            edge.X = local.X > 0.0f ? x : -x;
            edge.Y = local.Y / local.X * edge.X;
        }
        else
        {
            float y = global::System.MathF.Tan(interfaceCamera.fovy * (MathConstants.Pi / 180.0f)) * -depth * reachY;
            edge.Y = local.Y > 0.0f ? y : -y;
            edge.X = edge.Y / (local.Y / local.X);
        }
        edge.Z = depth;
        return edge;
    }

    internal static bool IsMouseOn(in Vector position, float depth, float size)
    {
        Vector screen = default;
        if (!interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, position))
        {
            return false;
        }
        Vector mouse = new Vector((float)MousePosition.X, (float)MousePosition.Y, screen.Z);
        return (screen - mouse).Magnitude() <= -size / depth * interfaceCamera.hpc;
    }

    internal static ref readonly Transform CameraTransform(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        return ref ((EngineCamera)camera!).transform;
    }

    internal static void AddLeadMark(StdList<LeadMark> marks, CShip? ship, IObjRW? @object)
    {
        Vector lead = default;
        Vector screen = default;
        if (ship!.get_tgt_lead_fire_pos(@object, ref lead) &&
            ((EngineCamera)GetCurrentCamera()!).vector_to_screen(ref screen, lead))
        {
            marks.emplace_back(new LeadMark(@object, lead, screen));
        }
    }

    internal static HUDFACTORY<HUD_Targetable_Objects> factory;
}
