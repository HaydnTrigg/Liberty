
namespace Liberty.Client;
using static Liberty.Client.NavBar_cpp;

public static partial class Globals
{
    public static void NavBar_Open()
    {
        Win3D? window = Win3D_Find("NavBar");
        if (window == null)
        {
            window = Win3D_CreateWindow("NavBar", "NavBar", null, 0);
        }
        if (window != null && window.as_control() != null)
        {
            ((NavBar)window.as_control()!).open_in_room();
        }
    }

    public static void NavBar_Close()
    {
        NavBar? bar = (NavBar?)Win3D_Find("NavBar");
        if (bar != null)
        {
            bar.destroy_background();
            DeleteRoomControls();
            bar.on_close();
            bar.Delete();
        }
    }

    public static void NavBar_ShowInventoryItem(int item)
    {
        NavBar? bar = FindNavBar();
        if (bar != null)
        {
            ((ButtonMover)bar).Finish();
            bar.swap_dealer_entries(true);
            bar.return_to_front_desk = true;
            NN_Inventory_OpenShipDealer((uint)item, null, 0);
        }
    }

    public static void NavBar_SelectEntry(int kind)
    {
        NavBar? bar = FindNavBar();
        if (bar == null || bar.repair_pending)
        {
            return;
        }
        if (((ButtonMover)bar).IsActive())
        {
            ((ButtonMover)bar).Finish();
        }
        foreach (var entry in bar.entries)
        {
            if (entry.kind == kind)
            {
                bar.choose(entry);
                return;
            }
        }
    }

    public static void NavBar_ResumePendingEntry(bool notify_vendors)
    {
        NavBar? bar = FindNavBar();
        if (bar == null)
        {
            return;
        }
        if (notify_vendors)
        {
            bar.close_vendors();
        }
        bar.reopen_panel();
    }

    public static bool NavBar_IsVendorOpen()
    {
        if (FindNavBar() == null)
        {
            return false;
        }
        return Win3D_Find("NN_Repair") != null || Win3D_Find("NN_ShipTrader") != null
            || Win3D_Find("NN_News") != null || Win3D_Find("NN_MissionVendor") != null;
    }

    public static bool NavBar_IsAnimating()
    {
        NavBar? bar = (NavBar?)Win3D_Find("NavBar");
        if (bar == null)
        {
            return false;
        }
        return ((ButtonMover)bar).IsActive() || ((ButtonScaler)bar).IsActive();
    }

    public static void NavBar_SetRepairDisabled(bool disable)
    {
        NavBar? bar = FindNavBar();
        if (bar != null)
        {
            bar.update_repair_entry(disable);
        }
    }

    public static bool NavBar_OpenDealer(CharacterObject? character, int kind)
    {
        NavBar? bar = FindNavBar();
        if (bar != null)
        {
            return bar.open_dealer_entry(character, kind);
        }
        return false;
    }

    public static void NavBar_RestoreEntries()
    {
        NavBar? bar = FindNavBar();
        if (bar != null)
        {
            bar.swap_dealer_entries(false);
        }
    }
}

internal static partial class NavBar_cpp
{
    internal const float ANIMATION_TIME = 0.3f;
    internal const float TAB_WAIT_TIME = 0.25f;
    internal static readonly Vector REPAIR_LOWERED = new(0.0f, -0.35f, 0.0f);
    internal static readonly Vector SHIP_DEALER_LOWERED = new(0.0f, -0.35f, 0.0f);
    internal static readonly Vector NEWS_LOWERED = new(0.0f, -0.4f, 0.0f);
    internal static readonly Vector MISSIONS_LOWERED = new(0.0f, -0.4f, 0.0f);
    internal static string?[] TAB_MODELS = new string?[] { "Interface\\Baseside\\CITY_maneuvertab1.cmp", "Interface\\Baseside\\CITY_maneuvertab2.cmp", "Interface\\Baseside\\CITY_maneuvertab3.cmp" };
    internal static float[] TAB_OFFSETS1 = new float[] { 0.0f };
    internal static float[] TAB_OFFSETS2 = new float[] { -0.018f, 0.018f };
    internal static float[] TAB_OFFSETS3 = new float[] { -0.037f, 0.0f, 0.037f };
    internal static float[][] TAB_OFFSETS = new float[][] { TAB_OFFSETS1, TAB_OFFSETS2, TAB_OFFSETS3 };
    internal static float[] BUTTON_OFFSETS1 = new float[] { 0.0f };
    internal static float[] BUTTON_OFFSETS2 = new float[] { 0.0325f, -0.0325f };
    internal static float[] BUTTON_OFFSETS3 = new float[] { 0.065f, 0.0f, -0.065f };
    internal static float[] BUTTON_OFFSETS4 = new float[] { 0.0975f, 0.0325f, -0.0325f, -0.0975f };
    internal static float[] BUTTON_OFFSETS5 = new float[] { 0.13f, 0.065f, 0.0f, -0.065f, -0.13f };
    internal static float[][] BUTTON_OFFSETS = new float[][] { BUTTON_OFFSETS1, BUTTON_OFFSETS2, BUTTON_OFFSETS3, BUTTON_OFFSETS4, BUTTON_OFFSETS5 };
    internal static string?[] FRAME_MODELS = new string?[] { "Interface\\HUD\\HUD_maneuverbox2.cmp", "Interface\\HUD\\HUD_maneuverbox3.cmp", "Interface\\HUD\\HUD_maneuverbox4.cmp", "Interface\\HUD\\HUD_maneuverbox5.cmp", "Interface\\HUD\\HUD_maneuverbox6.cmp" };
    internal static NameValue[] HOTSPOT_NAMES = new NameValue[]
    {
        new() { name = "IDS_HOTSPOT_EXIT", value = 0x1965 },
        new() { name = "IDS_HOTSPOT_BAR", value = 0x196A },
        new() { name = "IDS_HOTSPOT_COMMODITYTRADER", value = 0x1969 },
        new() { name = "IDS_HOTSPOT_EQUIPMENTDEALER", value = 0x1968 },
        new() { name = "IDS_HOTSPOT_SHIPDEALER", value = 0x196B },
        new() { name = "IDS_HOTSPOT_PLANETSCAPE", value = 0x1976 },
        new() { name = "IDS_HOTSPOT_DECK", value = 0x1977 },
        new() { name = "IDS_HOTSPOT_LAUNCH", value = 0x196C },
        new() { name = "IDS_NN_REPAIR_YOUR_SHIP", value = 0x475 },
        new() { name = "IDS_HOTSPOT_NEWSVENDOR", value = 0x1966 },
        new() { name = "IDS_HOTSPOT_MISSIONVENDOR", value = 0x1967 },
        new() { name = "IDS_COMMODITYTRADER_NAME", value = 0x48B },
        new() { name = "IDS_DEALER_FRONT_DESK", value = 0x196E },
        new() { name = "IDS_EQUIPMENTDEALER_NAME", value = 0x48C },
        new() { name = "IDS_SHIPDEALER_NAME", value = 0x48D },
        new() { name = "IDS_EQUIPMENT_ROOM_RIGHT", value = 0x40E },
        new() { name = "IDS_HOTSPOT_COMMODITYTRADER_ROOM", value = 0x527 },
        new() { name = "IDS_HOTSPOT_EQUIPMENTDEALER_ROOM", value = 0x528 },
        new() { name = "IDS_HOTSPOT_SHIPDEALER_ROOM", value = 0x529 }
    };
    internal const uint IDS_HOTSPOT_EQUIPMENTDEALER = 0x1968;
    internal const uint IDS_HOTSPOT_SHIPDEALER = 0x196B;
    internal const uint IDS_MUST_HAVE_ENGINE = 0x49D;
    internal const uint IDS_MUST_HAVE_POWER_PLANT = 0x49E;
    internal const uint IDS_MUST_HAVE_SCANNER = 0x49F;
    internal const int BUTTON_TARGET_SHOWN = 0x10000;

    internal static void SetBaseVisited(byte bits)
    {
        uint @base = locationController.get_base_object();
        if (@base != 0)
        {
            byte state = 0;
            Player_GetVisitedState(@base, ref state);
            state |= bits;
            Player_SetVisitedState(@base, state, true);
        }
    }

    internal static void CloseVendor(string? name)
    {
        Win3D? window = Win3D_Find(name);
        if (window != null && window.as_control() != null)
        {
            window.as_control()!.handle_message(WIN_VENDOR_CLOSE, 0, 0);
        }
    }

    internal static bool IsShown(string? name)
    {
        Win3D? window = Win3D_Find(name);
        return window != null && window.visible && window.parent != null;
    }

    internal static void DeleteRoomControls()
    {
        for (int i = 1; i < 10; i++)
        {
            string name;
            name = CFormat.Sprintf("RoomControl%d", i);
            Win3D? window = Win3D_Find(name);
            if (window != null)
            {
                window.as_control()?.Delete();
            }
            name = CFormat.Sprintf("ButtonControl%d", i);
            window = Win3D_Find(name);
            if (window != null)
            {
                window.as_control()?.Delete();
            }
        }
    }

    internal static void SayMissing(string? line, uint ids)
    {
        Messaging_Say(CreateID(line), false);
        Rollover_Show(ids, 8.0f);
    }

    internal static bool CanLaunch()
    {
        bool engine = false;
        bool power = false;
        bool scanner = false;
        foreach (var desc in Player_GetEquipment()!.equip)
        {
            if (!desc.equipped)
            {
                continue;
            }
            Archetype.Equipment? arch = Archetype.GetEquipment(desc.archID);
            if (arch == null)
            {
                continue;
            }
            switch (arch.get_class_type())
            {
                case Archetype.AClassType.ENGINE:
                    engine = true;
                    break;
                case Archetype.AClassType.POWER:
                    power = true;
                    break;
                case Archetype.AClassType.SCANNER:
                    scanner = true;
                    break;
                default:
                    break;
            }
        }
        if (!engine)
        {
            SayMissing("must_have_mounted_engine_to_launch", IDS_MUST_HAVE_ENGINE);
            return false;
        }
        if (!power)
        {
            SayMissing("must_have_mounted_power_plant_to_launch", IDS_MUST_HAVE_POWER_PLANT);
            return false;
        }
        if (!scanner)
        {
            SayMissing("must_have_mounted_scanner_to_launch", IDS_MUST_HAVE_SCANNER);
            return false;
        }
        return true;
    }

    internal static uint RoomID(string? room)
    {
        return MakeLocationID(locationController.get_current_base_data()!.get_base_id(), room);
    }

    public partial class NavBarEntry
    {
        public bool disabled = false;
        public bool is_room = true;
        public string name = "";
        public string? hotspot;
        public WinControl? button;
        public RoomButtonInfo? target;
        public bool lowered = false;
        public Vector offset;
        public int kind = 0;
        public uint location { get => (uint)kind; set => kind = (int)value; }
    }

    public partial class NavBar : WinControl, ButtonMover, ButtonScaler
    {
        public void destroy_background()
        {
            if (background != null)
            {
                Win3D_Destroy(background);
                background = null;
            }
        }

        public bool usable()
        {
            return Mouse_IsEnabled() && !fading_out && !fading_in && !neuroNetDialogOpen;
        }

        public int tab_count()
        {
            int count = 0;
            foreach (var entry in entries)
            {
                if (!entry.is_room && !entry.disabled)
                {
                    count++;
                }
            }
            return count;
        }

        internal NavBarEntry? first_entry()
        {
            foreach (var entry in entries)
            {
                if (entry.target != null && entry.target.stateRead == 1)
                {
                    return entry;
                }
            }
            return null;
        }

        internal void choose(NavBarEntry? entry)
        {
            if (entry!.target != null && entry.target.stateRead != 0)
            {
                if (chosen == null)
                {
                    chosen = entry;
                }
                move_to_entry(chosen, entry);
            }
            else
            {
                open_entry(entry);
            }
        }

        public string virtual_room = "";
        internal StdList<NavBarEntry> entries = new(() => new NavBarEntry());
        public StdMap<string, string> models = new();
        public string? unknown_model;
        public StdList<string> free_room_controls = new();
        public StdList<string> free_button_controls = new();
        internal NavBarEntry? chosen;
        public bool fading_out = false;
        public float fade_elapsed = 0.0f;
        public bool fading_in = false;
        public bool desk_pending = false;
        public uint desk_room = 0;
        public bool script_playing = false;
        public float wait = 0.0f;
        public bool repair_pending = false;
        public bool return_to_front_desk = false;
        public StaticControl? maneuver_frame;
        public StaticControl? maneuver_tab;
        public CharacterObject? dealer_character;
        public bool dealer_opened = false;
        public StaticControl? background;
        internal NavBarEntry? panel_entry;
        internal NavBarEntry? waiting_panel;
        internal NavBarEntry? waiting_lower;

        public ButtonMover_State ButtonMover_state { get; } = new();

        public ButtonScaler_State ButtonScaler_state { get; } = new();
    }

    internal static WINFACTORY<NavBar> factory;

    internal static void CameraDone(MsgArg user1, MsgArg user2, bool aborted)
    {
        NavBar bar = user1.AsObject<NavBar>()!;
        bar.script_playing = false;
        Mouse_SetEnabled(true);
        if (bar.chosen != null)
        {
            bar.open_entry(bar.chosen);
        }
    }

    internal static NavBar? FindNavBar()
    {
        Win3D? window = Win3D_Find("NavBar");
        if (window == null)
        {
            return null;
        }
        return (NavBar?)window.as_control();
    }

    public partial class NavBar
    {
        protected override void Destruct()
        {
            destroy_background();
            base.Destruct();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            maneuver_frame = create_static("ManeuverFrame", "Interface\\HUD\\HUD_maneuverbox6.cmp", new Vector(0.0f, 0.176f, -0.5f),
                null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
                new Vector(0.0f, 0.0f, 0.0f));
            maneuver_tab = create_static("ManeuverTab", "Interface\\Baseside\\CITY_maneuvertab3.cmp",
                new Vector(0.0f, 0.282f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true,
                0, 0, false,
                new Vector(0.0f, 0.0f, 0.0f));
            maneuver_tab!.handle_message(WIN_HIDE, 1, 0);
            if (!base.setup(parent, param))
            {
                Win3D_Destroy(maneuver_frame);
                Win3D_Destroy(maneuver_tab);
                return false;
            }

            string path = "";
            GetFileSysPath(ref path, "interface\\baseside\\navbar.ini", null);
            read_ini(path);
            using INI_Reader ini = new();
            if (ini.open(path, false) && ini.find_header("NavBar"))
            {
                while (ini.read_value())
                {
                    string? model = ini.get_value_string();
                    string? entry_name = ini.get_name_ptr();
                    keep_model(entry_name, model);
                }
            }
            unknown_model = "interface\\baseside\\unknown.3db";
            return true;
        }

        public void open_in_room()
        {
            return_to_front_desk = false;
            if (locationController.get_current_room() == null || locationController.get_current_base_data() == null)
            {
                return;
            }
            build_entries();
            chosen = first_entry();
            mark_entries();
        }

        public void mark_entries()
        {
            uint room = locationController.room;
            foreach (var entry in entries)
            {
                if (entry.is_room)
                {
                    bool selected;
                    if (virtual_room.Length == 0)
                    {
                        selected = entry.location == room;
                    }
                    else
                    {
                        string? name = entry.target!.roomSwitch;
                        selected = name != null && string.CompareOrdinal(virtual_room, name) == 0;
                    }
                    entry.button!.handle_message(WIN_SET_SELECTED, selected ? 1 : 0, 0);
                }
                else if (entry.kind == HOTSPOT_FRONT_DESK)
                {
                    entry.disabled = true;
                    entry.button!.handle_message(WIN_DISABLE, 1, 0);
                }
                else if (entry.kind == HOTSPOT_REPAIR)
                {
                    bool repair = NN_Repair_IsNeeded();
                    entry.button!.handle_message(WIN_DISABLE, !repair, 0);
                    entry.disabled = !repair;
                }
                else
                {
                    entry.button!.handle_message(WIN_DISABLE, 0, 0);
                }
            }
            place_buttons();
            layout_tab(true);
        }

        public void layout_tab(bool slide)
        {
            NavBarEntry? selected = null;
            float shift = 0.0f;
            bool first = true;
            NavBarEntry? last = null;
            foreach (var entry in entries)
            {
                if (!entry.is_room)
                {
                    continue;
                }
                shift = 0.0f;
                if (((ButtonControl)entry.button!).selected)
                {
                    selected = entry;
                    if (first)
                    {
                        shift = -0.01f;
                        break;
                    }
                }
                last = entry;
                first = false;
            }
            if (last == selected)
            {
                shift = 0.01f;
            }
            if (selected == null)
            {
                return;
            }

            Vector position = new(0.0f, 0.0f, 0.0f);
            var positionBox = new global::System.Runtime.CompilerServices.StrongBox<Vector>(position);
            selected.button!.handle_message(WIN_GET_OFFSET, MsgArg.Of(positionBox), 0);
            position = positionBox.Value;
            int count = tab_count();
            if (count <= 0 || count >= 4)
            {
                return;
            }
            count--;
            if (count > 0)
            {
                position.X += shift;
            }
            maneuver_tab!.handle_message(WIN_SET_MODEL, TAB_MODELS[count], 0);
            Vector tab = new(position.X, 0.295f, -1.0f);
            maneuver_tab.handle_message(WIN_SET_OFFSET, MsgArg.Of(tab), 0);

            float[] offset = TAB_OFFSETS[count];
            int offsetIndex = 0;
            ((ButtonMover)this).Begin(ANIMATION_TIME);
            wait = TAB_WAIT_TIME;
            NavBarEntry? front_desk = null;
            NavBarEntry? dealer = null;
            foreach (var entry in entries)
            {
                if (entry.is_room)
                {
                    continue;
                }
                if (!entry.disabled)
                {
                    Vector to = new(offset[offsetIndex++] + position.X, position.Y - 0.065f, position.Z);
                    if (slide)
                    {
                        entry.button!.handle_message(WIN_SET_OFFSET, MsgArg.Of(position), 0);
                        ((ButtonMover)this).Add(entry.button, position, to);
                    }
                    else
                    {
                        entry.button!.handle_message(WIN_SET_OFFSET, MsgArg.Of(to), 0);
                    }
                    entry.offset = to;
                }
                if (entry.kind == HOTSPOT_FRONT_DESK)
                {
                    front_desk = entry;
                }
                if (entry.kind == HOTSPOT_START_DEALER || entry.kind == HOTSPOT_START_SHIP_DEALER
                    || entry.kind == HOTSPOT_START_EQUIP_DEALER)
                {
                    dealer = entry;
                }
            }
            if (slide && front_desk != null && dealer != null)
            {
                front_desk.button!.handle_message(WIN_SET_OFFSET, MsgArg.Of(dealer.offset), 0);
            }
        }

        public void place_buttons()
        {
            int count = 0;
            foreach (var entry in entries)
            {
                if (entry.is_room)
                {
                    count++;
                }
            }
            if (count > 5)
            {
                count = 5;
            }
            count--;
            if (count < 0)
            {
                return;
            }
            float[] offset = BUTTON_OFFSETS[count];
            int offsetIndex = 0;
            foreach (var entry in entries)
            {
                if (entry.is_room)
                {
                    if (offsetIndex >= offset.Length)
                    {
                        continue;
                    }
                    Vector position = new(offset[offsetIndex++], 0.007f, 0.0f);
                    entry.button!.handle_message(WIN_SET_OFFSET, MsgArg.Of(position), 0);
                }
            }
            maneuver_frame!.handle_message(WIN_SET_MODEL, FRAME_MODELS[count], 0);
        }

        public void update_repair_entry(bool disable)
        {
            foreach (var entry in entries)
            {
                if (!entry.is_room && entry.kind == HOTSPOT_REPAIR)
                {
                    bool repair = NN_Repair_IsNeeded();
                    bool disabled = !repair || disable;
                    entry.button!.handle_message(WIN_DISABLE, disabled ? 1 : 0, 0);
                    bool old = entry.disabled;
                    entry.disabled = disabled;
                    if (old != entry.disabled)
                    {
                        layout_tab(false);
                    }
                    break;
                }
            }
        }

        public void close_vendors()
        {
            CloseVendor("NN_Repair");
            CloseVendor("NN_ShipTrader");
            CloseVendor("NN_News");
            CloseVendor("NN_MissionVendor");
        }

        public override void draw()
        {
            if (Mouse_IsEnabled() && !fading_out && !fading_in && !NeuroNet_IsUnavailable())
            {
                base.draw();
            }
        }

        public override void update()
        {
            update_Own();

            bool visible = usable();
            maneuver_frame!.handle_message(WIN_HIDE, !visible, 0);
            int count = tab_count();
            maneuver_tab!.handle_message(WIN_HIDE, !(visible && count != 0), 0);
            foreach (var entry in entries)
            {
                entry.button!.handle_message(WIN_HIDE, !visible, 0);
                if (entry.disabled)
                {
                    entry.button.handle_message(WIN_DISABLE, 1, 0);
                }
            }

            if (usable())
            {
                bool repair = false;
                if (return_to_front_desk)
                {
                    foreach (var entry in entries)
                    {
                        if (!entry.is_room && entry.lowered && entry.kind == HOTSPOT_REPAIR)
                        {
                            repair = true;
                        }
                    }
                }
                if (return_to_front_desk && (repair || (!((ButtonMover)this).IsActive() && !((ButtonScaler)this).IsActive()))
                    && Win3D_Find("NN_Dealer") == null && Win3D_Find("NN_ShipTrader") == null)
                {
                    return_to_front_desk = false;
                    foreach (var entry in entries)
                    {
                        if (!entry.is_room && entry.kind == HOTSPOT_FRONT_DESK)
                        {
                            move_to_entry(chosen, entry);
                            break;
                        }
                    }
                }
                if (wait > 0.0f)
                {
                    wait = (float)(wait - Timing_GetDelta());
                }
                else
                {
                    ((ButtonMover)this).Update();
                    ((ButtonScaler)this).Update();
                }
            }

            if (fading_out || fading_in)
            {
                fade_elapsed = (float)(fade_elapsed + Timing_GetDelta());
                if (fade_elapsed >= fadeTime)
                {
                    if (fading_out)
                    {
                        fading_out = false;
                        place_camera();
                    }
                    else if (fading_in)
                    {
                        fading_in = false;
                        Mouse_SetEnabled(true);
                        select_entry(chosen);
                    }
                }
            }

            if (desk_pending && desk_room != locationController.room)
            {
                desk_pending = false;
                if (virtual_room.Length != 0)
                {
                    RoomObject? room = locationController.get_current_room();
                    if (CRuntime.StrICmp(virtual_room, "Trader") == 0)
                    {
                        room!.set_camera("Camera_Trader_Desk");
                        CharacterInfo_PlacePlayer("Player_Trader");
                    }
                    if (CRuntime.StrICmp(virtual_room, "Equipment") == 0)
                    {
                        room!.set_camera("Camera_Equip_Desk");
                        CharacterInfo_PlacePlayer("Player_Equip");
                    }
                    if (CRuntime.StrICmp(virtual_room, "ShipDealer") == 0)
                    {
                        room!.set_camera("Camera_Ship_Desk");
                        CharacterInfo_PlacePlayer("Player_Ship");
                    }
                }
            }

            if (repair_pending && !fading_out && !fading_in && wait <= 0.0f && !((ButtonMover)this).IsActive()
                && !((ButtonScaler)this).IsActive() && usable())
            {
                bool equipment;
                if (virtual_room.Length != 0)
                {
                    equipment = CRuntime.StrICmp(virtual_room, "Equipment") == 0;
                }
                else
                {
                    uint room = locationController.room;
                    equipment = room == RoomID("Equipment");
                }
                if (equipment)
                {
                    repair_pending = false;
                    foreach (var entry in entries)
                    {
                        if (!entry.is_room && entry.kind == HOTSPOT_REPAIR)
                        {
                            lower_entry(entry);
                            break;
                        }
                    }
                }
            }

            if (dealer_opened && !fading_out && !fading_in && usable())
            {
                ((ButtonMover)this).Finish();
                if (dealer_character != null)
                {
                    MousePoint point = new();
                    dealer_character.on_hotspot_click(0, point);
                    dealer_character = null;
                    dealer_opened = false;
                }
            }

            if (!((ButtonMover)this).IsActive() && !((ButtonScaler)this).IsActive() && waiting_panel != null)
            {
                close_vendors();
                open_panel(waiting_panel);
                waiting_panel = null;
                return;
            }
            if (!((ButtonMover)this).IsActive() && !((ButtonScaler)this).IsActive() && waiting_lower != null)
            {
                lower_entry(waiting_lower);
                waiting_lower = null;
            }
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            if (message != WIN_CLICKED || neuroNetDialogOpen)
            {
                return 0;
            }
            if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive())
            {
                return 1;
            }
            RoomObject? room = locationController.get_current_room();
            if (room != null && room.is_camera_moving())
            {
                return 1;
            }
            foreach (var entry in entries)
            {
                if (MsgArg.Of(entry.button) != arg1)
                {
                    continue;
                }
                if (!entry.is_room)
                {
                    int dealer = 0;
                    if (entry.kind == HOTSPOT_START_DEALER)
                    {
                        dealer = VENDOR_TRADER;
                    }
                    else if (entry.kind == HOTSPOT_START_SHIP_DEALER)
                    {
                        dealer = VENDOR_SHIP_DEALER;
                    }
                    else if (entry.kind == HOTSPOT_START_EQUIP_DEALER)
                    {
                        dealer = VENDOR_EQUIPMENT_DEALER;
                    }
                    if (dealer != 0)
                    {
                        CharacterObject? character = locationController.get_current_room()!.find_character_by_type(dealer);
                        if (character != null)
                        {
                            MousePoint point = new();
                            character.on_hotspot_click(0, point);
                            return 1;
                        }
                    }
                }
                choose(entry);
                return 1;
            }
            return 0;
        }

        public override void write_ini(CFile? file)
        {
            CFile.fprintf(file!, "[NavBar]\n");
            foreach (ref var e in models)
            {
                var name = e.first;
                ref var model = ref e.second;
                CFile.fprintf(file!, "%s = %s\n", name, model);
            }
            CFile.fprintf(file!, "\n");
        }

        public bool keep_model(string? entry_name, string? model)
        {
            models[entry_name!] = model!;
            return true;
        }

        public void build_entries()
        {
            entries.clear();
            for (int i = 1; i < 10; i++)
            {
                string name;
                name = CFormat.Sprintf("RoomControl%d", i);
                free_room_controls.push_back(name);
                name = CFormat.Sprintf("ButtonControl%d", i);
                free_button_controls.push_back(name);
            }

            RoomData data = locationController.get_current_room()!.room_data!;
            for (int h = 0; h < data.hotspots.count(); h++)
            {
                RoomButtonInfo hotspot = data.hotspots[h]!;
                if (hotspot.virtualRoom != null && string.CompareOrdinal(virtual_room, hotspot.virtualRoom) != 0)
                {
                    if (CRuntime.StrICmp(hotspot.virtualRoom, "Deck") != 0 && CRuntime.StrICmp(hotspot.virtualRoom, "Planetscape") != 0)
                    {
                        continue;
                    }
                    if (virtual_room.Length != 0)
                    {
                        continue;
                    }
                }
                if (hotspot.behavior == HOTSPOT_NEWS_VENDOR)
                {
                    uint @base = locationController.get_current_room()!.@base;
                    if (locationController.get_news(@base)!.count() == 0)
                    {
                        continue;
                    }
                }

                NavBarEntry? entry;
                if (hotspot.setVirtualRoom != null && hotspot.roomSwitch != null)
                {
                    entry = add_entry((int)RoomID(hotspot.roomSwitch), true, hotspot.setVirtualRoom, hotspot.name);
                }
                else if (hotspot.roomSwitch != null)
                {
                    entry = add_entry((int)RoomID(hotspot.roomSwitch), true, hotspot.roomSwitch, hotspot.name);
                }
                else
                {
                    entry = add_entry(hotspot.behavior, false, hotspot.name, hotspot.name);
                }
                if (entry != null)
                {
                    entry.target = hotspot;
                    if (hotspot.roomSwitch != null && string.CompareOrdinal(virtual_room, hotspot.roomSwitch) == 0)
                    {
                        chosen = entry;
                    }
                }
            }

            if (string.CompareOrdinal(data.nickname, "Cityscape") == 0 || string.CompareOrdinal(data.nickname, "Deck") == 0
                || string.CompareOrdinal(data.nickname, "Planetscape") == 0)
            {
                if (virtual_room.Length == 0 || string.CompareOrdinal(virtual_room, "Deck") == 0
                    || string.CompareOrdinal(virtual_room, "Planetscape") == 0)
                {
                    if (Player_GetShipArch() != 0)
                    {
                        add_entry(HOTSPOT_LAUNCH, false, "IDS_HOTSPOT_LAUNCH", "IDS_HOTSPOT_LAUNCH");
                    }
                }
            }

            foreach (StdList<string> pool in new StdList<string>[] { free_button_controls, free_room_controls })
            {
                foreach (var name in pool)
                {
                    WinControl? window = find_child(name);
                    if (window != null)
                    {
                        window.handle_message(WIN_SET_MODEL, unknown_model, 0);
                        window.handle_message(WIN_SET_TOOLTIP, 0, 0);
                        window.handle_message(WIN_HIDE, 1, 0);
                        window.handle_message(WIN_DISABLE, 1, 0);
                    }
                }
                pool.clear();
            }
        }

        internal NavBarEntry? add_entry(int kind, bool room_button, string? entry_name, string? hotspot)
        {
            if (string.CompareOrdinal(entry_name, "Cityscape") == 0 || string.CompareOrdinal(entry_name, "Deck") == 0
                || string.CompareOrdinal(entry_name, "Planetscape") == 0 || string.CompareOrdinal(entry_name, "IDS_HOTSPOT_DECK") == 0
                || string.CompareOrdinal(entry_name, "IDS_HOTSPOT_PLANETSCAPE") == 0)
            {
                room_button = true;
            }

            StdList<string> pool = room_button ? free_button_controls : free_room_controls;
            if (pool.empty())
            {
                return null;
            }
            string window = pool.front();
            pool.pop_front();

            if (kind == -1)
            {
                kind = (int)RoomID(entry_name);
            }
            WinControl? button = find_child(window);
            if (button == null)
            {
                return null;
            }

            NavBarEntry entry = entries.emplace_front(new NavBarEntry());
            entry.hotspot = hotspot;
            entry.name = entry_name!;
            entry.kind = kind;
            entry.button = button;
            entry.is_room = room_button;

            uint ids = 0;
            if (!NameValue.find(HOTSPOT_NAMES, entry.hotspot, ref ids, (uint)HOTSPOT_NAMES.Length))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: unknown HotspotName = '%s'\n", "Lancer/gf/NavBar.cpp",
                    1076, entry.hotspot);
            }
            button.handle_message(WIN_HIDE, 0, 0);
            button.handle_message(WIN_SET_TOOLTIP, ids, 0);
            if (ids == IDS_HOTSPOT_SHIPDEALER && kind == HOTSPOT_START_EQUIP_DEALER)
            {
                button.handle_message(WIN_SET_TOOLTIP, IDS_HOTSPOT_EQUIPMENTDEALER, 0);
            }
            button.userData1 = ids;
            if (!room_button)
            {
                button.handle_message(BUTTON_SET_ROTATE, 1, 0);
            }

            var it = models.find(entry.name);
            if (it != models.end())
            {
                button.handle_message(WIN_SET_MODEL, it.Value.second, 0);
            }
            else
            {
                button.handle_message(WIN_SET_MODEL, unknown_model, 0);
                var model = new global::System.Runtime.CompilerServices.StrongBox<string>("");
                button.handle_message(WIN_GET_MODEL_FILE, MsgArg.Of(model), 256);
                keep_model(entry.name, model.Value);
            }
            return entry;
        }

        internal void select_entry(NavBarEntry? entry)
        {
            if (entry!.target!.roomSwitch != null && string.CompareOrdinal(virtual_room, entry.target.roomSwitch) == 0)
            {
                return;
            }

            WinControl button = entry.button!;
            if ((button.userData1.Value & BUTTON_TARGET_SHOWN) != 0)
            {
                button.userData1 = button.userData1.Value & 0xFFFF;
                if (entry.target == null || entry.target.roomSwitch == null)
                {
                    virtual_room = "";
                }
                else
                {
                    virtual_room = entry.target.roomSwitch;
                }
                chosen = null;
                build_entries();
                mark_entries();
            }
            else
            {
                button.userData1 = button.userData1.Value | BUTTON_TARGET_SHOWN;
                chosen = entry;
                FadeToBlack_Fade(1.0f, (float)(1.0 / fadeTime));
                fading_out = true;
                fade_elapsed = 0.0f;
                locationController.get_current_room()!.stop_camera();
                Mouse_SetEnabled(false);
                close_vendors();
            }
        }

        public void place_camera()
        {
            NavBarEntry entry = chosen!;
            RoomObject room = locationController.get_current_room()!;
            if (entry.target == null || entry.target.roomSwitch == null)
            {
                room.set_camera("Camera_0");
            }
            else if (CRuntime.StrICmp(entry.target.roomSwitch, "Trader") == 0)
            {
                room.set_camera("Camera_Trader_Desk");
                CharacterInfo_PlacePlayer("Player_Trader");
            }
            else if (CRuntime.StrICmp(entry.target.roomSwitch, "Equipment") == 0)
            {
                room.set_camera("Camera_Equip_Desk");
                CharacterInfo_PlacePlayer("Player_Equip");
            }
            else if (CRuntime.StrICmp(entry.target.roomSwitch, "ShipDealer") == 0)
            {
                room.set_camera("Camera_Ship_Desk");
                CharacterInfo_PlacePlayer("Player_Ship");
            }
            else if (CRuntime.StrICmp(entry.target.roomSwitch, "Planetscape") == 0
                || CRuntime.StrICmp(entry.target.roomSwitch, "Deck") == 0)
            {
                room.set_camera("Camera_0");
            }
            FadeToBlack_Fade(0.0f, (float)(1.0 / fadeTime));
            fading_in = true;
            fade_elapsed = 0.0f;
        }

        internal void lower_entry(NavBarEntry? entry)
        {
            if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive())
            {
                waiting_lower = entry;
                return;
            }
            NeuroNet_CloseWindow();
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);

            Vector lowered;
            switch (entry!.kind)
            {
                case HOTSPOT_REPAIR:
                    lowered = REPAIR_LOWERED;
                    return_to_front_desk = true;
                    break;
                case HOTSPOT_START_SHIP_DEALER:
                    lowered = SHIP_DEALER_LOWERED;
                    break;
                case HOTSPOT_MISSION_VENDOR:
                    lowered = MISSIONS_LOWERED;
                    break;
                case HOTSPOT_NEWS_VENDOR:
                    lowered = NEWS_LOWERED;
                    break;
                default:
                    return;
            }
            entry.lowered = true;
            var offsetBox = new global::System.Runtime.CompilerServices.StrongBox<Vector>(entry.offset);
            entry.button!.handle_message(WIN_GET_OFFSET, MsgArg.Of(offsetBox), 0);
            entry.offset = offsetBox.Value;
            ((ButtonMover)this).Begin(ANIMATION_TIME);
            ((ButtonMover)this).Add(entry.button, entry.offset, lowered);
        }

        internal void open_panel(NavBarEntry? entry)
        {
            if (((ButtonMover)this).IsActive() || ((ButtonScaler)this).IsActive())
            {
                waiting_panel = entry;
                return;
            }
            panel_entry = entry;
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);
            show_background(entry!.kind, 1.0f);
            float scale = panel_scale(entry.kind);
            ((ButtonScaler)this).Begin(ANIMATION_TIME);
            ((ButtonScaler)this).Add(background, 1.0f, scale);
        }

        public float panel_scale(int kind)
        {
            switch (kind)
            {
                case HOTSPOT_NEWS_VENDOR:
                case HOTSPOT_MISSION_VENDOR:
                case HOTSPOT_REPAIR:
                    return 0.08f;
                case HOTSPOT_START_SHIP_DEALER:
                    return 0.05f;
            }
            return 1.0f;
        }

        public void show_background(int kind, float scale)
        {
            switch (kind)
            {
                case HOTSPOT_REPAIR:
                    create_background(scale, "Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp", new Vector(0.0f, 0.0f, -1.1f));
                    break;
                case HOTSPOT_START_SHIP_DEALER:
                    create_background(scale, "Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp",
                        new Vector(0.0f, -0.086f, -1.288f));
                    break;
                case HOTSPOT_NEWS_VENDOR:
                case HOTSPOT_MISSION_VENDOR:
                    create_background(scale, "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp", new Vector(0.0f, -0.1f, -1.498f));
                    break;
            }
        }

        public virtual void ScaleDone()
        {
            destroy_background();
            if (panel_entry != null)
            {
                Vector lowered;
                switch (panel_entry.kind)
                {
                    case HOTSPOT_REPAIR:
                        lowered = REPAIR_LOWERED;
                        break;
                    case HOTSPOT_START_SHIP_DEALER:
                        lowered = SHIP_DEALER_LOWERED;
                        break;
                    case HOTSPOT_NEWS_VENDOR:
                        lowered = NEWS_LOWERED;
                        break;
                    case HOTSPOT_MISSION_VENDOR:
                        lowered = MISSIONS_LOWERED;
                        break;
                    default:
                        return;
                }
                ((ButtonMover)this).Begin(ANIMATION_TIME);
                panel_entry.lowered = false;
                ((ButtonMover)this).Add(panel_entry.button, lowered, panel_entry.offset);
                panel_entry.disabled = false;
                panel_entry.button!.handle_message(WIN_DISABLE, 0, 0);
                return;
            }

            foreach (var entry in entries)
            {
                if (entry.is_room || !entry.lowered)
                {
                    continue;
                }
                switch (entry.kind)
                {
                    case HOTSPOT_NEWS_VENDOR:
                    case HOTSPOT_MISSION_VENDOR:
                    {
                        NeuroNet_CloseWindow();
                        RoomObject? room = LocationController_GetRoom();
                        if (room != null)
                        {
                            room.activate_buttons(-1, 3, (uint)entry.kind);
                        }
                        break;
                    }
                    case HOTSPOT_REPAIR:
                    {
                        Win3D? window = Win3D_CreateWindow("NN_Repair", "NN_Repair", null, 0);
                        if (window != null)
                        {
                            Vector position = new(0.0f, 0.0f, -1.1f);
                            window.as_control()!.handle_message(WIN_VENDOR_SHOW_AT, MsgArg.Of(position), 0);
                        }
                        break;
                    }
                    case HOTSPOT_START_SHIP_DEALER:
                        SetBaseVisited(VISITED_SHIPS);
                        Win3D_CreateWindow("NN_ShipTrader", "NN_ShipTrader", null, 0);
                        swap_dealer_entries(true);
                        break;
                }
                return;
            }
        }

        public virtual void MoveDone()
        {
            if (panel_entry != null)
            {
                if (panel_entry.kind == HOTSPOT_START_SHIP_DEALER)
                {
                    swap_dealer_entries(false);
                }
                panel_entry = null;
                update_repair_entry(false);
                return;
            }

            destroy_background();
            foreach (var entry in entries)
            {
                if (!entry.is_room && entry.lowered)
                {
                    float scale = panel_scale(entry.kind);
                    show_background(entry.kind, scale);
                    ((ButtonScaler)this).Begin(ANIMATION_TIME);
                    ((ButtonScaler)this).Add(background, scale, 1.0f);
                    entry.disabled = true;
                    entry.button!.handle_message(WIN_DISABLE, 1, 0);
                    return;
                }
            }
        }

        internal void open_entry(NavBarEntry? entry)
        {
            repair_pending = false;
            RoomObject? room = LocationController_GetRoom();
            if (entry!.target != null && entry.target.behavior == HOTSPOT_VIRTUAL_ROOM)
            {
                select_entry(entry);
                return;
            }
            if (entry.location != 0 && entry.location == locationController.room)
            {
                if (virtual_room.Length == 0)
                {
                    return;
                }
                virtual_room = "";
                select_entry(entry);
                return;
            }
            if (entry.is_room && entry.location != 0 && entry.target != null)
            {
                virtual_room = "";
                if (entry.target.setVirtualRoom != null)
                {
                    virtual_room = entry.target.setVirtualRoom;
                    desk_pending = true;
                    desk_room = locationController.room;
                }
                room!.activate_buttons(-1, 3, entry.location);
                close_vendors();
                return;
            }

            switch (entry.kind)
            {
                case HOTSPOT_REPAIR:
                {
                    if (entry.lowered)
                    {
                        CloseVendor("NN_Repair");
                        open_panel(entry);
                        return;
                    }

                    NeuroNet_CloseWindow();
                    uint equipment = RoomID("Equipment");
                    if (virtual_room.Length == 0 && equipment != 0)
                    {
                        if (locationController.room == equipment)
                        {
                            lower_entry(entry);
                            return;
                        }
                        foreach (var other in entries)
                        {
                            if (other.is_room && other.location == equipment)
                            {
                                open_entry(other);
                                repair_pending = true;
                                break;
                            }
                        }
                        if (repair_pending)
                        {
                            return;
                        }
                        foreach (var other in entries)
                        {
                            if (other.is_room && other.target!.setVirtualRoom != null
                                && string.CompareOrdinal("Equipment", other.target.setVirtualRoom) == 0)
                            {
                                wait = TAB_WAIT_TIME;
                                open_entry(other);
                                repair_pending = true;
                                return;
                            }
                        }
                        return;
                    }
                    if (CRuntime.StrICmp(virtual_room, "Equipment") == 0)
                    {
                        lower_entry(entry);
                        return;
                    }
                    foreach (var other in entries)
                    {
                        if (other.is_room && other.target!.roomSwitch != null
                            && string.CompareOrdinal("Equipment", other.target.roomSwitch) == 0)
                        {
                            select_entry(other);
                            repair_pending = true;
                            break;
                        }
                    }
                    if (repair_pending)
                    {
                        return;
                    }
                    foreach (var other in entries)
                    {
                        if (other.is_room && other.target!.setVirtualRoom != null
                            && string.CompareOrdinal("Equipment", other.target.setVirtualRoom) == 0)
                        {
                            wait = TAB_WAIT_TIME;
                            open_entry(other);
                            repair_pending = true;
                            return;
                        }
                    }
                    return;
                }
                case HOTSPOT_LAUNCH:
                {
                    if (!CanLaunch() || Player_GetShipArch() == 0)
                    {
                        return;
                    }
                    ShipObject? ship = ShipObject_GetPlayer();
                    if (ship != null)
                    {
                        ship.launch();
                    }
                    else
                    {
                        Support_EndInSpaceflight();
                    }
                    NavBar_Close();
                    return;
                }
                case HOTSPOT_START_DEALER:
                    SetBaseVisited(VISITED_COMMODITIES);
                    NN_Inventory_OpenDealer(DEALER_COMMODITIES, null, 0, 0);
                    return;
                case HOTSPOT_START_SHIP_DEALER:
                    if (!entry.lowered)
                    {
                        lower_entry(entry);
                        return;
                    }
                    CloseVendor("NN_ShipTrader");
                    open_panel(entry);
                    return;
                case HOTSPOT_START_EQUIP_DEALER:
                    SetBaseVisited(VISITED_EQUIPMENT);
                    NN_Inventory_OpenDealer(DEALER_EQUIPMENT, null, 0, 0);
                    return;
                case HOTSPOT_MISSION_VENDOR:
                    if (!entry.lowered)
                    {
                        close_vendors();
                        reopen_panel();
                        lower_entry(entry);
                        return;
                    }
                    CloseVendor("NN_MissionVendor");
                    open_panel(entry);
                    return;
                case HOTSPOT_NEWS_VENDOR:
                    if (!entry.lowered)
                    {
                        close_vendors();
                        reopen_panel();
                        lower_entry(entry);
                        return;
                    }
                    CloseVendor("NN_News");
                    open_panel(entry);
                    return;
                case HOTSPOT_FRONT_DESK:
                case HOTSPOT_MOVE_RIGHT:
                case HOTSPOT_MOVE_LEFT:
                    return;
                default:
                    if (IsShown("NN_Inventory"))
                    {
                        KeyMap_SendEvent(USER_INVENTORY_CLOSE, false);
                    }
                    room!.activate_buttons(-1, 3, entry.location);
                    return;
            }
        }

        internal void move_to_entry(NavBarEntry? from, NavBarEntry? to)
        {
            ToolTip_Hide();
            chosen = to;
            if (to!.target != null)
            {
                string number = CFormat.Sprintf("%d,", to.target.stateRead);
                for (int i = 0; i < 4 && from?.target != null; i++)
                {
                    string? transition = from.target.stateTransitions[i];
                    if (transition != null && transition.StartsWith(number, global::System.StringComparison.Ordinal))
                    {
                        play_script(transition.Substring(number.Length), false, false);
                        return;
                    }
                }

                RoomObject room = locationController.get_current_room()!;
                switch (to.target.behavior)
                {
                    case HOTSPOT_START_EQUIP_DEALER:
                        NeuroNet_CloseWindow();
                        close_vendors();
                        room.skippable_move = true;
                        if (room.move_camera("Camera_Track_1", CameraDone, MsgArg.Of(this), 0))
                        {
                            Mouse_SetEnabled(false);
                            swap_dealer_entries(true);
                            return_to_front_desk = true;
                            return;
                        }
                        swap_dealer_entries(true);
                        return_to_front_desk = true;
                        break;
                    case HOTSPOT_START_DEALER:
                    case HOTSPOT_START_SHIP_DEALER:
                    {
                        if (to.target.behavior != HOTSPOT_START_SHIP_DEALER)
                        {
                            NeuroNet_CloseWindow();
                        }
                        string camera = "Camera_Wide";
                        if (virtual_room.Length != 0 && to.target.behavior == HOTSPOT_START_DEALER)
                        {
                            camera = "Camera_Trader_Wide";
                        }
                        room.skippable_move = true;
                        if (room.move_camera(camera, CameraDone, MsgArg.Of(this), 0))
                        {
                            Mouse_SetEnabled(false);
                            return_to_front_desk = true;
                            if (to.target.behavior == HOTSPOT_START_SHIP_DEALER)
                            {
                                return;
                            }
                            swap_dealer_entries(true);
                            return;
                        }
                        break;
                    }
                    case HOTSPOT_FRONT_DESK:
                    {
                        string camera = "Camera_0";
                        if (virtual_room.Length != 0)
                        {
                            if (CRuntime.StrICmp(virtual_room, "Trader") == 0)
                            {
                                camera = "Camera_Trader_Desk";
                            }
                            else if (CRuntime.StrICmp(virtual_room, "Equipment") == 0)
                            {
                                camera = "Camera_Equip_Desk";
                            }
                            else if (CRuntime.StrICmp(virtual_room, "ShipDealer") == 0)
                            {
                                camera = "Camera_Ship_Desk";
                            }
                        }
                        if (IsShown("NN_Dealer") && IsShown("NN_Inventory"))
                        {
                            KeyMap_SendEvent(USER_INVENTORY_CLOSE, false);
                        }
                        CloseVendor("NN_ShipTrader");
                        room.skippable_move = true;
                        room.stop_camera();
                        if (room.move_camera(camera, CameraDone, MsgArg.Of(this), 0))
                        {
                            Mouse_SetEnabled(false);
                            swap_dealer_entries(false);
                            return_to_front_desk = false;
                            return;
                        }
                        break;
                    }
                    case HOTSPOT_MOVE_RIGHT:
                    case HOTSPOT_MOVE_LEFT:
                        room.skippable_move = false;
                        if (room.next_camera_track(false, CameraDone, MsgArg.Of(this), 0, true))
                        {
                            return;
                        }
                        break;
                }
            }
            open_entry(chosen);
        }

        public void swap_dealer_entries(bool vendor)
        {
            NavBarEntry? front_desk = null;
            NavBarEntry? dealer = null;
            foreach (var entry in entries)
            {
                if (entry.is_room)
                {
                    continue;
                }
                if (entry.kind == HOTSPOT_FRONT_DESK)
                {
                    front_desk = entry;
                }
                else if (entry.kind == HOTSPOT_START_DEALER || entry.kind == HOTSPOT_START_SHIP_DEALER
                    || entry.kind == HOTSPOT_START_EQUIP_DEALER)
                {
                    dealer = entry;
                }
            }
            if (front_desk == null || dealer == null)
            {
                return;
            }

            Vector offset = new(0.0f, 0.0f, 0.0f);
            global::System.Runtime.CompilerServices.StrongBox<Vector> offsetBox;
            if (vendor)
            {
                if (dealer.lowered)
                {
                    dealer.lowered = false;
                    dealer.button!.handle_message(WIN_SET_OFFSET, MsgArg.Of(dealer.offset), 0);
                }
                front_desk.disabled = false;
                front_desk.button!.handle_message(WIN_DISABLE, 0, 0);
                offsetBox = new(offset);
                dealer.button!.handle_message(WIN_GET_OFFSET, MsgArg.Of(offsetBox), 0);
                offset = offsetBox.Value;
                front_desk.button.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
                dealer.disabled = true;
                dealer.button.handle_message(WIN_DISABLE, 1, 0);
            }
            else
            {
                dealer.disabled = false;
                dealer.button!.handle_message(WIN_DISABLE, 0, 0);
                offsetBox = new(offset);
                front_desk.button!.handle_message(WIN_GET_OFFSET, MsgArg.Of(offsetBox), 0);
                offset = offsetBox.Value;
                dealer.button.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
                front_desk.disabled = true;
                front_desk.button.handle_message(WIN_DISABLE, 1, 0);
            }
        }

        public void play_script(string? script, bool fade_out, bool letterbox)
        {
            if (script_playing)
            {
                return;
            }
            script_playing = true;
            RoomObject? room = locationController.get_current_room();
            ScriptSequence sequence = scriptSequences.create(room, false)!;
            sequence.add_script(script);
            sequence.set_binding_method(0);
            sequence.set_letterbox(letterbox);
            sequence.fade_out = fade_out;
            sequence.set_place_entities(true);
            sequence.set_restore_camera(false);
            sequence.set_camera_priority(1);
            sequence.set_callback(CameraDone, MsgArg.Of(this), 0);
            sequence.start();
            Mouse_SetEnabled(false);
        }

        public bool open_dealer(string? dealer, CharacterObject? character)
        {
            if (CRuntime.StrICmp(virtual_room, dealer) == 0)
            {
                return false;
            }
            foreach (var entry in entries)
            {
                if (entry.is_room && entry.target != null && entry.target.roomSwitch != null
                    && string.CompareOrdinal(dealer, entry.target.roomSwitch) == 0)
                {
                    dealer_character = character;
                    dealer_opened = true;
                    choose(entry);
                    return true;
                }
            }
            return false;
        }

        public bool open_dealer_entry(CharacterObject? character, int kind)
        {
            if (dealer_opened)
            {
                return false;
            }
            if (IsShown("NN_Dealer"))
            {
                return true;
            }
            if (kind == VENDOR_EQUIPMENT_DEALER && open_dealer("Equipment", character))
            {
                return true;
            }
            if (kind == VENDOR_TRADER && open_dealer("Trader", character))
            {
                return true;
            }
            if (kind == VENDOR_SHIP_DEALER && open_dealer("ShipDealer", character))
            {
                return true;
            }
            return false;
        }

        public void reopen_panel()
        {
            foreach (var entry in entries)
            {
                if (!entry.is_room && entry.lowered)
                {
                    switch (entry.kind)
                    {
                        case HOTSPOT_NEWS_VENDOR:
                        case HOTSPOT_MISSION_VENDOR:
                        case HOTSPOT_START_SHIP_DEALER:
                        case HOTSPOT_REPAIR:
                            open_panel(entry);
                            break;
                    }
                    return;
                }
            }
        }

        public void create_background(float scale, string? file, in Vector at)
        {
            destroy_background();
            background = create_static("ScaledBackground", file, at, null, new Vector(0.0f, 0.0f, 0.0f), false, false,
                false, true, false, false, true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
            int instance = background!.@object.get_instance();
            Transform transform = Transform.Identity;
            transform.Translation = DALib.Engine.GetTransform(instance).Translation;
            transform.Orientation.Scale(scale);
            DALib.Engine.SetTransform(instance, transform);
            DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }
    }
}
