
namespace Liberty.Client;
using static Liberty.Client.NN_Repair_cpp;

public static partial class Globals
{
    public static bool NN_Repair_IsNeeded()
    {
        if (Player_GetHullStatus() != 1.0f)
            return true;

        foreach (CollisionGroupDesc group in Player_GetCollisionGroups()!)
        {
            if (group.health != 1.0f)
                return true;
        }

        foreach (EquipDesc equip in Player_GetEquipment()!.equip)
        {
            if (equip.get_status() != 1.0f)
            {
                Archetype.Gun? gun = null;
                Archetype.ShieldGenerator? shield = null;
                if (GetEquipmentHardpointType(equip.get_arch_id(), ref gun, ref shield) != (int)HP_CARGO)
                    return true;
            }
        }
        return false;
    }
}

internal static partial class NN_Repair_cpp
{
    internal const int ROW_COUNT = 9;
    internal const float REPAIR_SCALE = 0.3f;
    internal const uint IDS_REPAIR_TIP = 0x438;
    internal const uint IDS_REPAIR = 0x427;
    internal const uint IDS_CHECK_TIP = 0x43A;
    internal const uint IDS_ITEM_NAME = 0x3F6;
    internal const uint IDS_ITEM_PRICE = 0x40E;
    internal const uint IDS_HEALTH_TIP = 0x43C;
    internal const uint IDS_LIST_TITLE = 0x4A8;
    internal const uint IDS_TOGGLE_TIP = 0x439;
    internal const uint IDS_TOTAL_COST = 0x4A9;
    internal const uint IDS_NOT_ENOUGH_CASH = 0x4AA;
    internal const uint IDS_HULL = 0x428;
    internal const uint IDS_COLLISION_GROUP = 0x429;
    internal static readonly string? BLACK_BOX = "Interface\\NeuroNet\\Inventory\\repairblackbox.3db";
    internal static readonly RGBA HEALTH_GOOD = new(75, 194, 48, 255);
    internal static readonly RGBA HEALTH_DAMAGED = new(245, 234, 38, 255);
    internal static readonly RGBA HEALTH_CRITICAL = new(255, 38, 38, 255);
    internal const uint ORDER_CONTROLS = 100;
    internal const uint ORDER_HOVER = 101;

    public enum RepairType
    {
        REPAIR_HULL = 0,
        REPAIR_GROUP = 1,
        REPAIR_EQUIPMENT = 2,
    }

    public partial class RepairItem
    {
        public RepairType type;
        public ushort id;
        public uint name;
        public int price;
        public int health;
        public string? model;
        public string? materials;
        public bool @checked;
    }

    public partial class NN_Repair : WinControl, Event.Handler
    {
        private int get_total()
        {
            int total = 0;
            foreach (RepairItem item in items)
            {
                if (item.@checked)
                    total += item.price;
            }
            return total;
        }

        private void update_total()
        {
            string text = Text.Fit(CFormat.Swprintf("%d", get_total()), 255);
            totalCost!.handle_message(TEXT_SET_TEXT, text, 0);
        }

        private void update_cash()
        {
            string text = "";
            FormatNumber(ref text, Player_GetCash(), (int)IDS_CREDITS_PREFIX);
            playerCash!.handle_message(TEXT_SET_TEXT, text, 0);
        }

        private void detach()
        {
            hide();
            Win3D_SetParent(this, null);
        }

        private void close()
        {
            detach();
            NavBar_ResumePendingEntry(false);
            Win3D_Destroy(this);
        }

        private StdVector<RepairItem> items = new(() => new RepairItem());
        private int scrollPos = 0;
        private WireButtonControl? okButton;
        private ButtonControl? cancelButton;
        private ToggleButtonControl?[] checkBoxes = new ToggleButtonControl?[9];
        private WireButtonControl?[] frames = new WireButtonControl?[9];
        private WireButtonControl?[] iconFrames = new WireButtonControl?[9];
        private StaticControl?[] smallIcons = new StaticControl?[9];
        private WireButtonControl?[] textAreas = new WireButtonControl?[9];
        private TextControl?[] itemNames = new TextControl?[9];
        private TextControl?[] itemPrices = new TextControl?[9];
        private CargoBarControl?[] damageBars = new CargoBarControl?[9];
        private UIScroll? scroll;
        private ButtonControl? toggleChecks;
        private TextControl? totalCost;
        private TextControl? okText;
        private TextControl? playerCash;
        private TextControl? notEnoughCash;
        private int selected = -1;
        private int equipmentVersion = -1;
        private int groupsVersion = -1;
        private float hullStatus = -1.0f;

        protected override void Destruct()
        {
            Event.Handler.Destruct(this);
            base.Destruct();
        }
    }

    internal static WINFACTORY<NN_Repair> factory;

    public partial class NN_Repair
    {
        public override bool setup(Win3D? parent, MsgArg param)
        {
            string name;
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);

            set_model("Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp", null);
            size.set(@object);

            okButton = create_button("RepairOkButton", "ui_execute_transaction", new Vector(0.0f, -0.204f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, false, (int)IDS_REPAIR_TIP, 0, 0);
            okButton!.handle_message(WIN_HIDE, 1, 0);
            okText = create_text("RepairText", "ButtonText", new Vector(0.0f, -0.216f, 0.0f), null, 0.265f, 0.06f, 1.5f,
                (int)IDS_REPAIR, 1, 0, false);
            okText!.handle_message(WIN_HIDE, 1, 0);
            cancelButton = create_button_control("RepairCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.22f, 0.231f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false,
                false, false, (int)IDS_CANCEL, 0, 0);

            for (int i = 0; i < ROW_COUNT; i++)
            {
                float y = 0.141f - i * 0.0282f;
                float checkY = 0.14f - i * 0.0282f;
                name = Text.Fit(CFormat.Sprintf("RepairCheckBox%d", i), 255);
                checkBoxes[i] = create_toggle_button(name, "Interface\\NeuroNet\\Inventory\\check.3db", BLACK_BOX,
                    "ui_select_item", null, new Vector(-0.215f, checkY, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false,
                    false, true, false, (int)IDS_CHECK_TIP, 0);
                name = Text.Fit(CFormat.Sprintf("RepairCheckBoxFrame%d", i), 255);
                frames[i] = create_button(name, "ui_select_item", new Vector(-0.215f, checkY, 0.0f),
                    new Vector(0.014f, 0.014f, 0.0f), false, false, 0, 0, 0);

                name = Text.Fit(CFormat.Sprintf("RepairIconFrames%d", i), 255);
                iconFrames[i] = create_button(name, "ui_select_item", new Vector(-0.176f, y, 0.0f),
                    new Vector(0.014f, 0.014f, 0.0f), false, false, 0, 0, 0);
                name = Text.Fit(CFormat.Sprintf("RepairSmallIcons%d", i), 255);
                smallIcons[i] = create_static(name, BLACK_BOX, new Vector(-0.176f, y, -1.1f), null,
                    new Vector(0.014f, 0.014f, 0.0f), false, false, false, true, false, true, true, 110, 0, false, zero);
                smallIcons[i]!.pickable = false;
                name = Text.Fit(CFormat.Sprintf("RepairTextArea%d", i), 255);
                textAreas[i] = create_button(name, "ui_select_item", new Vector(0.02f, y, 0.0f), new Vector(0.171f, 0.014f, 0.0f),
                    false, false, 0, 0, 0);

                name = Text.Fit(CFormat.Sprintf("RepairItemName%d", i), 255);
                itemNames[i] = create_text(name, "ItemName", new Vector(-0.01f, y, 0.0f), null, 0.27f, 0.03f, 1.2f,
                    (int)IDS_ITEM_NAME, 0, 0, false);
                name = Text.Fit(CFormat.Sprintf("RepairItemPrice%d", i), 255);
                itemPrices[i] = create_text(name, "ItemName", new Vector(0.136f, y, 0.0f), null, 0.105f, 0.03f, 1.2f,
                    (int)IDS_ITEM_PRICE, 2, 0, false);
                name = Text.Fit(CFormat.Sprintf("RepairItemDamage%d", i), 255);
                damageBars[i] = create_cargobar(name, "", new Vector(-0.176f, 0.13f - i * 0.0282f, 0.001f), null,
                    new Vector(0.014f, 0.002f, 0.0f), true, (int)IDS_HEALTH_TIP, colorGreen, colorGreen);
                damageBars[i]!.handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0);
            }

            scroll = create_scroll("RepairScroll", new Vector(0.19f, 0.14f, -1.0f), 0.018f, 0.23f, 0, 5, ROW_COUNT, false);
            create_text("RepairList", "PageHeader", new Vector(0.01f, 0.233f, 0.0f), null, 0.483f, 0.03f, 1.7f,
                (int)IDS_LIST_TITLE, 1, 0, false);
            toggleChecks = create_button_control("RepairToggleChecks", "Interface\\NeuroNet\\Inventory\\checktoggle.3db",
                null, "ui_select_item", null, new Vector(-0.215f, -0.13f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
                false, false, false, false, (int)IDS_TOGGLE_TIP, 0, 0);
            playerCash = create_text("RepairPlayerCash", "Normal", new Vector(0.005f, 0.192f, 0.0f), null, 0.488f, 0.03f,
                1.4f, 0, 1, 0, false);
            create_text("RepairTotalCostText", "Normal", new Vector(-0.067f, -0.13f, 0.0f), null, 0.15f, 0.03f, 1.2f,
                (int)IDS_TOTAL_COST, 0, 0, false);
            totalCost = create_text("RepairTotalCost", "Normal", new Vector(0.12f, -0.13f, 0.0f), null, 0.15f, 0.03f, 1.2f,
                0, 2, 0, false);
            notEnoughCash = create_text("RepairNotEnoughCash", "Normal", new Vector(0.005f, -0.195f, 0.0f), null, 0.488f,
                0.03f, 1.2f, (int)IDS_NOT_ENOUGH_CASH, 1, 0, false);
            notEnoughCash!.handle_message(WIN_HIDE, 1, 0);

            update_cash();
            ((Event.Handler)this).add_cancel(0);
            return base.setup(parent, param);
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            switch (message)
            {
                case WIN_MOUSE_ENTER:
                case WIN_MOUSE_LEAVE:
                    for (int row = 0; row < ROW_COUNT; row++)
                    {
                        if (arg1 == MsgArg.Of(frames[row])
                            || arg1 == MsgArg.Of(iconFrames[row])
                            || arg1 == MsgArg.Of(textAreas[row])
                            || arg1 == MsgArg.Of(checkBoxes[row]))
                        {
                            if (message == WIN_MOUSE_ENTER)
                                selected = row;
                            else if (selected == row)
                                selected = -1;
                            if (arg1 != MsgArg.Of(frames[row]))
                                frames[row]!.handle_message(message, 0, 0);
                            if (arg1 != MsgArg.Of(checkBoxes[row]))
                                checkBoxes[row]!.handle_message(message, 0, 0);
                            if (arg1 != MsgArg.Of(iconFrames[row]))
                                iconFrames[row]!.handle_message(message, 0, 0);
                            if (arg1 != MsgArg.Of(textAreas[row]))
                                textAreas[row]!.handle_message(message, 0, 0);
                            break;
                        }
                    }
                    break;

                case WIN_VENDOR_CLOSE:
                    detach();
                    Win3D_Destroy(this);
                    return 0;

                case TOGGLE_CHANGED:
                    for (int row = 0; row < ROW_COUNT; row++)
                    {
                        if (arg1 == MsgArg.Of(checkBoxes[row]))
                        {
                            uint index = (uint)(scrollPos + row);
                            if (index < (uint)items.size())
                                items[(int)index].@checked = arg2 == 0;
                        }
                    }
                    update_total();
                    break;

                case SCROLL_CHANGED:
                    if (arg1 == MsgArg.Of(scroll))
                    {
                        scrollPos = arg2.AsInt();
                        refresh();
                    }
                    break;

                case WIN_VENDOR_SHOW_AT:
                    set_offset((Vector)arg1.Ref!);
                    move_to(transform.Translation);
                    InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WINDOW_OPEN);
                    return 0;

                case WIN_CLICKED:
                    for (int row = 0; row < ROW_COUNT; row++)
                    {
                        if (arg1 == MsgArg.Of(iconFrames[row])
                            || arg1 == MsgArg.Of(textAreas[row]))
                        {
                            global::System.Runtime.CompilerServices.StrongBox<int> state = new global::System.Runtime.CompilerServices.StrongBox<int>();
                            checkBoxes[row]!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                            checkBoxes[row]!.handle_message(TOGGLE_SET_STATE, state.Value, 0);
                            handle_message(TOGGLE_CHANGED, MsgArg.Of(checkBoxes[row]), state.Value != 0 ? 0 : 1);
                            return 0;
                        }
                    }
                    if (arg1 == MsgArg.Of(okButton))
                    {
                        repair();
                        Messaging_Say(CreateID("repair_complete"), false);
                        return 0;
                    }
                    if (arg1 == MsgArg.Of(cancelButton))
                    {
                        close();
                        return 0;
                    }
                    if (arg1 == MsgArg.Of(toggleChecks))
                    {
                        foreach (RepairItem item in items)
                            item.@checked = !item.@checked;
                        refresh();
                        update_total();
                    }
                    break;
            }
            return 0;
        }

        private void build_list()
        {
            items.clear();

            float repairCost = locationController.get_current_base_data()!.get_ship_repair_cost();
            float hull = Player_GetHullStatus();
            int price = 0;
            Archetype.Ship? ship = null;
            uint shipArch = Player_GetShipArch();
            if (shipArch != 0)
            {
                ship = Archetype.GetShip(shipArch);
                if (ship != null)
                    price = FloatToInt((1.0f - hull) * ship.hitPoints * repairCost);
            }
            if (hull != 1.0f && price == 0)
                price = 1;
            if (price > 0)
                items.push_back(new RepairItem { type = RepairType.REPAIR_HULL, id = 0, name = IDS_HULL, price = price,
                    health = FloatToInt(hull * 100.0f), model = null, materials = null, @checked = true });

            foreach (CollisionGroupDesc group in Player_GetCollisionGroups()!)
            {
                if (group.health == 1.0f)
                    continue;
                uint name = IDS_COLLISION_GROUP;
                int groupPrice = 0;
                Archetype.CollisionGroup? arch = ship != null ? ship.get_group_by_id(group.id) : null;
                if (arch != null)
                {
                    name = NeuroNet_GetTypeName(arch.type);
                    groupPrice = DoubleToInt((1.0f - group.health) * (double)arch.hitPts * repairCost);
                }
                if (groupPrice == 0)
                    groupPrice = 1;
                items.push_back(new RepairItem { type = RepairType.REPAIR_GROUP, id = group.id, name = name, price = groupPrice,
                    health = FloatToInt(group.health * 100.0f), model = null, materials = null, @checked = true });
            }

            LocationMarket? market = locationController.get_market(locationController.@base);
            foreach (EquipDesc equip in Player_GetEquipment()!.equip)
            {
                Archetype.Gun? gun = null;
                Archetype.ShieldGenerator? shield = null;
                if (GetEquipmentHardpointType(equip.get_arch_id(), ref gun, ref shield) == (int)HP_CARGO)
                    continue;

                uint good = Arch2Good(equip.get_arch_id());
                uint goodPrice = (uint)FloatToInt(market!.get_price(good));
                uint unitCost = (uint)FloatToInt(goodPrice * REPAIR_SCALE);
                float cost = unitCost * (1.0f - equip.get_status()) * equip.get_count();
                Archetype.Equipment? arch = Archetype.GetEquipment(equip.get_arch_id());
                if (arch == null || arch.idsName == 0 || equip.get_status() == 1.0f)
                    continue;

                string? model;
                string? materials = null;
                Archetype_Client.CliRoot? cli = (Archetype_Client.CliRoot?)arch.cliObj;
                GoodInfo? info = GoodList.find_by_id(good);
                if (info != null)
                {
                    model = info.itemIcon;
                    if (string.IsNullOrEmpty(model))
                    {
                        model = info.shopArchetype;
                        if (cli != null && !cli.materialLibs.empty())
                            materials = cli.materialLibs[0].file;
                    }
                }
                else
                {
                    model = arch.archName;
                    if (cli != null && !cli.materialLibs.empty())
                        materials = cli.materialLibs[0].file;
                }

                int equipPrice = FloatToInt(cost);
                if (equipPrice == 0)
                    equipPrice = 1;
                items.push_back(new RepairItem { type = RepairType.REPAIR_EQUIPMENT, id = equip.get_id(), name = arch.idsName,
                    price = equipPrice, health = FloatToInt(equip.get_status() * 100.0f), model = model, materials = materials,
                    @checked = true });
            }

            scroll!.handle_message(SCROLL_SET_RANGE, 0, (uint)(items.size() - 1));
        }

        private void refresh()
        {
            string text;
            int row = 0;

            for (uint index = (uint)scrollPos; index < (uint)items.size(); index++)
            {
                RepairItem item = items[(int)index];
                itemNames[row]!.handle_message(WIN_DISABLE, 0, 0);
                itemPrices[row]!.handle_message(WIN_DISABLE, 0, 0);
                checkBoxes[row]!.handle_message(WIN_DISABLE, 0, 0);
                frames[row]!.handle_message(WIN_DISABLE, 0, 0);
                iconFrames[row]!.handle_message(WIN_DISABLE, 0, 0);
                smallIcons[row]!.handle_message(WIN_HIDE, 0, 0);
                textAreas[row]!.handle_message(WIN_DISABLE, 0, 0);
                damageBars[row]!.handle_message(WIN_HIDE, 0, 0);

                itemNames[row]!.handle_message(TEXT_SET_IDS, item.name, 0);
                text = Text.Fit(CFormat.Swprintf("%d", item.price), 255);
                itemPrices[row]!.handle_message(TEXT_SET_TEXT, text, 0);
                checkBoxes[row]!.handle_message(TOGGLE_SET_STATE, item.@checked, 0);
                if (item.model == null)
                    smallIcons[row]!.handle_message(WIN_SET_MODEL, BLACK_BOX, 0);
                else
                    smallIcons[row]!.handle_message(WIN_SET_MODEL, item.model,
                        item.materials);

                damageBars[row]!.handle_message(CARGOBAR_SET_AMOUNT, 100, item.health);
                RGBA color = item.health >= 70 ? HEALTH_GOOD : item.health >= 30 ? HEALTH_DAMAGED : HEALTH_CRITICAL;
                damageBars[row]!.handle_message(CARGOBAR_SET_COLOR, (uint)(color.r | color.g << 8 | color.b << 16 | color.a << 24), 0);

                if (++row >= ROW_COUNT)
                    break;
            }

            for (; row < ROW_COUNT; row++)
            {
                itemNames[row]!.handle_message(TEXT_SET_IDS, 0, 0);
                itemNames[row]!.handle_message(WIN_DISABLE, 1, 0);
                itemPrices[row]!.handle_message(TEXT_SET_IDS, 0, 0);
                itemPrices[row]!.handle_message(WIN_DISABLE, 1, 0);
                checkBoxes[row]!.handle_message(WIN_DISABLE, 1, 0);
                frames[row]!.handle_message(WIN_DISABLE, 1, 0);
                iconFrames[row]!.handle_message(WIN_DISABLE, 1, 0);
                textAreas[row]!.handle_message(WIN_DISABLE, 1, 0);
                damageBars[row]!.handle_message(WIN_HIDE, 1, 0);
                checkBoxes[row]!.handle_message(TOGGLE_SET_STATE, 0, 0);
                smallIcons[row]!.handle_message(WIN_HIDE, 1, 0);
            }
        }

        private void repair()
        {
            int total = get_total();
            if (Player_GetCash() < total)
                return;

            Player_ReqRemoveCash(total);
            StdList<CollisionGroupDesc> groups = Player_GetCollisionGroups()!.Clone();
            EquipDescList equipment = Player_GetEquipment()!.Clone();
            bool groupsChanged = false;
            bool equipmentChanged = false;

            foreach (RepairItem item in items)
            {
                if (!item.@checked)
                    continue;
                switch (item.type)
                {
                    case RepairType.REPAIR_HULL:
                        Player_ReqHullStatus(1.0f);
                        break;

                    case RepairType.REPAIR_GROUP:
                        foreach (ref CollisionGroupDesc group in groups)
                        {
                            if (group.id == item.id)
                            {
                                group.health = 1.0f;
                                groupsChanged = true;
                            }
                        }
                        break;

                    case RepairType.REPAIR_EQUIPMENT:
                        foreach (EquipDesc equip in equipment.equip)
                        {
                            if (equip.get_id() == item.id)
                            {
                                equip.set_status(1.0f);
                                equipmentChanged = true;
                            }
                        }
                        break;
                }
            }

            if (groupsChanged)
                Player_ReqCollisionGroups(groups);
            if (equipmentChanged)
                Player_ReqEquipment(equipment);
            update_cash();
        }

        public override void draw()
        {
            if (NeuroNet_IsUnavailable())
                return;

            int total = get_total();
            if (total == 0)
            {
                notEnoughCash!.handle_message(WIN_HIDE, 1, 0);
                okButton!.handle_message(WIN_HIDE, 1, 0);
                okText!.handle_message(WIN_HIDE, 1, 0);
            }
            else
            {
                bool notEnough = total > Player_GetCash();
                notEnoughCash!.handle_message(WIN_HIDE, !notEnough, 0);
                okButton!.handle_message(WIN_HIDE, notEnough, 0);
                okText!.handle_message(WIN_HIDE, notEnough, 0);
            }

            for (Win3D? window = child; window != null; window = window.next)
            {
                window.zOrder = ORDER_CONTROLS;
                if (selected >= 0)
                {
                    WinControl? control = window.as_control();
                    if (control == frames[selected] || control == iconFrames[selected] || control == textAreas[selected])
                        window.zOrder = ORDER_HOVER;
                }
            }

            WireControls_ShareSides(iconFrames, ROW_COUNT);
            WireControls_ShareSides(textAreas, ROW_COUNT);
            WireControls_ShareSides(frames, ROW_COUNT);
            base.draw();
        }

        public override void update()
        {
            if (locationController.@base == 0)
            {
                Win3D_Destroy(this);
                return;
            }

            base.update();
            if (equipmentVersion != Player_GetEquipmentVersion() || groupsVersion != Player_GetCollisionGroupsVersion()
                || Player_GetHullStatus() != hullStatus)
            {
                equipmentVersion = Player_GetEquipmentVersion();
                groupsVersion = Player_GetCollisionGroupsVersion();
                hullStatus = Player_GetHullStatus();
                build_list();
                refresh();
                update_total();
                update_cash();
            }
        }

        public virtual bool handle(int @event)
        {
            if (@event == USER_STACKABLE_CANCEL)
            {
                close();
                return true;
            }
            return false;
        }
    }
}
