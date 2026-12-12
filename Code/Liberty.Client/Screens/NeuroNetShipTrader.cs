using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetShipTrader : WindowControl, Event.IHandler
{
    private void Close()
    {
        NavBar.ResumePendingEntry(false);
        NavBar.RestoreEntries();
        WindowManager.Destroy(this);
    }

    private void Buy(int package)
    {
        WindowManager.Destroy(this);
        NavBar.ShowInventoryItem(package);
    }

    private int FindPackage(WindowControl? control)
    {
        for (int packageIndex = 0; packageIndex < _shownPackageCount; packageIndex++)
        {
            if (control == _nameFrames[packageIndex]
                || control == _iconFrames[packageIndex])
                return packageIndex;
        }
        return -1;
    }

    private ButtonControl? _closeButton;
    private WireButtonControl?[] _nameFrames = new WireButtonControl?[3];
    private WireButtonControl?[] _iconFrames = new WireButtonControl?[3];
    private StaticControl?[] _shipIcons = new StaticControl?[3];
    private TextControl?[] _names = new TextControl?[3];
    private TextControl?[] _priceTexts = new TextControl?[3];
    private TextControl?[] _classTexts = new TextControl?[3];
    private ShipViewControl? _shipView;
    private RichTextWindow? _facts;
    private RichTextWindow? _statistics;
    private RichTextWindow? _values;
    private WireButtonControl? _buyButton;
    private TextControl? _viewName;
    private TextControl? _viewClass;
    private TextControl? _buyText;
    private TextControl? _cash;
    private TextControl? _welcome;
    private StaticControl? _welcomeLine;
    private TextControl? _welcomeHelp;
    private TextControl? _errorHelp;
    private int _spendableMoney = 0;
    private Package[] _packages = Arrays.New<Package>(3);
    private int _shownPackageCount = 0;
    private int _chosenPackage = -1;
    private int _hoveredPackage = -1;
    private WireButtonControl? _ownShipButton;
    private WireButtonControl? _ownShipFrame;
    private StaticControl? _ownShipModel;
    private bool _startNextDrag = true;
    private int _ownShipClass = 0;
    private float _baseFeeling = 0.0f;
    private uint _shownLevel = 0;

    protected override void Destruct()
    {
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        string name;
        string buffer = "";
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);

        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        List<LocationMarketGood> shipGoods = [];
        _shownPackageCount = market!.FindGoods(shipGoods, GoodInfo.Ship);
        if (_shownPackageCount == 0)
            return false;
        _hoveredPackage = -1;
        _chosenPackage = -1;
        _startNextDrag = true;
        SetModel("Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp", null);
        Size = new WindowSize(0.66f, 0.64f, 0.0f);
        MouseAreaOffset = new Vector(0.64f, -0.27f, 0.0f);
        _closeButton = CreateButtonControl("ShipTraderCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db",
            null, "ui_select_item", null, new Vector(1.25f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false,
            false, (int)ResourceStrings.IdsCancel, 0, 0);

        if (_shownPackageCount > PackageCount)
            _shownPackageCount = PackageCount;
        for (int packageIndex = 0; packageIndex < _shownPackageCount; packageIndex++)
        {
            Package package = _packages[packageIndex];
            int idsName = 0;
            int price = 0;
            package.MarketIndex = packageIndex;
            package.GoodId = shipGoods[packageIndex].Entry.GoodId;
            package.Info = GoodList.FindById(package.GoodId);
            package.ShipClass = 0;
            GoodInfo? hull = package.Info != null ? GoodList.FindById(package.Info.HullGoodId) : null;
            if (hull != null)
            {
                Archetype.Ship? ship = Archetype.GetShip(hull.ShipArchetypeId);
                package.ShipClass = (int)ship!.ShipClass;
                if (package.ShipClass < 0 || package.ShipClass >= 4)
                    package.ShipClass = 0;
                idsName = (int)ship.IdsName;
                price = FloatToInt(market.GetPrice(hull.GoodId));
                foreach (EquipmentItem part in package.Info!.Loadout.Equip)
                {
                    uint good = GoodList.GetGoodId(part.GetArchetypeId());
                    if (!NicknameId.IsNull(good))
                    {
                        int value = FloatToInt(market.GetPrice(good) * part.GetStatus());
                        price += value * part.GetCount();
                    }
                }

                GoodInfoList? goodList = GoodList.Get();
                if (goodList != null)
                {
                    GoodInfo? shipGood = goodList.FindByShipArchetype(hull.ShipArchetypeId);
                    if (shipGood != null)
                    {
                        name = $"ShipTraderShipMesh{packageIndex}";
                        _shipIcons[packageIndex] = CreateStatic(name, shipGood.ItemIcon, new Vector(0.277f, 0.13f - packageIndex * 0.068f, -1.288f),
                            null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, 80);
                        _shipIcons[packageIndex]!.Pickable = false;
                        package.IconModel = shipGood.ItemIcon;
                    }
                }
            }

            float rowOffset = packageIndex * 0.068f;
            name = $"ShipTraderShipNameIconFrame{packageIndex}";
            _iconFrames[packageIndex] = CreateButton(name, "ui_select_item", new Vector(0.916f, -0.2f - rowOffset, 0.0f),
                new Vector(0.035f, 0.0335f, 0.0f), false, 0, 0, 0);
            name = $"ShipTraderShipNameFrame{packageIndex}";
            _nameFrames[packageIndex] = CreateButton(name, "ui_select_item", new Vector(1.098f, -0.2f - rowOffset, 0.0f),
                new Vector(0.138f, 0.034f, 0.0f), false, 0, 0, 0);
            name = $"ShipTraderShipName{packageIndex}";
            _names[packageIndex] = CreateText(name, "ItemName", new Vector(0.97f, -0.167f - rowOffset, 0.0f), null, 0.264f, 0.03f, idsName, 0, 0, true);
            package.IdsName = idsName;
            name = $"ShipTraderShipClass{packageIndex}";
            _classTexts[packageIndex] = CreateText(name, "ItemName", new Vector(0.97f, -0.195f - rowOffset, 0.0f), null, 0.15f, 0.03f,
                (int)s_shipClassNames[package.ShipClass], 0, 0, true);
            name = $"ShipTraderShipPrice{packageIndex}";
            _priceTexts[packageIndex] = CreateText(name, "ItemName", new Vector(1.078f, -0.195f - rowOffset, 0.0f), null, 0.153f, 0.03f,
                idsName, 2, 0, true);
            NeuroNetInventory.FormatNumber(ref buffer, price, -1);
            _priceTexts[packageIndex]!.ReplaceText(buffer);
            package.Price = price;
        }

        _shipView = CreateShipView("ShipTrader3DShip", zero, new Vector(0.005f, 0.078f, -1.288f), zero,
            new Vector(0.18f, -0.162f, 0.0f), null, new Rgba(12, 220, 255, 255), new Rgba(255, 255, 255, 255));
        _viewName = CreateText("ShipTraderViewName", "PageHeader", new Vector(0.647f, -0.031f, 0.0f), null, 0.367f,
            0.03f, 0, 1, 0, false);
        _viewClass = CreateText("ShipTraderViewClass", "SubHeader", new Vector(0.647f, -0.07f, 0.0f), null, 0.367f,
            0.03f, 0, 1, 0, false);
        _buyButton = CreateButton("ShipTraderBuyButton", "ui_select_item", new Vector(0.642f, -0.472f, 0.0f),
            new Vector(0.15f, 0.026f, 0.0f), false, (int)IdsBuyTip, 0, 0);
        _buyText = CreateText("ShipTraderBuytext", "ButtonText", new Vector(0.64f, -0.465f, 0.0f), null, 0.198f, 0.03f,
            (int)IdsBuy, 1, 0, false);
        _facts = CreateRichText("ShipInfoCard_Facts", 0.4f, 0.2f, new Vector(-0.42f, -0.164f, -1.0f), true);
        _statistics = CreateRichText("ShipInfoCard_Stats", 0.24f, 0.2f, new Vector(0.01f, -0.164f, -1.0f), true);
        _values = CreateRichText("ShipInfoCard_Values", 0.14f, 0.2f, new Vector(0.27f, -0.164f, -1.0f), true);
        _cash = CreateText("PlayerCash", "Normal", new Vector(0.23f, -0.137f, 0.0f), null, 0.413f, 0.03f, 0, 1,
            0, false);
        NeuroNetInventory.FormatNumber(ref buffer, Player.GetCash(), (int)ResourceStrings.IdsCreditsPrefix);
        _cash!.ReplaceText(buffer);
        CreateText("ShipTraderTitle", "PageHeader", new Vector(1.07f, -0.085f, 0.0f), null, 0.422f, 0.03f, (int)IdsTitle, 1, 0, false);

        _ownShipButton = null;
        _ownShipFrame = null;
        uint shipArchetypeId = Player.GetShipArchetype();
        if (shipArchetypeId != 0)
        {
            CreateText("ShipTraderCurrentShipText", "PageHeader", new Vector(0.235f, -0.085f, 0.0f), null, 0.41f,
                0.03f, (int)IdsCurrentShip, 1, 0, false);
            Archetype.Ship? ship = Archetype.GetShip(shipArchetypeId);
            if (ship != null)
            {
                GoodInfoList? goodList = GoodList.Get();
                if (goodList != null)
                {
                    GoodInfo? shipGood = goodList.FindByShipArchetype(shipArchetypeId);
                    if (shipGood != null)
                    {
                        _ownShipModel = CreateStatic("ShipTraderCurrentShipMesh", shipGood.ItemIcon,
                            new Vector(-0.557f, 0.13f, -1.288f), null, new Vector(0.035f, 0.041f, 0.0f), false, false,
                            false, true, true, true, 80);
                        _ownShipModel!.Pickable = false;
                    }
                }
                _ownShipButton = CreateButton("ShipTraderCurrentShip", "ui_item_select", new Vector(0.082f, -0.2f, 0.0f),
                    new Vector(0.035f, 0.0335f, 0.0f), false, 0, 0, 0);
                _ownShipFrame = CreateButton("ShipTraderCurrentShipFrame", "ui_item_select",
                    new Vector(0.264f, -0.2f, 0.0f), new Vector(0.138f, 0.034f, 0.0f), false, 0, 0, 0);
                CreateText("ShipTraderCurrentShipName", "ItemName", new Vector(0.135f, -0.167f, 0.0f), null, 0.26f,
                    0.03f, (int)ship.IdsName, 0, 0, true);
                _ownShipClass = (int)ship.ShipClass;
                if (_ownShipClass < 0 || _ownShipClass >= 4)
                    _ownShipClass = 0;
                CreateText("ShipTraderCurrentShipClass", "ItemName", new Vector(0.135f, -0.198f, 0.0f), null, 0.146f,
                    0.03f, (int)s_shipClassNames[_ownShipClass], 0, 0, true);
                int value = InventoryItems.GetShipValue(shipArchetypeId);
                TextControl? text = CreateText("ShipTraderCurrentShipPrice", "ItemName", new Vector(0.258f, -0.198f, 0.0f),
                    null, 0.14f, 0.03f, 1, 2, 0, true);
                NeuroNetInventory.FormatNumber(ref buffer, value, -1);
                text!.ReplaceText(buffer);
            }
        }
        _shipView!.Hide();
        _buyButton!.Hide();
        _buyText!.Hide();
        _viewName!.Hide();
        _viewClass!.Hide();

        _welcome = CreateText("WelcomeText", "SubHeader", new Vector(0.645f, -0.061f, 0.0f), null, 0.37f, 0.06f, 0, 1, 0, false);
        _welcome!.Block!.SetWrap(true);
        _welcomeLine = CreateStatic("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
            new Vector(0.0f, 0.159f, -1.288f), null, zero, false, false, false, true, false, false, 0);
        _welcomeHelp = CreateText("WelcomeHelp", "Normal", new Vector(0.657f, -0.217f, 0.0f), null, 0.35f, 0.06f, (int)IdsWelcomeHelp, 0, 0, false);
        _welcomeHelp!.Block!.SetWrap(true);
        uint baseName = LocationController.Instance.GetBaseName();
        if (baseName != 0)
        {
            string dealer = "";
            string @base = "";
            string format = "";
            if (ResourceStrings.Load(IdsShipDealer, ref dealer, 64) == 0)
                dealer = "";
            if (ResourceStrings.Load(baseName, ref @base, 64) == 0)
                @base = "";
            ResourceStrings.Load(IdsWelcome, ref format, 63);
            buffer = ResourceFormat.FormatWide(format, @base, dealer);
            buffer = buffer.ToUpperInvariant();
            _welcome.ReplaceText(buffer);
        }
        _errorHelp = CreateText("ErrorHelp", "Normal", new Vector(0.657f, -0.438f, 0.0f), null, 0.37f, 0.06f, (int)IdsNotEnoughMoney, 0, 0, false);
        _errorHelp!.Hide();
        _errorHelp.Block!.SetWrap(true);
        Rgba white = new Rgba(255, 255, 255, 255);
        _errorHelp.SetCustomColor(white, true);

        _spendableMoney = Player.GetCash();
        _spendableMoney += InventoryItems.GetItemsValue(Player.GetEquipment()!, 0, null);
        _spendableMoney += InventoryItems.GetShipValue(Player.GetShipArchetype());
        ZOrder = 100;
        SetOffset(new Vector(-0.64f, 0.33f, -1.288f));
        MoveTo(Transform.Translation);
        _baseFeeling = NeuroNetInventory.GetBaseFeeling();
        if (GameMode.IsSinglePlayer())
            Player.RequestRankLevel();
        UpdatePackages();
        ((Event.IHandler)this).AddCancel();
        return base.Setup(parent, argument);
    }

    public override void CloseVendorWindow()
    {
        Close();
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
            {
                if (sender == _ownShipButton)
                {
                    _ownShipFrame!.HandleMessage(message, null, 0);
                    return false;
                }
                if (sender == _ownShipFrame)
                {
                    _ownShipButton!.HandleMessage(message, null, 0);
                    return false;
                }
                int packageIndex = FindPackage(sender);
                if (packageIndex >= 0)
                {
                    if (sender != _nameFrames[packageIndex])
                        _nameFrames[packageIndex]!.HandleMessage(message, null, 0);
                    if (sender != _iconFrames[packageIndex])
                        _iconFrames[packageIndex]!.HandleMessage(message, null, 0);
                    _hoveredPackage = message == ControlNotification.MouseEnter ? packageIndex : -1;
                }
                return false;
            }

            case ControlNotification.DoubleClicked:
            {
                int packageIndex = FindPackage(sender);
                if (packageIndex < 0 || _packages[packageIndex].Price > _spendableMoney || _packages[packageIndex].State != (int)PackageState.PackageForSale)
                    return false;
                int package = _packages[packageIndex].MarketIndex;
                NavBar.ResumePendingEntry(false);
                NavBar.RestoreEntries();
                Buy(package);
                return true;
            }

            case ControlNotification.Clicked:
            {
                if (sender == _closeButton)
                {
                    Close();
                    return true;
                }
                if (sender == _buyButton)
                {
                    Buy(_packages[_chosenPackage].MarketIndex);
                    return true;
                }
                int packageIndex = FindPackage(sender);
                if (packageIndex >= 0)
                {
                    Choose(packageIndex);
                    return true;
                }
                if (sender == _ownShipButton
                    || sender == _ownShipFrame)
                {
                    Choose(ChosenOwnShip);
                    return true;
                }
                return false;
            }
        }
        return false;
    }

    public override bool OnKey(int key, in WindowKey state)
    {
        if (state.Down && key == VirtualKeys.Escape)
            Close();
        return false;
    }

    private void Choose(int index)
    {
        _chosenPackage = index;
        for (int packageIndex = 0; packageIndex < _shownPackageCount; packageIndex++)
        {
            bool selected = packageIndex == index;
            _nameFrames[packageIndex]!.SetSelected(selected);
            _iconFrames[packageIndex]!.SetSelected(selected);
        }
        if (_chosenPackage == ChosenOwnShip)
        {
            _ownShipButton!.SetSelected(true);
            _ownShipFrame!.SetSelected(true);
        }
        else if (_ownShipButton != null)
        {
            _ownShipButton.SetSelected(false);
            _ownShipFrame!.SetSelected(false);
        }
        _shipView!.Show();
        _buyButton!.Show();
        _buyText!.Show();
        _viewName!.Show();
        _viewClass!.Show();
        _welcome!.Hide();
        _welcomeLine!.Hide();
        _welcomeHelp!.Hide();

        uint[] infocards = new uint[] { 0, 0, 0 };
        Archetype.Ship? ship = null;
        if (_chosenPackage != ChosenOwnShip)
        {
            GoodInfo? packageGood = _packages[index].Info;
            GoodInfo? hull = packageGood != null ? GoodList.FindById(packageGood.HullGoodId) : null;
            if (hull != null)
            {
                ship = Archetype.GetShip(hull.ShipArchetypeId);
                _shipView.SetShip(ship!.Nickname.Id, true, false);
                _shipView.SetEquipment(packageGood!.Loadout);
                _viewName.ReplaceTextIds(ship.IdsName);
                _viewClass.ReplaceTextIds(s_shipClassNames[_packages[index].ShipClass]);
            }
        }
        else
        {
            ship = Archetype.GetShip(Player.GetShipArchetype());
            _shipView.SetShip(ship!.Nickname.Id, true, false);
            _shipView.SetEquipment(Player.GetEquipment());
            _viewName.ReplaceTextIds(ship.IdsName);
            _viewClass.ReplaceTextIds(s_shipClassNames[_ownShipClass]);
        }
        if (ship != null)
        {
            infocards[0] = ship.IdsInfo1;
            infocards[1] = ship.IdsInfo2;
            infocards[2] = ship.IdsInfo3;
        }

        RichTextWindow?[] parts = new RichTextWindow?[] { _facts, _statistics, _values };
        for (int partIndex = 0; partIndex < 3; partIndex++)
        {
            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
            RichText.ReadInfocard(infocards[partIndex], list);
            parts[partIndex]!.SetScroll(0, 0);
            parts[partIndex]!.Clear();
            parts[partIndex]!.Append(list);
            if (partIndex > 0)
                parts[partIndex]!.SetAutoScrollBar(false);
            list.Delete();
        }
        _shipView.SetYpr(s_viewYpr);
        _shipView.SetDragYpr(s_viewYpr);

        if (_chosenPackage == ChosenOwnShip)
        {
            _buyButton.Hide();
            _buyText.Hide();
            _errorHelp!.Hide();
            return;
        }
        Package package = _packages[_chosenPackage];
        if (package.State == (int)PackageState.PackageLevelTooLow)
        {
            string format = "";
            ResourceStrings.Load(IdsLevelNeeded, ref format, 4096);
            _errorHelp!.ReplaceText(ResourceFormat.FormatWide(format, package.RequiredLevel));
        }
        else if (package.State == (int)PackageState.PackageRankTooLow)
        {
            _errorHelp!.ReplaceTextIds(IdsRankTooLow);
        }
        else if (package.Price > _spendableMoney)
        {
            _errorHelp!.ReplaceTextIds(IdsNotEnoughMoney);
        }
        else
        {
            _errorHelp!.Hide();
            _buyButton.Show();
            _buyText.Show();
            return;
        }
        _errorHelp.Show();
        _buyButton.Hide();
        _buyText.Hide();
    }

    public override void Draw()
    {
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.ZOrder = 0;
            if (_hoveredPackage >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == _nameFrames[_hoveredPackage] || control == _iconFrames[_hoveredPackage])
                    window.ZOrder = 1;
            }
            if (_chosenPackage >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == _nameFrames[_chosenPackage] || control == _iconFrames[_chosenPackage])
                    window.ZOrder = 2;
            }
        }
        WireControls.ShareSides(_nameFrames, _shownPackageCount);
        WireControls.ShareSides(_iconFrames, _shownPackageCount);
        base.Draw();

        if (_shipView!.HitTest(WindowManager.GetMousePosition()))
        {
            if ((Mouse.Buttons & 3) != 0)
            {
                _shipView.Drag(_startNextDrag);
                _startNextDrag = false;
            }
            else
            {
                _startNextDrag = true;
            }
        }
    }

    public virtual bool Handle(int @event)
    {
        if (@event == UserCommand.StackableCancel)
        {
            Close();
            return true;
        }
        return false;
    }

    public override void Update()
    {
        base.Update();
        if (Player.GetRankLevel() != _shownLevel)
            UpdatePackages();
    }

    private void UpdatePackages()
    {
        int level = (int)Player.GetRankLevel();
        _shownLevel = (uint)level;
        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        int chosenMarketIndex = _chosenPackage >= 0 ? _packages[_chosenPackage].MarketIndex : -1;
        for (int packageIndex = 0; packageIndex < _shownPackageCount; packageIndex++)
        {
            Package package = _packages[packageIndex];
            package.State = (int)PackageState.PackageForSale;
            float requiredLevel = market!.GetRequiredLevel(package.GoodId);
            float rank = market.GetRequiredReputation(package.GoodId);
            package.RequiredLevel = FloatToInt(requiredLevel);
            if (level >= 0 && level < 999 && level < requiredLevel)
            {
                if (GameMode.IsSinglePlayer())
                    package.State = (int)PackageState.PackageLevelTooLow;
            }
            else if (rank > _baseFeeling)
            {
                package.State = (int)PackageState.PackageRankTooLow;
            }
        }

        Package[] sorted = [.. _packages.Take(_shownPackageCount).OrderBy(package => package.State)];
        sorted.CopyTo(_packages, 0);

        for (int packageIndex = 0; packageIndex < _shownPackageCount; packageIndex++)
        {
            Package package = _packages[packageIndex];
            string buffer = "";
            if (_shipIcons[packageIndex] != null)
                _shipIcons[packageIndex]!.SetModel(package.IconModel, null);
            _names[packageIndex]!.ReplaceTextIds((uint)package.IdsName);
            _classTexts[packageIndex]!.ReplaceTextIds(s_shipClassNames[package.ShipClass]);
            NeuroNetInventory.FormatNumber(ref buffer, package.Price, -1);
            _priceTexts[packageIndex]!.ReplaceText(buffer);

            bool grayed = package.State != (int)PackageState.PackageForSale;
            Rgba dark = new Rgba(0x80, 0x80, 0x80, 0xFF);
            _nameFrames[packageIndex]!.SetCustomColor(dark, grayed);
            _iconFrames[packageIndex]!.SetCustomColor(dark, grayed);
            Rgba light = new Rgba(0xC0, 0xC0, 0xC0, 0xFF);
            _names[packageIndex]!.SetCustomColor(light, grayed);
            _classTexts[packageIndex]!.SetCustomColor(light, grayed);
            _priceTexts[packageIndex]!.SetCustomColor(light, grayed);
        }

        for (int packageIndex = 0; packageIndex < _shownPackageCount && chosenMarketIndex >= 0; packageIndex++)
        {
            if (_packages[packageIndex].MarketIndex == chosenMarketIndex)
            {
                Choose(packageIndex);
                break;
            }
        }
    }

    internal const int PackageCount = 3;
    internal static uint[] s_shipClassNames = new uint[] { 923, 924, 925, 926 };
    internal const uint IdsBuyTip = 0x325;
    internal const uint IdsBuy = 0x39A;
    internal const uint IdsTitle = 0x460;
    internal const uint IdsCurrentShip = 0x62E;
    internal const uint IdsWelcomeHelp = 0x485;
    internal const uint IdsWelcome = 0x477;
    internal const uint IdsShipDealer = 0x48D;
    internal const uint IdsNotEnoughMoney = 0x49A;
    internal const uint IdsLevelNeeded = 0x61B;
    internal const uint IdsRankTooLow = 0x61C;
    internal static readonly Vector s_viewYpr = new(162.581f, -71.6442f, 0.0f);
    internal const int ChosenOwnShip = -2;

    public enum PackageState
    {
        PackageForSale = 0,
        PackageLevelTooLow = 1,
        PackageRankTooLow = 2,
    }

    public class Package
    {
        public uint GoodId = 0;
        public GoodInfo? Info;
        public int Price = 0;
        public int ShipClass = 0;
        public int State = (int)PackageState.PackageForSale;
        public int RequiredLevel = 0;
        public string? IconModel;
        public int IdsName = 0;
        public int MarketIndex = 0;
    }
}
