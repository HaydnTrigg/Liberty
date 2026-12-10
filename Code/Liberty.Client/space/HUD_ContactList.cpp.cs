
namespace Liberty.Client;
using static Liberty.Client.HUD_ContactList_cpp;

public partial class ContactEntry
{
    public bool CompareTo(ContactEntry other)
    {
        return distance < other.distance;
    }

    public int kind;
    public Watcher<IObjRW> @object = new();
    public float distance;
    public uint id;
    public int index;
    public bool watched;

    protected virtual void Destruct()
    {
        @object.Delete();
    }

    public void Delete() => Destruct();
}

public partial class HUD_ContactList : WinControl, HUDItem, Event.Handler
{
    public ButtonIcon?[] icons = new ButtonIcon?[16];
    public ButtonIcon? chatIcon;
    public ButtonControl?[] iconButtons = new ButtonControl?[8];
    public TextControl?[] rangeTexts = new TextControl?[8];
    public TextControl?[] nameTexts = new TextControl?[8];
    public UIScroll? scroll;
    public StdList<ContactEntry> entries = new();
    public int firstRow;
    public float refreshTime;
    public ButtonControl? importantButton;
    public ButtonControl? shipsButton;
    public ButtonControl? solarButton;
    public ButtonControl? lootButton;
    public ButtonControl? allButton;
    public int filter;
    public bool changed;
    public CEScanner? scanner;
    public int targetMode;
    public TextControl? formationTitle;
    public IFont? smallFont;
    public IFont? playerNameFont;
    public TextBlock?[] savedBlocks = new TextBlock?[8];
    public float blinkTime;

    public HUDItem_State HUDItem_state { get; } = new();

    protected override void Destruct()
    {
        foreach (ContactEntry entry in entries)
        {
            entry.Delete();
        }
        Event.Handler.Destruct(this);
        base.Destruct();
        HUDItem_state.Delete();
    }
}

public partial class ContactEntry
{
    public ContactEntry(int kind, IObjRW? @object, float distance, uint id, int index)
    {
        this.kind = kind;
        this.@object.set(@object);
        this.distance = distance;
        this.id = id;
        this.index = index;
        watched = false;
        if (this.@object.get() != null)
        {
            IObjRW own = this.@object.get()!;
            this.id = own.get_id();
            if (listTargetID == this.id)
                listTargetFound = true;
            if (own != Space_GetPlayer())
            {
                Vector center = default;
                float radius = own.cobject()!.get_physical_radius_r(ref center);
                this.distance = (center - listPosition).Magnitude() - radius;
            }
        }
        else if (kind == CONTACT_WAYPOINT)
        {
            if (index < Player_GetWaypointCount())
            {
                PlayerWaypoint waypoint = Player_GetWaypoint(index)!;
                this.distance = (waypoint.pos - listPosition).Magnitude();
                if (waypoint.@object != 0)
                {
                    GameObject? target = ObjDB_FindByID(waypoint.@object, (int)OBJDB_ANY);
                    if (target != null)
                    {
                        Vector center = default;
                        float radius = target.CBase_state.cobj!.get_physical_radius_r(ref center);
                        this.distance = (float)FloatToInt(this.distance) - radius;
                    }
                }
            }
            else
                this.distance = 0.0f;
            if (!listTargetFound && EntryIs(this, listTargetID, true))
                listTargetFound = true;
        }
        else if (kind == CONTACT_OBJECTIVE)
        {
            if (!listTargetFound && EntryIs(this, listTargetID, true))
                listTargetFound = true;
            if (index < Player_GetObjectiveCount())
            {
                MissionObjective objective = Player_GetObjective(index)!;
                Vector position = default;
                uint system = 0;
                if (objective.get_location(ref position, ref system) &&
                    system == Universe.get_system(Player_GetSystem())!.get_id())
                {
                    this.distance = (position - listPosition).Magnitude();
                    GameObject? target = objective.get_object();
                    if (target != null)
                    {
                        Vector center = default;
                        float radius = target.CBase_state.cobj!.get_physical_radius_r(ref center);
                        this.distance = (float)FloatToInt(this.distance) - radius;
                    }
                }
                else
                    this.distance = 0.0f;
            }
            else
                this.distance = 0.0f;
        }
        if (this.distance < 0.0f)
            this.distance = 0.0f;
    }
}

public partial class HUD_ContactList
{
    public HUD_ContactList(INI_Reader ini)
    {
        HUDItem_state.name = "ContactList";
        setup(null, 0);
        name = "HUD_ContactList";
        type = "HUD_ContactList";
        firstRow = 0;
        refreshTime = REFRESH_TIME;
        filter = FILTER_IMPORTANT;
        changed = false;
        targetMode = -1;
        scanner = null;
        GameObject? player = Space_GetPlayer();
        if (player != null)
            scanner = (CEScanner?)CShip.cast(player)!.equipManager.FindFirst(CEquip.SCANNER_TYPE);
        smallFont = Font.FindFont("HudSmall");
        playerNameFont = Font.FindFont("PlayerName");
        blinkTime = 0.0f;
        contactListObjectivesChanged = false;
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        foreach (string? model in CONTACT_MODELS)
            modelCache.load(model, null);

        formationTitle = create_text("FormationTitle", "PageHeader", new Vector(-0.189f, 0.043f, 0.0f), null, 0.269f,
            0.015f, 1.7f, 1549, 1, 0, true);
        formationTitle!.hide();

        for (int i = 0; i < ROW_COUNT; i++)
        {
            float y = 0.016f - (i + 1) * ROW_HEIGHT;
            string name = CFormat.Sprintf("ContactListRangeText%d", i);
            rangeTexts[i] = create_text(name, "HudSmall", new Vector(-0.126f, 0.0075f + y, 0.0f), null, 0.043f, 0.015f,
                NAME_SCALE, 0, 1, 0, false);
            rangeTexts[i]!.handle_message(TEXT_SET_CLICKABLE, 1, 0);
            name = CFormat.Sprintf("ContactListNameText%d", i);
            Vector position = new Vector(-0.107f, 0.015f + y, 0.0f);
            nameTexts[i] = create_text(name, "HudSmall", position, null, NAME_SIZE, ROW_HEIGHT, NAME_SCALE, 0, 0, 0,
                true);
            nameTexts[i]!.homePosition = position;
            nameTexts[i]!.handle_message(TEXT_SET_CLICKABLE, 1, 0);
            nameTexts[i]!.set_max_lines(1);
        }
        for (int i = 0; i < ROW_COUNT; i++)
        {
            string name = CFormat.Sprintf("ContactListIcon%d", i);
            iconButtons[i] = create_button_control(name, "Interface\\hud\\HUD_contactwaypoint.3db", null,
                "ui_select_item", null, new Vector(-0.17f, 0.019f - (i + 1) * ROW_HEIGHT, 0.0f), null,
                new Vector(0.006f, 0.006f, 0.0f), false, true, false, false, 1, 0, 0);
        }

        Vector buttonSize = new Vector(0.014f, 0.014f, 0.0f);
        importantButton = create_button_control("ImportantFilterButton", "interface\\HUD\\HUD_contactimportant.3db",
            null, "ui_filter_select", null, new Vector(-0.128f, 0.024f, 0.0f), null, buttonSize, false, true,
            false, false, 1571, 0, 0);
        shipsButton = create_button_control("ShipsFilterButton", "interface\\HUD\\HUD_contactship.3db", null,
            "ui_filter_select", null, new Vector(-0.094f, 0.024f, 0.0f), null, buttonSize, false, true, false, false,
            1276, 0, 0);
        solarButton = create_button_control("SolarFilterButton", "interface\\HUD\\HUD_contactstation.3db", null,
            "ui_filter_select", null, new Vector(-0.06f, 0.024f, 0.0f), null, buttonSize, false, true, false, false,
            1277, 0, 0);
        lootButton = create_button_control("LootFilterButton", "interface\\HUD\\HUD_contactloot.3db", null,
            "ui_filter_select", null, new Vector(-0.026f, 0.024f, 0.0f), null, buttonSize, false, true, false, false,
            1312, 0, 0);
        allButton = create_button_control("AllFilterButton", "interface\\HUD\\HUD_contactall.3db", null,
            "ui_filter_select", null, new Vector(0.008f, 0.024f, 0.0f), null, buttonSize, false, true, false, false,
            1572, 0, 0);
        allButton!.handle_message(WIN_HIDE, global::Liberty.Game.Common.Globals.SinglePlayer(), 0);

        scroll = create_scroll("ContactListScroll", new Vector(-0.267f, -0.234f, -1.0f), 0.016f, 0.118f, 0, 5, 8, false);

        set_offset(new Vector(-0.323f, -0.241f, -1.0f));
        move_to(transform.Translation);
        set_hidden(true);

        ((Event.Handler)this).add(USER_NEXT_TARGET);
        ((Event.Handler)this).add(USER_PREV_TARGET);

        for (int i = 0; i < CONTACT_KINDS; i++)
            icons[i] = ButtonControl_FindIcon(CONTACT_MODELS[i]!);
        chatIcon = ButtonControl_FindIcon(CHAT_MODEL!);

        return base.setup(parent, param);
    }

    public partial class handle_message_FilterButton
    {
        public ButtonControl? button;
        public int filter;
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_CLICKED:
            {
                if (NeuroNet_IsUnavailable())
                    break;
                handle_message_FilterButton[] filters = new handle_message_FilterButton[]
                {
                    new() { button = importantButton, filter = FILTER_IMPORTANT },
                    new() { button = shipsButton, filter = FILTER_SHIPS },
                    new() { button = solarButton, filter = FILTER_SOLARS },
                    new() { button = allButton, filter = FILTER_ALL },
                    new() { button = lootButton, filter = FILTER_LOOT }
                };
                foreach (handle_message_FilterButton entry in filters)
                {
                    if (arg1 == MsgArg.Of(entry.button))
                    {
                        filter = entry.filter;
                        changed = true;
                        return 1;
                    }
                }
                for (int i = 0; i < ROW_COUNT; i++)
                {
                    if (arg1 == MsgArg.Of(iconButtons[i]) ||
                        arg1 == MsgArg.Of(rangeTexts[i]) ||
                        arg1 == MsgArg.Of(nameTexts[i]))
                    {
                        choose_entry(firstRow + i);
                        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
                        return 1;
                    }
                }
                break;
            }

            case WIN_DOUBLE_CLICKED:
                for (int i = 0; i < ROW_COUNT; i++)
                {
                    if (arg1 == MsgArg.Of(iconButtons[i]) ||
                        arg1 == MsgArg.Of(rangeTexts[i]) ||
                        arg1 == MsgArg.Of(nameTexts[i]))
                    {
                        choose_entry(firstRow + i);
                        hudTarget!.set_mode(TARGET_MODE_TARGET);
                        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
                        return 1;
                    }
                }
                break;

            case SCROLL_CHANGED:
                if (!NeuroNet_IsUnavailable() && arg1 == MsgArg.Of(scroll))
                    firstRow = arg2.AsInt();
                break;
        }
        return 0;
    }

    public ContactEntry? get_entry(int index)
    {
        foreach (ContactEntry entry in entries)
        {
            if (index-- == 0)
                return entry;
        }
        return null;
    }

    public void choose_entry(int index)
    {
        int count = entries.size();
        if (count <= 0 || index >= count)
            return;
        ContactEntry? chosen = get_entry(index);
        if (chosen == null)
            return;
        if (chosen.kind == CONTACT_WAYPOINT)
            ContactList_ShowWaypoint(chosen.index);
        else if (chosen.kind == CONTACT_OBJECTIVE)
            ContactList_ShowObjective(chosen.index);
        else
        {
            GameObject? player = Space_GetPlayer();
            if (player != null && chosen.id == player.get_id())
                return;
            HUD_TargetObject(chosen.id, SUBOBJ_ID_NONE);
        }
    }

    public virtual void render(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        int mode = hudTarget!.get_mode(false);
        if (mode != TARGET_MODE_CONTACT_LIST && mode != TARGET_MODE_FORMATION)
        {
            targetMode = -1;
            hide();
            return;
        }
        show();
        if (mode == targetMode)
            return;

        targetMode = mode;
        changed = true;
        if (mode == TARGET_MODE_FORMATION)
        {
            importantButton!.hide();
            shipsButton!.hide();
            solarButton!.hide();
            allButton!.hide();
            lootButton!.hide();
            formationTitle!.show();
        }
        else
        {
            importantButton!.show();
            shipsButton!.show();
            solarButton!.show();
            lootButton!.show();
            allButton!.show();
            formationTitle!.hide();
        }
    }

    public void add_ship(CSimple? simple, IObjRW? @object)
    {
        uint type = simple!.type;
        if (@object == null)
            return;
        CShip ship = (CShip)simple;
        if (ship.is_player())
        {
            if (ship.groupID != 0)
            {
                GameObject? own = Space_GetPlayer();
                if (own != null && CShip.cast(own)!.groupID == ship.groupID)
                {
                    entries.push_back(new ContactEntry(CONTACT_GROUP_PLAYER, @object, 0.0f, 0, 0));
                    return;
                }
            }
            entries.push_back(new ContactEntry(CONTACT_PLAYER, @object, 0.0f, 0, 0));
        }
        else if ((type & (OBJ_FREIGHTER | OBJ_MINING)) != 0)
            entries.push_back(new ContactEntry(CONTACT_FREIGHTER, @object, 0.0f, 0, 0));
        else if (IsNomad(simple))
            entries.push_back(new ContactEntry(CONTACT_NOMAD, @object, 0.0f, 0, 0));
        else if ((type & OBJ_TRANSPORT) != 0)
            entries.push_back(new ContactEntry(CONTACT_TRANSPORT, @object, 0.0f, 0, 0));
        else if ((type & OBJ_CAPITAL) != 0)
            entries.push_back(new ContactEntry(CONTACT_BATTLESHIP, @object, 0.0f, 0, 0));
        else
            entries.push_back(new ContactEntry(CONTACT_SHIP, @object, 0.0f, 0, 0));
    }

    public void add_solar(GameObject? @object, CSimple? simple, bool limited, float maxRange)
    {
        ref readonly Vector position = ref listPosition;

        if (limited)
        {
            Vector center = default;
            float radius = @object!.CBase_state.cobj!.get_physical_radius_r(ref center);
            if (global::System.MathF.Abs((center - position).Magnitude() - radius) > maxRange)
                return;
        }

        bool hostile = (int)@object!.get_attitude() == ATTITUDE_HOSTILE;
        bool close = hostile && filter == FILTER_IMPORTANT &&
            (simple!.get_position() - position).MagnitudeSquared() < NEAR_RANGE_SQUARED;

        bool solars = filter == FILTER_SOLARS || filter == FILTER_ALL || close;
        uint type = simple!.get_type();
        if ((type & LISTED_SOLARS) != 0)
        {
            if (HUD_IsUnvisitedSolar(simple))
                return;
            if ((type & OBJ_TRADELANE_RING) != 0)
            {
                if (!((simple.get_position() - position).MagnitudeSquared() < NEAR_RANGE_SQUARED))
                    return;
                if (solars)
                    entries.push_back(new ContactEntry(CONTACT_TRADE_LANE, @object, 0.0f, 0, 0));
            }
            else if ((type & (OBJ_MOON | OBJ_PLANET)) != 0)
            {
                if (solars)
                    entries.push_back(new ContactEntry(CONTACT_PLANET, @object, 0.0f, 0, 0));
            }
            else if ((type & OBJ_CAPITAL) == 0)
            {
                if ((type & OBJ_GATES) != 0)
                {
                    if (solars)
                        entries.push_back(new ContactEntry(CONTACT_JUMP_GATE, @object, 0.0f, 0, 0));
                }
                else if (solars)
                    entries.push_back(new ContactEntry(CONTACT_STATION, @object, 0.0f, 0, 0));
            }
        }
        else
        {
            if (!((simple.get_position() - position).MagnitudeSquared() < NEAR_RANGE_SQUARED))
                return;
            if (IsNomad(simple) && filter != FILTER_LOOT)
            {
                if (hostile || filter == FILTER_SOLARS || filter == FILTER_ALL)
                    entries.push_back(new ContactEntry(CONTACT_NOMAD, @object, 0.0f, 0, 0));
            }
            else if ((type & PLATFORM_TYPES) != 0)
            {
                if (HUD_IsUnvisitedSolar(simple))
                    return;
                if (solars)
                    entries.push_back(new ContactEntry(CONTACT_WEAPONS_PLATFORM, @object, 0.0f, 0, 0));
            }
            else if ((type & OBJ_DESTROYABLE_DEPOT) != 0)
            {
                if (HUD_IsUnvisitedSolar(simple))
                    return;
                if (filter == FILTER_LOOT || filter == FILTER_ALL || close)
                    entries.push_back(new ContactEntry(CONTACT_DEPOT, @object, 0.0f, 0, 0));
            }
        }
    }

    public void build()
    {
        if (Timing_IsGameSuspended())
            return;
        foreach (ContactEntry old in entries)
        {
            old.Delete();
        }
        entries.clear();
        GameObject? player = Space_GetPlayer();
        if (player == null)
            return;
        CShip? ship = CShip.cast(player);
        if (ship == null)
            return;
        Vector position = player.get_position();
        listPosition = position;
        listTargetID = 0;
        listTargetFound = false;

        uint objectiveID = 0;
        if (filter == FILTER_IMPORTANT || filter == FILTER_ALL)
        {
            IObjRW? target = ship.get_target();
            if (target != null)
                listTargetID = CSimple.cast(target.cobject())!.get_id();
            if (Player_GetObjectiveCount() > 0)
            {
                MissionObjective? objective = Player_GetObjective(0);
                if (objective != null)
                {
                    GameObject? @object = objective.get_object();
                    if (@object != null)
                        objectiveID = @object.get_id();
                }
            }
        }

        float range = defaultScannerRange;
        if (scanner != null)
            range = scanner.GetRadarRange();
        bool limited = false;
        float maxRange = 1e30f;
        if (range < defaultScannerRange)
        {
            maxRange = range;
            limited = true;
        }
        float rangeSquared = range * range;

        if (hudTarget!.get_mode(false) == TARGET_MODE_FORMATION)
        {
            if (global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                IObjRW? leader = ship.formationLeader.get();
                CShip? leaderShip = leader != null ? CShip.cast(leader.cobject()) : null;
                if (leaderShip != null)
                {
                    add_ship(leaderShip, ObjDB_FindByID(leader!.get_id(), (int)OBJDB_SHIP));
                    int count = leaderShip.formationFollowers.size();
                    for (int i = 0; i < count; i++)
                    {
                        IObjRW? follower = leaderShip.formationFollowers[i].get();
                        if (follower == null)
                            continue;
                        GameObject? @object = ObjDB_FindByID(follower.get_id(), (int)OBJDB_SHIP);
                        if (@object == null)
                            continue;
                        CShip? followerShip = CShip.cast(@object);
                        if (followerShip != null)
                            add_ship(followerShip, @object);
                    }
                }
            }
            else
            {
                int count = Player_GetFormationCount();
                if (ship.formationLeader.get() != null ||
                    (count != 0 && Player_GetFormationShip(0) == ship.get_id()))
                {
                    for (int i = 0; i < count; i++)
                    {
                        uint id = Player_GetFormationShip(i);
                        if (id == 0)
                            continue;
                        GameObject? @object = ObjDB_FindByID(id, (int)OBJDB_SHIP);
                        if (@object == null)
                            continue;
                        CShip? member = CShip.cast(@object);
                        if (member != null)
                            add_ship(member, @object);
                    }
                }
            }
        }
        else
        {
            if (filter == FILTER_IMPORTANT || filter == FILTER_SHIPS || filter == FILTER_ALL)
            {
                for (GameObject? @object = ObjDB_First((int)OBJDB_SHIP); @object != null; @object = @object.next)
                {
                    CShip? other = CShip.cast(@object);
                    if (other == null || other.is_cloaked() != 0 || other.get_id() == objectiveID)
                        continue;
                    Vector delta = other.get_position() - position;
                    if (@object == player || !(delta.MagnitudeSquared() < rangeSquared || other.is_player()))
                        continue;
                    bool hostile = (int)@object.get_attitude() == ATTITUDE_HOSTILE;
                    if (!other.is_player())
                    {
                        uint affiliation = 0;
                        if (Reputation.Vibe.GetAffiliation(other.get_vibe(), ref affiliation, false) != 0 ||
                            affiliation == unchecked((uint)-1))
                            continue;
                    }
                    uint type = other.get_type();
                    if (other.is_player())
                    {
                        if (filter != FILTER_IMPORTANT && filter != FILTER_ALL)
                            continue;
                        if (other.groupID != 0 && ship.groupID == other.groupID)
                            entries.push_back(new ContactEntry(CONTACT_GROUP_PLAYER, @object, 0.0f, 0, 0));
                        else
                            entries.push_back(new ContactEntry(CONTACT_PLAYER, @object, 0.0f, 0, 0));
                        continue;
                    }
                    int kind = CONTACT_SHIP;
                    if ((type & (OBJ_FREIGHTER | OBJ_MINING)) != 0)
                        kind = CONTACT_FREIGHTER;
                    else if ((type & OBJ_TRANSPORT) != 0)
                        kind = CONTACT_TRANSPORT;
                    else if ((type & OBJ_CAPITAL) != 0)
                        kind = CONTACT_BATTLESHIP;
                    else if (IsNomad(other))
                        kind = CONTACT_NOMAD;
                    if (hostile || filter == FILTER_SHIPS || filter == FILTER_ALL)
                        entries.push_back(new ContactEntry(kind, @object, 0.0f, 0, 0));
                }
            }

            if (filter == FILTER_LOOT || filter == FILTER_ALL)
            {
                for (GameObject? @object = ObjDB_First((int)OBJDB_LOOT); @object != null; @object = @object.next)
                {
                    if (@object.get_id() == objectiveID)
                        continue;
                    if (limited)
                    {
                        Vector center = default;
                        float radius = @object.CBase_state.cobj!.get_physical_radius_r(ref center);
                        if (global::System.MathF.Abs((center - position).Magnitude() - radius) > maxRange)
                            continue;
                    }
                    else if ((@object.get_position() - position).MagnitudeSquared() > NEAR_RANGE_SQUARED)
                        continue;
                    entries.push_back(new ContactEntry(CONTACT_LOOT, @object, 0.0f, 0, 0));
                }
            }

            if (filter == FILTER_IMPORTANT || filter == FILTER_SOLARS || filter == FILTER_ALL || filter == FILTER_LOOT)
            {
                ObjDB_LargeObjects large = new ObjDB_LargeObjects();
                for (GameObject? @object = large.first(); @object != null; @object = large.next())
                {
                    CEqObj? eqobj = CEqObj.cast(@object);
                    if (eqobj != null && eqobj.get_cloak_percentage() >= 1.0f)
                        continue;
                    CSolar? solar = CSolar.cast(@object);
                    if (solar != null && !solar.GetParentNickname().IsEmpty())
                        continue;
                    if (@object.get_id() == objectiveID)
                        continue;
                    add_solar(@object, eqobj, limited, maxRange);
                }

                ISpatialPartition? spatial = clientObjDB!.get_spatial(OBJ_SOLARS);
                ISpatialPartition.Result_2048 found = new ISpatialPartition.Result_2048();
                if (spatial!.query(new Geometry.Sphere(position, NEAR_RANGE), found) > 0)
                {
                    for (uint i = 0; i < found.size(); i++)
                    {
                        GameObject @object = (GameObject)found[i]!;
                        if (ObjDB_IsLarge(@object) || @object.get_id() == objectiveID)
                            continue;
                        CEqObj? eqobj = CEqObj.cast(@object);
                        if (eqobj != null && eqobj.get_cloak_percentage() >= 1.0f)
                            continue;
                        CSimple? simple = CSimple.cast(@object);
                        if (simple == null)
                            continue;
                        CSolar? solar = CSolar.cast(@object);
                        if (solar != null && !solar.GetParentNickname().IsEmpty())
                            continue;
                        add_solar(@object, simple, limited, maxRange);
                    }
                }
            }

            if (filter == FILTER_IMPORTANT || filter == FILTER_ALL)
            {
                int count = Player_GetWaypointCount();
                for (int i = 0; i < count; i++)
                {
                    PlayerWaypoint? waypoint = Player_GetWaypoint(i);
                    if (waypoint != null && waypoint.system == Player_GetSystem())
                    {
                        entries.push_back(new ContactEntry(CONTACT_WAYPOINT, null, 0.0f, 0, i));
                        break;
                    }
                }
                int objectives = Player_GetObjectiveCount();
                if (objectives > 1)
                    objectives = 1;
                Universe.ISystem? system = Universe.get_system(Player_GetSystem());
                for (int i = 0; i < objectives; i++)
                {
                    MissionObjective? objective = Player_GetObjective(i);
                    Vector where = default;
                    uint whereSystem = 0;
                    if (objective!.get_object() != null ||
                        (objective.get_location(ref where, ref whereSystem) && whereSystem == system!.get_id()))
                        entries.push_back(new ContactEntry(CONTACT_OBJECTIVE, null, 0.0f, 0, i));
                }
            }
        }

        bool gone = false;
        foreach (WatchedObject watchedObject in watchedObjects)
        {
            Simple? watched = watchedObject.get();
            if (watched == null)
            {
                gone = true;
                continue;
            }
            CSimple? simple = CSimple.cast(watched);
            if (simple == null || simple.get_id() == objectiveID)
                continue;
            int kind = get_kind(simple);
            if (kind == CONTACT_NONE)
                continue;
            if (filter == FILTER_LOOT)
            {
                if (kind != CONTACT_LOOT)
                    continue;
            }
            else if (filter == FILTER_SHIPS)
            {
                if (kind != CONTACT_SHIP && kind != CONTACT_BATTLESHIP && kind != CONTACT_FREIGHTER &&
                    kind != CONTACT_TRANSPORT && kind != CONTACT_NOMAD)
                    continue;
            }
            else if (filter == FILTER_SOLARS)
            {
                if (kind != CONTACT_PLANET && kind != CONTACT_STATION && kind != CONTACT_JUMP_GATE &&
                    kind != CONTACT_TRADE_LANE && kind != CONTACT_WEAPONS_PLATFORM && kind != CONTACT_DEPOT)
                    continue;
            }
            IObjRW @object = watched;
            bool listed = false;
            foreach (ContactEntry entry in entries)
            {
                if (entry.@object.get() == @object)
                {
                    entry.watched = true;
                    listed = true;
                    break;
                }
            }
            if (!listed)
            {
                entries.push_back(new ContactEntry(kind, @object, 0.0f, 0, 0));
                entries.back().watched = true;
            }
        }
        if (gone)
            NeuroNet_Unwatch(null);

        if (hudTarget.get_mode(false) != TARGET_MODE_FORMATION && (filter == FILTER_IMPORTANT || filter == FILTER_ALL))
        {
            IObjRW? target = ship.get_target();
            if (target != null && !listTargetFound)
            {
                CSimple? simple = CSimple.cast(target.cobject());
                int kind = get_kind(simple);
                if (kind != CONTACT_NONE)
                {
                    GameObject? @object = ObjDB_FindByID(simple!.get_id(), (int)OBJDB_ANY);
                    if (@object != null)
                        entries.push_back(new ContactEntry(kind, @object, 0.0f, 0, 0));
                }
            }
        }
        if (hudTarget.get_mode(false) != TARGET_MODE_FORMATION)
            entries.sort((left, right) => left.CompareTo(right));
    }

    public void set_row_icon(int row, ContactEntry entry, GameObject? @object)
    {
        string? model = CONTACT_MODELS[entry.kind];
        ButtonIcon? icon = icons[entry.kind];
        if (@object != null && HUD_Comm_IsSpeaker(@object.get_id()))
        {
            model = CHAT_MODEL;
            icon = chatIcon;
        }
        var current = new global::System.Runtime.CompilerServices.StrongBox<string>("");
        iconButtons[row]!.handle_message(WIN_GET_MODEL_FILE, MsgArg.Of(current), 256);
        if (string.CompareOrdinal(current.Value, model) != 0)
        {
            iconButtons[row]!.handle_message(WIN_SET_MODEL, model, 0);
            iconButtons[row]!.icon = icon;
        }
    }

    public void set_row_color(int row, RGBA color, bool active)
    {
        if (active)
            color = colorYellow;
        else
        {
            Vector direction = default;
            PixelDirection(ref direction);
            if ((iconButtons[row]!.hit_test(direction) || rangeTexts[row]!.hit_test(direction) ||
                nameTexts[row]!.hit_test(direction)) && !NeuroNet_IsUnavailable())
                color = BlinkColor(color);
        }
        iconButtons[row]!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
        rangeTexts[row]!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
        nameTexts[row]!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
    }

    public void swap_blocks()
    {
        for (int i = 0; i < ROW_COUNT; i++)
        {
            TextBlock? block = savedBlocks[i];
            if (block != null)
            {
                TextControl text = nameTexts[i]!;
                savedBlocks[i] = text.get_block();
                text.set_block(block);
            }
        }
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_HUD) == 0 || !Mouse_IsEnabled() ||
            Space_GetPlayer() == null || Letterbox_IsOn())
            return;
        if (contactListObjectivesChanged)
        {
            changed = true;
            contactListObjectivesChanged = false;
        }
        blinkTime += (float)Timing_GetDelta();
        global::System.Array.Clear(savedBlocks);
        importantButton!.handle_message(WIN_SET_SELECTED, filter == FILTER_IMPORTANT, 0);
        shipsButton!.handle_message(WIN_SET_SELECTED, filter == FILTER_SHIPS, 0);
        solarButton!.handle_message(WIN_SET_SELECTED, filter == FILTER_SOLARS, 0);
        allButton!.handle_message(WIN_SET_SELECTED, filter == FILTER_ALL, 0);
        lootButton!.handle_message(WIN_SET_SELECTED, filter == FILTER_LOOT, 0);

        bool rebuilt = false;
        refreshTime += (float)Timing_GetDelta();
        if (refreshTime >= REFRESH_TIME || changed)
        {
            refreshTime -= REFRESH_TIME;
            if (refreshTime < 0.0f)
                refreshTime = 0.0f;
            build();
            changed = false;
            rebuilt = true;
        }

        uint target = 0;
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            CShip? ship = CShip.cast(player);
            if (ship != null)
            {
                IObjRW? @object = ship.get_target();
                if (@object != null)
                    target = @object.get_id();
            }
        }

        uint last = 0;
        if (entries.size() > ROW_COUNT)
            last = (uint)entries.size() - ROW_COUNT;
        if ((uint)firstRow > last)
            firstRow = (int)last;
        StdList<ContactEntry>.Iterator it = entries.begin();
        for (int i = 0; i != firstRow && it != entries.end(); i++)
            ++it;
        int row = 0;

        if (lastFirstRow == firstRow && !rebuilt)
        {
            while (it != entries.end())
            {
                ContactEntry entry = it.Value;
                GameObject? @object = (GameObject?)entry.@object.get();
                if (@object == null && entry.kind != CONTACT_WAYPOINT && entry.kind != CONTACT_OBJECTIVE)
                {
                    changed = true;
                    ++it;
                    continue;
                }
                if (@object != null && @object.text_valid())
                    savedBlocks[row] = @object.get_text();
                bool active = EntryIs(entry, target, filter != FILTER_ALL);
                set_row_icon(row, entry, @object);
                RGBA color = colorLightBlue;
                if (entry.kind == CONTACT_WAYPOINT || entry.kind == CONTACT_OBJECTIVE)
                    color = waypointColor;
                else
                {
                    color = NeuroNet_GetObjectColor(player, @object);
                    if (color.r == colorWhite.r && color.g == colorWhite.g && color.b == colorWhite.b)
                    {
                        CShip? ship = CShip.cast(@object);
                        if (ship != null && !ship.player)
                        {
                            uint affiliation = 0;
                            if (Reputation.Vibe.GetAffiliation(ship.vibe, ref affiliation, false) != 0 ||
                                affiliation == unchecked((uint)-1))
                            {
                                changed = true;
                                ++it;
                                continue;
                            }
                        }
                    }
                }
                set_row_color(row, color, active);
                if (++row >= ROW_COUNT)
                    break;
                ++it;
            }
            swap_blocks();
            base.draw();
            swap_blocks();
            post_draw();
            return;
        }

        lastFirstRow = firstRow;
        bool blink = false;
        if (blinkTime > NAME_REFRESH_TIME)
        {
            blinkTime = 0.0f;
            blink = true;
        }
        while (it != entries.end())
        {
            iconButtons[row]!.show();
            rangeTexts[row]!.show();
            nameTexts[row]!.show();
            ContactEntry entry = it.Value;
            GameObject? @object = (GameObject?)entry.@object.get();
            if (@object == null && entry.kind != CONTACT_WAYPOINT && entry.kind != CONTACT_OBJECTIVE)
            {
                changed = true;
                ++it;
                continue;
            }

            int range = FloatToInt(entry.distance);
            if (range < 2000)
                rangeTexts[row]!.set_text_ascii(CFormat.Sprintf("%d", range));
            else if (range < 10000)
                rangeTexts[row]!.set_text_ascii(CFormat.Sprintf("%d.%dK", range / 1000, range % 1000 / 100));
            else if (range < 99999)
                rangeTexts[row]!.set_text_ascii(CFormat.Sprintf("%dK", range / 1000));
            else
                rangeTexts[row]!.handle_message(TEXT_SET_IDS, 974, 0);

            string name = "";
            bool found = false;
            if (@object == null)
            {
                if (entry.kind == CONTACT_WAYPOINT)
                {
                    if (entry.index < Player_GetWaypointCount())
                    {
                        PlayerWaypoint waypoint = Player_GetWaypoint(entry.index)!;
                        string format = "";
                        LoadResourceString(1092, ref format, 64);
                        name = Text.Fit(CFormat.Swprintf(format, waypoint.number), 255);
                    }
                    else
                        LoadResourceString(IDS_WAYPOINT, ref name, 255);
                }
                else
                    LoadResourceString(1091, ref name, 255);
                found = true;
            }
            else if (@object.text_valid() && !(blink && entry.kind == CONTACT_TRADE_LANE))
                savedBlocks[row] = @object.get_text();
            else
            {
                CShip? ship = CShip.cast(@object);
                if (ship != null)
                {
                    CSimple? simple = CSimple.cast(@object);
                    if (ship.player || entry.watched)
                    {
                        if (entry.watched && AppendFaction(ref name, FactionShortName(ship.vibe)))
                        {
                            found = true;
                            name += " - ";
                        }
                        if (player == null || entry.id != player.get_id())
                        {
                            FmtStr first = new FmtStr();
                            FmtStr second = new FmtStr();
                            string? text1 = null;
                            if (Reputation.Vibe.GetName(ship.vibe, first, second, ref text1) == 0)
                            {
                                name += text1;
                                found = true;
                            }
                        }
                        else
                        {
                            name += Text.FromWide(playerName);
                            found = true;
                        }
                    }
                    else
                    {
                        uint shortName = FactionShortName(ship.vibe);
                        FmtStr first = new FmtStr();
                        FmtStr second = new FmtStr();
                        string? text1 = null;
                        if (Reputation.Vibe.GetName(ship.vibe, first, second, ref text1) == 0 && first.strid == 0 &&
                            second.strid != 0)
                        {
                            if (HUD_IsShownFaction(shortName))
                            {
                                AppendResource(ref name, shortName);
                                name += " - ";
                            }
                            string pilot = "";
                            second.sprintf(ref pilot, 255);
                            name += pilot;
                            found = true;
                        }
                        else
                        {
                            found = AppendFaction(ref name, shortName);
                            if (simple != null)
                            {
                                if (found)
                                    name += " - ";
                                AppendResource(ref name, Ship_GetObjectName(simple));
                                found = true;
                            }
                        }
                    }
                    if (found)
                    {
                        @object.set_text_valid(true);
                        TextBlock block = @object.get_text()!;
                        block.set_font(ship.player ? playerNameFont : smallFont);
                        SetName(block, ref name);
                        savedBlocks[row] = block;
                    }
                }
                if (!found)
                {
                    if (entry.kind == CONTACT_SHIP || entry.kind == CONTACT_FREIGHTER || entry.kind == CONTACT_TRANSPORT)
                    {
                        ++it;
                        continue;
                    }
                    CSimple? simple = CSimple.cast(@object);
                    if (simple != null)
                    {
                        if (entry.kind == CONTACT_NOMAD && (simple.type & OBJ_SHIPS) != 0)
                        {
                            ++it;
                            continue;
                        }
                        if (HUD_IsUnvisitedSolar(simple))
                            AppendResource(ref name, HUD_GetTypeName(simple));
                        else
                        {
                            WString text1 = new WString();
                            if ((simple.type & OBJ_TRADELANE_RING) != 0 &&
                                HUD_Targetable_Objects_GetText(simple, text1, 1, false))
                                name = text1.str!;
                            else
                                AppendResource(ref name, Ship_GetObjectName(simple));
                            @object.set_text_valid(true);
                            TextBlock block = @object.get_text()!;
                            block.set_font(smallFont);
                            SetName(block, ref name);
                            savedBlocks[row] = block;
                        }
                        found = true;
                    }
                }
            }
            if (!found)
                name += "???";

            TextControl text = nameTexts[row]!;
            bool players = entry.kind == CONTACT_PLAYER || entry.kind == CONTACT_GROUP_PLAYER;
            if (savedBlocks[row] == null)
                text.set_font(players ? playerNameFont : smallFont);
            text.offset = text.homePosition;
            if (players)
                text.offset.Y = (float)(text.offset.Y - 0.004);
            text.handle_message(WIN_SET_OFFSET, MsgArg.Of(text.offset), 0);
            if (savedBlocks[row] == null)
                text.handle_message(TEXT_SET_TEXT, name, 0);

            bool active = EntryIs(entry, target, filter != FILTER_ALL);
            set_row_icon(row, entry, @object);
            RGBA color = colorLightBlue;
            if (entry.kind == CONTACT_WAYPOINT || entry.kind == CONTACT_OBJECTIVE)
                color = waypointColor;
            else
                color = NeuroNet_GetObjectColor(player, @object);
            set_row_color(row, color, active);
            iconButtons[row]!.handle_message(WIN_SET_TOOLTIP, CONTACT_TOOL_TIPS[entry.kind], 0);
            if (++row >= ROW_COUNT)
                break;
            ++it;
        }
        for (; row < ROW_COUNT; row++)
        {
            rangeTexts[row]!.hide();
            nameTexts[row]!.hide();
            iconButtons[row]!.hide();
        }
        scroll!.handle_message(SCROLL_SET_RANGE, 0, (uint)entries.size() - 1);
        swap_blocks();
        base.draw();
        swap_blocks();
        post_draw();
    }

    public override void update()
    {
        if (!NeuroNet_IsUnavailable())
            base.update();
    }

    public override void update_disabled()
    {
        int mode = hudTarget!.get_mode(false);
        if ((mode == TARGET_MODE_CONTACT_LIST || mode == TARGET_MODE_FORMATION) && Mouse_IsEnabled() &&
            Space_GetPlayer() != null && !Letterbox_IsOn())
            set_hidden(false);
        base.update_disabled();
    }

    public virtual bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable())
            return false;
        GameObject? player = Space_GetPlayer();
        CShip? ship = null;
        if (player != null && player.kind == (int)OBJDB_SHIP)
            ship = CShip.cast(player);
        if (ship == null)
            return false;
        int count = entries.size();
        if (count == 0)
            return false;

        IObjRW? target = ship.get_target();
        if (target != null)
        {
            uint id = target.get_id();
            int index = 0;
            for (var it = entries.begin(); it != entries.end(); ++it, index++)
            {
                if (!EntryIs(it.Value, id, true))
                    continue;
                if (@event == USER_NEXT_TARGET)
                {
                    if (++index >= count)
                        index = 0;
                    if (get_entry(index)!.id == player!.get_id() && ++index >= count)
                        index = 0;
                }
                else if (@event == USER_PREV_TARGET)
                {
                    if (--index < 0)
                        index = count - 1;
                    if (get_entry(index)!.id == player!.get_id() && --index < 0)
                        index = count - 1;
                }
                else
                    return false;
                choose_entry(index);
                return true;
            }
        }
        choose_entry(0);
        return true;
    }

    public int get_kind(CSimple? @object)
    {
        if (@object == null)
            return CONTACT_NONE;
        uint type = @object.type;
        CShip? ship = CShip.cast(@object);
        if (ship != null)
        {
            if (ship.player)
            {
                if (ship.groupID != 0)
                {
                    GameObject? player = Space_GetPlayer();
                    if (player != null && CShip.cast(player)!.groupID == ship.groupID)
                        return CONTACT_GROUP_PLAYER;
                }
                return CONTACT_PLAYER;
            }
            if ((type & (OBJ_FREIGHTER | OBJ_MINING)) != 0)
                return CONTACT_FREIGHTER;
            if (IsNomad(@object))
                return CONTACT_NOMAD;
            if ((type & OBJ_TRANSPORT) != 0)
                return CONTACT_TRANSPORT;
            return (type & OBJ_CAPITAL) != 0 ? CONTACT_BATTLESHIP : CONTACT_SHIP;
        }
        if ((type & OBJ_TRADELANE_RING) != 0)
            return CONTACT_TRADE_LANE;
        if ((type & (OBJ_MOON | OBJ_PLANET)) != 0)
            return CONTACT_PLANET;
        if ((type & OBJ_GATES) != 0)
            return CONTACT_JUMP_GATE;
        if ((type & STATION_TYPES) != 0)
            return CONTACT_STATION;
        if ((type & PLATFORM_TYPES) != 0)
            return CONTACT_WEAPONS_PLATFORM;
        if ((type & OBJ_DESTROYABLE_DEPOT) != 0)
            return CONTACT_DEPOT;
        return (type & OBJ_LOOT) != 0 ? CONTACT_LOOT : CONTACT_NONE;
    }
}

public static partial class Globals
{
    public static void ContactList_ShowWaypoint(int index)
    {
        if (index < Player_GetWaypointCount())
        {
            PlayerWaypoint waypoint = Player_GetWaypoint(index)!;
            if (waypoint.@object != 0)
            {
                HUD_TargetObject(waypoint.@object, SUBOBJ_ID_NONE);
                return;
            }
            hudWaypoint!.set_waypoint(waypoint.pos, true, index, waypoint.number);
        }
    }

    public static void ContactList_ShowObjective(int index)
    {
        if (index < Player_GetObjectiveCount())
        {
            MissionObjective objective = Player_GetObjective(index)!;
            GameObject? @object = objective.get_object();
            if (@object != null)
            {
                HUD_TargetObject(@object.get_id(), SUBOBJ_ID_NONE);
                return;
            }
            Vector position = default;
            uint system = 0;
            if (objective.get_location(ref position, ref system))
                hudWaypoint!.set_waypoint(position, false, index, index);
        }
    }

    public static bool ContactList_IsWaypointOrObjective(uint id)
    {
        if (Player_GetWaypointCount() > 0)
        {
            PlayerWaypoint waypoint = Player_GetWaypoint(0)!;
            if (hudWaypoint!.is_at(waypoint.pos))
                return true;
            if (waypoint.@object != 0 && waypoint.@object == id)
                return true;
        }
        if (Player_GetObjectiveCount() > 0)
        {
            MissionObjective objective = Player_GetObjective(0)!;
            Vector position = default;
            uint system = 0;
            if (objective.get_location(ref position, ref system) && hudWaypoint!.is_at(position))
                return true;
            GameObject? @object = objective.get_object();
            if (@object != null && @object.get_id() == id)
                return true;
        }
        return false;
    }
}

internal static partial class HUD_ContactList_cpp
{
    internal const int CONTACT_NONE = -1;
    internal const int CONTACT_SHIP = 0;
    internal const int CONTACT_PLANET = 1;
    internal const int CONTACT_STATION = 2;
    internal const int CONTACT_OBJECTIVE = 3;
    internal const int CONTACT_WAYPOINT = 4;
    internal const int CONTACT_BATTLESHIP = 5;
    internal const int CONTACT_JUMP_GATE = 6;
    internal const int CONTACT_TRADE_LANE = 7;
    internal const int CONTACT_FREIGHTER = 8;
    internal const int CONTACT_TRANSPORT = 9;
    internal const int CONTACT_NOMAD = 10;
    internal const int CONTACT_LOOT = 11;
    internal const int CONTACT_WEAPONS_PLATFORM = 12;
    internal const int CONTACT_DEPOT = 13;
    internal const int CONTACT_PLAYER = 14;
    internal const int CONTACT_GROUP_PLAYER = 15;
    internal const int CONTACT_KINDS = 16;

    internal const int FILTER_IMPORTANT = 0;
    internal const int FILTER_SHIPS = 1;
    internal const int FILTER_SOLARS = 2;
    internal const int FILTER_LOOT = 3;
    internal const int FILTER_ALL = 4;

    internal const int ATTITUDE_HOSTILE = -1;
    internal const uint LISTED_SOLARS = 6295011;
    internal const uint STATION_TYPES = 6295008;
    internal const uint PLATFORM_TYPES = 36880;
    internal const float NEAR_RANGE = 14000.0f;
    internal const float NEAR_RANGE_SQUARED = 196000000.0f;
    internal const float REFRESH_TIME = 3.0f;
    internal const float NAME_REFRESH_TIME = 30.0f;
    internal const int ROW_COUNT = 8;
    internal const float ROW_HEIGHT = 0.018f;
    internal const float NAME_SIZE = 0.16f;
    internal const float NAME_SCALE = 0.9f;
    internal const float NAME_WIDTH_800 = 125.0f;
    internal static readonly string? CHAT_MODEL = "interface\\HUD\\HUD_chat.3db";
    internal static readonly string?[] CONTACT_MODELS = new string?[] { "interface\\HUD\\HUD_contactship.3db", "interface\\HUD\\HUD_contactplanet.3db", "interface\\HUD\\HUD_contactstation.3db", "interface\\HUD\\HUD_contactwaypoint.3db", "interface\\HUD\\HUD_contactwaypoint.3db", "interface\\HUD\\HUD_contactbattleship.3db", "interface\\HUD\\HUD_contactjumpgate.3db", "interface\\HUD\\HUD_contacttradelane.3db", "interface\\HUD\\HUD_contactfrieghter.3db", "interface\\HUD\\HUD_contacttransport.3db", "interface\\HUD\\HUD_contactnomad.3db", "interface\\HUD\\HUD_contactloot.3db", "interface\\HUD\\HUD_contactweaponplat.3db", "interface\\HUD\\HUD_contactlootabledepot.3db", "interface\\HUD\\HUD_contactotherplayers.3db", "interface\\HUD\\HUD_contactgroup.3db" };
    internal static readonly int[] CONTACT_TOOL_TIPS = new int[] { 1098, 1099, 1100, 1101, 1102, 1134, 1135, 1274, 1282, 1283, 1284, 1312, 1388, 1389, 1550, 1551 };
    internal static Vector listPosition;
    internal static uint listTargetID = 0;
    internal static bool listTargetFound = false;
    internal static int lastFirstRow = -1;

    internal static bool EntryIs(ContactEntry entry, uint id, bool objects)
    {
        if (entry.@object.get() != null && entry.id == id)
            return true;
        if (entry.kind == CONTACT_WAYPOINT)
        {
            if (entry.index < Player_GetWaypointCount())
            {
                PlayerWaypoint waypoint = Player_GetWaypoint(entry.index)!;
                if (hudWaypoint!.is_at(waypoint.pos))
                    return true;
                if (objects && waypoint.@object != 0 && waypoint.@object == id)
                    return true;
            }
        }
        else if (entry.kind == CONTACT_OBJECTIVE)
        {
            if (entry.index < Player_GetObjectiveCount())
            {
                MissionObjective objective = Player_GetObjective(entry.index)!;
                Vector position = default;
                uint system = 0;
                if (objective.get_location(ref position, ref system) && hudWaypoint!.is_at(position))
                    return true;
                GameObject? @object = objective.get_object();
                if (objects && @object != null && @object.get_id() == id)
                    return true;
            }
        }
        return false;
    }

    internal static bool IsNomad(CSimple? @object)
    {
        CEqObj? eqobj = CEqObj.cast(@object);
        return eqobj != null && eqobj.eqobjarch() != null && eqobj.eqobjarch()!.nomad;
    }

    internal static void AppendResource(ref string name, uint ids)
    {
        string text = "";
        if (LoadResourceString(ids, ref text, 128) == 0)
            text = "";
        name += text;
    }

    internal static bool AppendFaction(ref string name, uint shortName)
    {
        if (!HUD_IsShownFaction(shortName))
            return false;
        AppendResource(ref name, shortName);
        if (name.Length == 1 && name[0] == ' ')
        {
            name = "";
            return false;
        }
        return true;
    }

    internal static uint FactionShortName(int vibe)
    {
        uint affiliation = 0;
        if (Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false) != 0)
            return 0;
        return Reputation.get_short_name(affiliation);
    }

    internal static void SetName(TextBlock? block, ref string name)
    {
        block!.set_size(NAME_SIZE, -1.0f);
        IFont? font = block.font;
        TextSize size = font!.get_size(name, -1);
        float limit = screenWidth / 800.0f * NAME_WIDTH_800;
        while (size.width > limit)
        {
            int length = name.Length - 1;
            if (length <= 0)
                break;
            name = name.Substring(0, length);
            size = font.get_size(name, length);
        }
        block.set_text(name);
    }

    internal static HUDFACTORY<HUD_ContactList> factory;
}
