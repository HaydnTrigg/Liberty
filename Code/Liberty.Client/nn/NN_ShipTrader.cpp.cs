
using System.Collections.Generic;
using System.Linq;

namespace Liberty.Client;
using static Liberty.Client.NN_ShipTrader_cpp;

internal static partial class NN_ShipTrader_cpp
{
    internal const int PACKAGE_COUNT = 3;
    internal static uint[] SHIP_CLASS_NAMES = new uint[] { 923, 924, 925, 926 };
    internal const uint IDS_BUY_TIP = 0x325;
    internal const uint IDS_BUY = 0x39A;
    internal const uint IDS_TITLE = 0x460;
    internal const uint IDS_CURRENT_SHIP = 0x62E;
    internal const uint IDS_WELCOME_HELP = 0x485;
    internal const uint IDS_WELCOME = 0x477;
    internal const uint IDS_SHIP_DEALER = 0x48D;
    internal const uint IDS_NOT_ENOUGH_MONEY = 0x49A;
    internal const uint IDS_LEVEL_NEEDED = 0x61B;
    internal const uint IDS_RANK_TOO_LOW = 0x61C;
    internal static readonly Vector VIEW_YPR = new(162.581f, -71.6442f, 0.0f);
    internal const int CHOSEN_OWN_SHIP = -2;

    public enum PackageState
    {
        PACKAGE_FOR_SALE = 0,
        PACKAGE_LEVEL_TOO_LOW = 1,
        PACKAGE_RANK_TOO_LOW = 2,
    }

    public partial class Package
    {
        public uint good = 0;
        public GoodInfo? info;
        public int price = 0;
        public int shipClass = 0;
        public int state = (int)PackageState.PACKAGE_FOR_SALE;
        public int level = 0;
        public string? model;
        public int name = 0;
        public int index = 0;
    }

    public partial class NN_ShipTrader : WinControl, Event.Handler
    {
        private void close()
        {
            NavBar_ResumePendingEntry(false);
            NavBar_RestoreEntries();
            Win3D_Destroy(this);
        }

        private void buy(int package)
        {
            Win3D_Destroy(this);
            NavBar_ShowInventoryItem(package);
        }

        private int find_package(WinControl? control)
        {
            for (int i = 0; i < count; i++)
            {
                if (control == buttons[i]
                    || control == texts[i])
                    return i;
            }
            return -1;
        }

        private ButtonControl? closeButton;
        private WireButtonControl?[] buttons = new WireButtonControl?[3];
        private WireButtonControl?[] texts = new WireButtonControl?[3];
        private StaticControl?[] models = new StaticControl?[3];
        private TextControl?[] names = new TextControl?[3];
        private TextControl?[] priceTexts = new TextControl?[3];
        private TextControl?[] classTexts = new TextControl?[3];
        private ShipViewControl? view;
        private RichTextWin? facts;
        private RichTextWin? stats;
        private RichTextWin? values;
        private WireButtonControl? buyButton;
        private TextControl? viewName;
        private TextControl? viewClass;
        private TextControl? buyText;
        private TextControl? cash;
        private TextControl? welcome;
        private StaticControl? welcomeLine;
        private TextControl? welcomeHelp;
        private TextControl? errorHelp;
        private int money = 0;
        private Package[] packages = Arrays.New<Package>(3);
        private int count = 0;
        private int chosen = -1;
        private int lit = -1;
        private WireButtonControl? ownShipButton;
        private WireButtonControl? ownShipFrame;
        private StaticControl? ownShipModel;
        private bool dragStart = true;
        private int ownShipClass = 0;
        private float rankAllowed = 0.0f;
        private uint shownLevel = 0;

        protected override void Destruct()
        {
            Event.Handler.Destruct(this);
            base.Destruct();
        }
    }

    public partial class NN_ShipTrader
    {
        public override bool setup(Win3D? parent, object? param)
        {
            string name;
            string buffer = "";
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);

            LocationMarket? market = locationController.get_market(locationController.@base);
            List<LocationMarketGood> list = [];
            count = market!.find_goods(list, GoodInfo.SHIP);
            if (count == 0)
                return false;
            lit = -1;
            chosen = -1;
            dragStart = true;
            set_model("Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp", null);
            size = new WinSize(0.66f, 0.64f, 0.0f);
            mouseAreaOffset = new Vector(0.64f, -0.27f, 0.0f);
            closeButton = create_button_control("ShipTraderCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db",
                null, "ui_select_item", null, new Vector(1.25f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false,
                false, (int)IDS_CANCEL, 0, 0);

            if (count > PACKAGE_COUNT)
                count = PACKAGE_COUNT;
            for (int i = 0; i < count; i++)
            {
                Package package = packages[i];
                int ids = 0;
                int price = 0;
                package.index = i;
                package.good = list[i].info.goodID;
                package.info = GoodList.find_by_id(package.good);
                package.shipClass = 0;
                GoodInfo? hull = package.info != null ? GoodList.find_by_id(package.info.hullGoodID) : null;
                if (hull != null)
                {
                    Archetype.Ship? ship = Archetype.GetShip(hull.shipGoodID);
                    package.shipClass = (int)ship!.shipClass;
                    if (package.shipClass < 0 || package.shipClass >= 4)
                        package.shipClass = 0;
                    ids = (int)ship.idsName;
                    price = FloatToInt(market.get_price(hull.goodID));
                    foreach (EquipDesc part in package.info!.loadout.equip)
                    {
                        uint good = Arch2Good(part.get_arch_id());
                        if (!IsNullID(good))
                        {
                            int value = FloatToInt(market.get_price(good) * part.get_status());
                            price += value * part.get_count();
                        }
                    }

                    GoodInfoList? goodList = GoodList_get();
                    if (goodList != null)
                    {
                        GoodInfo? shipGood = goodList.find_by_ship_arch(hull.shipGoodID);
                        if (shipGood != null)
                        {
                            name = $"ShipTraderShipMesh{i}";
                            models[i] = create_static(name, shipGood.itemIcon, new Vector(0.277f, 0.13f - i * 0.068f, -1.288f),
                                null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, 80);
                            models[i]!.pickable = false;
                            package.model = shipGood.itemIcon;
                        }
                    }
                }

                float dy = i * 0.068f;
                name = $"ShipTraderShipNameIconFrame{i}";
                texts[i] = create_button(name, "ui_select_item", new Vector(0.916f, -0.2f - dy, 0.0f),
                    new Vector(0.035f, 0.0335f, 0.0f), false, 0, 0, 0);
                name = $"ShipTraderShipNameFrame{i}";
                buttons[i] = create_button(name, "ui_select_item", new Vector(1.098f, -0.2f - dy, 0.0f),
                    new Vector(0.138f, 0.034f, 0.0f), false, 0, 0, 0);
                name = $"ShipTraderShipName{i}";
                names[i] = create_text(name, "ItemName", new Vector(0.97f, -0.167f - dy, 0.0f), null, 0.264f, 0.03f, ids, 0, 0, true);
                package.name = ids;
                name = $"ShipTraderShipClass{i}";
                classTexts[i] = create_text(name, "ItemName", new Vector(0.97f, -0.195f - dy, 0.0f), null, 0.15f, 0.03f,
                    (int)SHIP_CLASS_NAMES[package.shipClass], 0, 0, true);
                name = $"ShipTraderShipPrice{i}";
                priceTexts[i] = create_text(name, "ItemName", new Vector(1.078f, -0.195f - dy, 0.0f), null, 0.153f, 0.03f,
                    ids, 2, 0, true);
                FormatNumber(ref buffer, price, -1);
                priceTexts[i]!.replace_text(buffer);
                package.price = price;
            }

            view = create_ship_view("ShipTrader3DShip", zero, new Vector(0.005f, 0.078f, -1.288f), zero,
                new Vector(0.18f, -0.162f, 0.0f), null, new RGBA(12, 220, 255, 255), new RGBA(255, 255, 255, 255));
            viewName = create_text("ShipTraderViewName", "PageHeader", new Vector(0.647f, -0.031f, 0.0f), null, 0.367f,
                0.03f, 0, 1, 0, false);
            viewClass = create_text("ShipTraderViewClass", "SubHeader", new Vector(0.647f, -0.07f, 0.0f), null, 0.367f,
                0.03f, 0, 1, 0, false);
            buyButton = create_button("ShipTraderBuyButton", "ui_select_item", new Vector(0.642f, -0.472f, 0.0f),
                new Vector(0.15f, 0.026f, 0.0f), false, (int)IDS_BUY_TIP, 0, 0);
            buyText = create_text("ShipTraderBuytext", "ButtonText", new Vector(0.64f, -0.465f, 0.0f), null, 0.198f, 0.03f,
                (int)IDS_BUY, 1, 0, false);
            facts = create_rich_text("ShipInfoCard_Facts", 0.4f, 0.2f, new Vector(-0.42f, -0.164f, -1.0f), true);
            stats = create_rich_text("ShipInfoCard_Stats", 0.24f, 0.2f, new Vector(0.01f, -0.164f, -1.0f), true);
            values = create_rich_text("ShipInfoCard_Values", 0.14f, 0.2f, new Vector(0.27f, -0.164f, -1.0f), true);
            cash = create_text("PlayerCash", "Normal", new Vector(0.23f, -0.137f, 0.0f), null, 0.413f, 0.03f, 0, 1,
                0, false);
            FormatNumber(ref buffer, Player_GetCash(), (int)IDS_CREDITS_PREFIX);
            cash!.replace_text(buffer);
            create_text("ShipTraderTitle", "PageHeader", new Vector(1.07f, -0.085f, 0.0f), null, 0.422f, 0.03f, (int)IDS_TITLE, 1, 0, false);

            ownShipButton = null;
            ownShipFrame = null;
            uint arch = Player_GetShipArch();
            if (arch != 0)
            {
                create_text("ShipTraderCurrentShipText", "PageHeader", new Vector(0.235f, -0.085f, 0.0f), null, 0.41f,
                    0.03f, (int)IDS_CURRENT_SHIP, 1, 0, false);
                Archetype.Ship? ship = Archetype.GetShip(arch);
                if (ship != null)
                {
                    GoodInfoList? goodList = GoodList_get();
                    if (goodList != null)
                    {
                        GoodInfo? shipGood = goodList.find_by_ship_arch(arch);
                        if (shipGood != null)
                        {
                            ownShipModel = create_static("ShipTraderCurrentShipMesh", shipGood.itemIcon,
                                new Vector(-0.557f, 0.13f, -1.288f), null, new Vector(0.035f, 0.041f, 0.0f), false, false,
                                false, true, true, true, 80);
                            ownShipModel!.pickable = false;
                        }
                    }
                    ownShipButton = create_button("ShipTraderCurrentShip", "ui_item_select", new Vector(0.082f, -0.2f, 0.0f),
                        new Vector(0.035f, 0.0335f, 0.0f), false, 0, 0, 0);
                    ownShipFrame = create_button("ShipTraderCurrentShipFrame", "ui_item_select",
                        new Vector(0.264f, -0.2f, 0.0f), new Vector(0.138f, 0.034f, 0.0f), false, 0, 0, 0);
                    create_text("ShipTraderCurrentShipName", "ItemName", new Vector(0.135f, -0.167f, 0.0f), null, 0.26f,
                        0.03f, (int)ship.idsName, 0, 0, true);
                    ownShipClass = (int)ship.shipClass;
                    if (ownShipClass < 0 || ownShipClass >= 4)
                        ownShipClass = 0;
                    create_text("ShipTraderCurrentShipClass", "ItemName", new Vector(0.135f, -0.198f, 0.0f), null, 0.146f,
                        0.03f, (int)SHIP_CLASS_NAMES[ownShipClass], 0, 0, true);
                    int value = Inventory_GetShipValue(arch);
                    TextControl? text = create_text("ShipTraderCurrentShipPrice", "ItemName", new Vector(0.258f, -0.198f, 0.0f),
                        null, 0.14f, 0.03f, 1, 2, 0, true);
                    FormatNumber(ref buffer, value, -1);
                    text!.replace_text(buffer);
                }
            }
            view!.hide();
            buyButton!.hide();
            buyText!.hide();
            viewName!.hide();
            viewClass!.hide();

            welcome = create_text("WelcomeText", "SubHeader", new Vector(0.645f, -0.061f, 0.0f), null, 0.37f, 0.06f, 0, 1, 0, false);
            welcome!.block!.set_wrap(true);
            welcomeLine = create_static("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
                new Vector(0.0f, 0.159f, -1.288f), null, zero, false, false, false, true, false, false, 0);
            welcomeHelp = create_text("WelcomeHelp", "Normal", new Vector(0.657f, -0.217f, 0.0f), null, 0.35f, 0.06f, (int)IDS_WELCOME_HELP, 0, 0, false);
            welcomeHelp!.block!.set_wrap(true);
            uint baseName = locationController.get_base_name();
            if (baseName != 0)
            {
                string dealer = "";
                string @base = "";
                string format = "";
                if (LoadResourceString(IDS_SHIP_DEALER, ref dealer, 64) == 0)
                    dealer = "";
                if (LoadResourceString(baseName, ref @base, 64) == 0)
                    @base = "";
                LoadResourceString(IDS_WELCOME, ref format, 63);
                buffer = ResourceFormat.FormatWide(format, @base, dealer);
                buffer = buffer.ToUpperInvariant();
                welcome.replace_text(buffer);
            }
            errorHelp = create_text("ErrorHelp", "Normal", new Vector(0.657f, -0.438f, 0.0f), null, 0.37f, 0.06f, (int)IDS_NOT_ENOUGH_MONEY, 0, 0, false);
            errorHelp!.hide();
            errorHelp.block!.set_wrap(true);
            RGBA white = new RGBA(255, 255, 255, 255);
            errorHelp.set_custom_color(white, true);

            money = Player_GetCash();
            money += Inventory_GetItemsValue(Player_GetEquipment()!, 0, null);
            money += Inventory_GetShipValue(Player_GetShipArch());
            zOrder = 100;
            set_offset(new Vector(-0.64f, 0.33f, -1.288f));
            move_to(transform.Translation);
            rankAllowed = NN_Inventory_GetBaseFeeling();
            if (global::Liberty.Game.Common.Globals.SinglePlayer())
                Player_ReqRankLevel();
            update_packages();
            ((Event.Handler)this).add_cancel();
            return base.setup(parent, param);
        }

        public override void close_vendor()
        {
            close();
        }

        public override bool handle_message(uint message, WinControl? sender, int value)
        {
            switch (message)
            {
                case WIN_MOUSE_ENTER:
                case WIN_MOUSE_LEAVE:
                {
                    if (sender == ownShipButton)
                    {
                        ownShipFrame!.handle_message(message, null, 0);
                        return false;
                    }
                    if (sender == ownShipFrame)
                    {
                        ownShipButton!.handle_message(message, null, 0);
                        return false;
                    }
                    int i = find_package(sender);
                    if (i >= 0)
                    {
                        if (sender != buttons[i])
                            buttons[i]!.handle_message(message, null, 0);
                        if (sender != texts[i])
                            texts[i]!.handle_message(message, null, 0);
                        lit = message == WIN_MOUSE_ENTER ? i : -1;
                    }
                    return false;
                }

                case WIN_DOUBLE_CLICKED:
                {
                    int i = find_package(sender);
                    if (i < 0 || packages[i].price > money || packages[i].state != (int)PackageState.PACKAGE_FOR_SALE)
                        return false;
                    int package = packages[i].index;
                    NavBar_ResumePendingEntry(false);
                    NavBar_RestoreEntries();
                    buy(package);
                    return true;
                }

                case WIN_CLICKED:
                {
                    if (sender == closeButton)
                    {
                        close();
                        return true;
                    }
                    if (sender == buyButton)
                    {
                        buy(packages[chosen].index);
                        return true;
                    }
                    int i = find_package(sender);
                    if (i >= 0)
                    {
                        choose(i);
                        return true;
                    }
                    if (sender == ownShipButton
                        || sender == ownShipFrame)
                    {
                        choose(CHOSEN_OWN_SHIP);
                        return true;
                    }
                    return false;
                }
            }
            return false;
        }

        public override bool on_key(int key, in WinKey state)
        {
            if (state.down && key == VK_ESCAPE)
                close();
            return false;
        }

        private void choose(int index)
        {
            chosen = index;
            for (int i = 0; i < count; i++)
            {
                bool selected = i == index;
                buttons[i]!.set_selected(selected);
                texts[i]!.set_selected(selected);
            }
            if (chosen == CHOSEN_OWN_SHIP)
            {
                ownShipButton!.set_selected(true);
                ownShipFrame!.set_selected(true);
            }
            else if (ownShipButton != null)
            {
                ownShipButton.set_selected(false);
                ownShipFrame!.set_selected(false);
            }
            view!.show();
            buyButton!.show();
            buyText!.show();
            viewName!.show();
            viewClass!.show();
            welcome!.hide();
            welcomeLine!.hide();
            welcomeHelp!.hide();

            uint[] infocards = new uint[] { 0, 0, 0 };
            Archetype.Ship? ship = null;
            if (chosen != CHOSEN_OWN_SHIP)
            {
                GoodInfo? info = packages[index].info;
                GoodInfo? hull = info != null ? GoodList.find_by_id(info.hullGoodID) : null;
                if (hull != null)
                {
                    ship = Archetype.GetShip(hull.shipGoodID);
                    view.set_ship(ship!.archID.id, true, false);
                    view.set_equipment(info!.loadout);
                    viewName.replace_text_ids(ship.idsName);
                    viewClass.replace_text_ids(SHIP_CLASS_NAMES[packages[index].shipClass]);
                }
            }
            else
            {
                ship = Archetype.GetShip(Player_GetShipArch());
                view.set_ship(ship!.archID.id, true, false);
                view.set_equipment(Player_GetEquipment());
                viewName.replace_text_ids(ship.idsName);
                viewClass.replace_text_ids(SHIP_CLASS_NAMES[ownShipClass]);
            }
            if (ship != null)
            {
                infocards[0] = ship.idsInfo1;
                infocards[1] = ship.idsInfo2;
                infocards[2] = ship.idsInfo3;
            }

            RichTextWin?[] parts = new RichTextWin?[] { facts, stats, values };
            for (int i = 0; i < 3; i++)
            {
                RenderDisplayList list = new();
                list.nodes.Add(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
                RichText_ReadInfocard(infocards[i], list);
                parts[i]!.set_scroll(0, 0);
                parts[i]!.clear();
                parts[i]!.append(list);
                if (i > 0)
                    parts[i]!.set_auto_scroll_bar(false);
                list.Delete();
            }
            view.set_ypr(VIEW_YPR);
            view.set_drag_ypr(VIEW_YPR);

            if (chosen == CHOSEN_OWN_SHIP)
            {
                buyButton.hide();
                buyText.hide();
                errorHelp!.hide();
                return;
            }
            Package package = packages[chosen];
            if (package.state == (int)PackageState.PACKAGE_LEVEL_TOO_LOW)
            {
                string format = "";
                LoadResourceString(IDS_LEVEL_NEEDED, ref format, 4096);
                errorHelp!.replace_text(ResourceFormat.FormatWide(format, package.level));
            }
            else if (package.state == (int)PackageState.PACKAGE_RANK_TOO_LOW)
            {
                errorHelp!.replace_text_ids(IDS_RANK_TOO_LOW);
            }
            else if (package.price > money)
            {
                errorHelp!.replace_text_ids(IDS_NOT_ENOUGH_MONEY);
            }
            else
            {
                errorHelp!.hide();
                buyButton.show();
                buyText.show();
                return;
            }
            errorHelp.show();
            buyButton.hide();
            buyText.hide();
        }

        public override void draw()
        {
            for (Win3D? window = child; window != null; window = window.next)
            {
                window.zOrder = 0;
                if (lit >= 0)
                {
                    WinControl? control = window.as_control();
                    if (control == buttons[lit] || control == texts[lit])
                        window.zOrder = 1;
                }
                if (chosen >= 0)
                {
                    WinControl? control = window.as_control();
                    if (control == buttons[chosen] || control == texts[chosen])
                        window.zOrder = 2;
                }
            }
            WireControls_ShareSides(buttons, count);
            WireControls_ShareSides(texts, count);
            base.draw();

            if (view!.hit_test(Win3D_GetMousePosition()))
            {
                if ((mouseButtons & 3) != 0)
                {
                    view.drag(dragStart);
                    dragStart = false;
                }
                else
                {
                    dragStart = true;
                }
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

        public override void update()
        {
            base.update();
            if (Player_GetRankLevel() != shownLevel)
                update_packages();
        }

        private void update_packages()
        {
            int level = (int)Player_GetRankLevel();
            shownLevel = (uint)level;
            LocationMarket? market = locationController.get_market(locationController.@base);
            int chosenIndex = chosen >= 0 ? packages[chosen].index : -1;
            for (int i = 0; i < count; i++)
            {
                Package package = packages[i];
                package.state = (int)PackageState.PACKAGE_FOR_SALE;
                float rep = market!.get_rep(package.good);
                float rank = market.get_rank(package.good);
                package.level = FloatToInt(rep);
                if (level >= 0 && level < 999 && level < rep)
                {
                    if (global::Liberty.Game.Common.Globals.SinglePlayer())
                        package.state = (int)PackageState.PACKAGE_LEVEL_TOO_LOW;
                }
                else if (rank > rankAllowed)
                {
                    package.state = (int)PackageState.PACKAGE_RANK_TOO_LOW;
                }
            }

            Package[] sorted = [.. packages.Take(count).OrderBy(package => package.state)];
            sorted.CopyTo(packages, 0);

            for (int i = 0; i < count; i++)
            {
                Package package = packages[i];
                string buffer = "";
                if (models[i] != null)
                    models[i]!.set_model(package.model, null);
                names[i]!.replace_text_ids((uint)package.name);
                classTexts[i]!.replace_text_ids(SHIP_CLASS_NAMES[package.shipClass]);
                FormatNumber(ref buffer, package.price, -1);
                priceTexts[i]!.replace_text(buffer);

                bool grey = package.state != (int)PackageState.PACKAGE_FOR_SALE;
                RGBA dark = new RGBA(0x80, 0x80, 0x80, 0xFF);
                buttons[i]!.set_custom_color(dark, grey);
                texts[i]!.set_custom_color(dark, grey);
                RGBA light = new RGBA(0xC0, 0xC0, 0xC0, 0xFF);
                names[i]!.set_custom_color(light, grey);
                classTexts[i]!.set_custom_color(light, grey);
                priceTexts[i]!.set_custom_color(light, grey);
            }

            for (int i = 0; i < count && chosenIndex >= 0; i++)
            {
                if (packages[i].index == chosenIndex)
                {
                    choose(i);
                    break;
                }
            }
        }
    }
}
