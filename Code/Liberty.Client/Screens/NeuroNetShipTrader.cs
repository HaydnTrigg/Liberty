using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common;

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
            if (control == Controls.NameFrames[packageIndex]
                || control == Controls.IconFrames[packageIndex])
                return packageIndex;
        }
        return -1;
    }

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The ship trader has no controls."); set; }
    private int _spendableMoney = 0;
    private Package[] _packages = Arrays.New<Package>(PackageCount);
    private int _shownPackageCount = 0;
    private int _chosenPackage = -1;
    private int _hoveredPackage = -1;
    private bool _startNextDrag = true;
    private int _ownShipClass = 0;
    private float _baseFeeling = 0.0f;
    private uint _shownLevel = 0;

    protected override void Destruct()
    {
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        List<LocationMarketGood> shipGoods = [];
        _shownPackageCount = market.FindGoods(shipGoods, GoodType.Ship);
        if (_shownPackageCount == 0)
            return false;
        _hoveredPackage = -1;
        _chosenPackage = -1;
        _startNextDrag = true;
        SetModel("Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp", null);
        Size = new WindowSize(0.66f, 0.64f, 0.0f);
        MouseAreaOffset = new Vector(0.64f, -0.27f, 0.0f);
        Controls = new ControlSet(this, market, shipGoods);

        _spendableMoney = Player.GetCash();
        _spendableMoney += InventoryItems.GetItemsValue(Player.GetEquipment(), 0, null);
        _spendableMoney += InventoryItems.GetShipValue(Player.GetShipArchetype());
        ZOrder = 100;
        SetOffset(new Vector(-0.64f, 0.33f, -1.288f));
        MoveTo(Transform.Translation);
        _baseFeeling = NeuroNetInventory.GetBaseFeeling();
        if (GameMode.IsSinglePlayer())
            Player.RequestRankLevel();
        UpdatePackages();
        ((Event.IHandler)this).AddCancel();
        return base.Setup(parent, setup);
    }

    public override void CloseVendorWindow()
    {
        Close();
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
            {
                if (Controls.OwnShip is { } ownShip)
                {
                    if (sender == ownShip.Button)
                    {
                        ownShip.Frame.HandleMessage(message, null, 0);
                        return false;
                    }
                    if (sender == ownShip.Frame)
                    {
                        ownShip.Button.HandleMessage(message, null, 0);
                        return false;
                    }
                }
                int packageIndex = FindPackage(sender);
                if (packageIndex >= 0)
                {
                    if (sender != Controls.NameFrames[packageIndex])
                        Controls.NameFrames[packageIndex].HandleMessage(message, null, 0);
                    if (sender != Controls.IconFrames[packageIndex])
                        Controls.IconFrames[packageIndex].HandleMessage(message, null, 0);
                    _hoveredPackage = message == ControlNotification.MouseEnter ? packageIndex : -1;
                }
                return false;
            }

            case ControlNotification.DoubleClicked:
            {
                int packageIndex = FindPackage(sender);
                if (packageIndex < 0 || _packages[packageIndex].Price > _spendableMoney || _packages[packageIndex].State != PackageState.PackageForSale)
                    return false;
                int package = _packages[packageIndex].MarketIndex;
                NavBar.ResumePendingEntry(false);
                NavBar.RestoreEntries();
                Buy(package);
                return true;
            }

            case ControlNotification.Clicked:
            {
                if (sender == Controls.CloseButton)
                {
                    Close();
                    return true;
                }
                if (sender == Controls.BuyButton)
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
                if (Controls.OwnShip is { } ship
                    && (sender == ship.Button || sender == ship.Frame))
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
            Controls.NameFrames[packageIndex].SetSelected(selected);
            Controls.IconFrames[packageIndex].SetSelected(selected);
        }
        if (_chosenPackage == ChosenOwnShip)
        {
            Controls.RequiredOwnShip.Button.SetSelected(true);
            Controls.RequiredOwnShip.Frame.SetSelected(true);
        }
        else if (Controls.OwnShip is { } ownShip)
        {
            ownShip.Button.SetSelected(false);
            ownShip.Frame.SetSelected(false);
        }
        Controls.ShipView.Show();
        Controls.BuyButton.Show();
        Controls.BuyText.Show();
        Controls.ViewName.Show();
        Controls.ViewClass.Show();
        Controls.Welcome.Hide();
        Controls.WelcomeLine.Hide();
        Controls.WelcomeHelp.Hide();

        StringId[] infocards = [StringId.None, StringId.None, StringId.None];
        Archetype.Ship? ship = null;
        if (_chosenPackage != ChosenOwnShip)
        {
            GoodInfo? packageGood = _packages[index].Info;
            if (packageGood != null && GoodList.FindById(packageGood.HullGoodId) is { } hull)
            {
                ship = Archetype.RequireShip(hull.ShipArchetypeId);
                Controls.ShipView.SetShip(ship.GetId(), true, false);
                Controls.ShipView.SetEquipment(packageGood.Loadout);
                Controls.ViewName.ReplaceTextIds(ship.IdsName);
                Controls.ViewClass.ReplaceTextIds(s_shipClassNames[_packages[index].ShipClass]);
            }
        }
        else
        {
            ship = Archetype.RequireShip(Player.GetShipArchetype());
            Controls.ShipView.SetShip(ship.GetId(), true, false);
            Controls.ShipView.SetEquipment(Player.GetEquipment());
            Controls.ViewName.ReplaceTextIds(ship.IdsName);
            Controls.ViewClass.ReplaceTextIds(s_shipClassNames[_ownShipClass]);
        }
        if (ship != null)
        {
            infocards[0] = ship.IdsInfo1;
            infocards[1] = ship.IdsInfo2;
            infocards[2] = ship.IdsInfo3;
        }

        RichTextWindow[] parts = [Controls.Facts, Controls.Statistics, Controls.Values];
        for (int partIndex = 0; partIndex < 3; partIndex++)
        {
            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
            RichText.ReadInfocard(infocards[partIndex], list);
            parts[partIndex].SetScroll(0, 0);
            parts[partIndex].Clear();
            parts[partIndex].Append(list);
            if (partIndex > 0)
                parts[partIndex].SetAutoScrollBar(false);
            list.Delete();
        }
        Controls.ShipView.SetYpr(s_viewYpr);
        Controls.ShipView.SetDragYpr(s_viewYpr);

        if (_chosenPackage == ChosenOwnShip)
        {
            Controls.BuyButton.Hide();
            Controls.BuyText.Hide();
            Controls.ErrorHelp.Hide();
            return;
        }
        Package package = _packages[_chosenPackage];
        if (package.State == PackageState.PackageLevelTooLow)
        {
            string format = "";
            ResourceStrings.Load(IdsLevelNeeded, ref format, 4096);
            Controls.ErrorHelp.ReplaceText(ResourceFormat.FormatWide(format, package.RequiredLevel));
        }
        else if (package.State == PackageState.PackageRankTooLow)
        {
            Controls.ErrorHelp.ReplaceTextIds(IdsRankTooLow);
        }
        else if (package.Price > _spendableMoney)
        {
            Controls.ErrorHelp.ReplaceTextIds(IdsNotEnoughMoney);
        }
        else
        {
            Controls.ErrorHelp.Hide();
            Controls.BuyButton.Show();
            Controls.BuyText.Show();
            return;
        }
        Controls.ErrorHelp.Show();
        Controls.BuyButton.Hide();
        Controls.BuyText.Hide();
    }

    public override void Draw()
    {
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.ZOrder = 0;
            if (_hoveredPackage >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == Controls.NameFrames[_hoveredPackage] || control == Controls.IconFrames[_hoveredPackage])
                    window.ZOrder = 1;
            }
            if (_chosenPackage >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == Controls.NameFrames[_chosenPackage] || control == Controls.IconFrames[_chosenPackage])
                    window.ZOrder = 2;
            }
        }
        WireControls.ShareSides(Controls.NameFrames, _shownPackageCount);
        WireControls.ShareSides(Controls.IconFrames, _shownPackageCount);
        base.Draw();

        if (Controls.ShipView.HitTest(WindowManager.GetMousePosition()))
        {
            if (Mouse.LeftDown || Mouse.RightDown)
            {
                Controls.ShipView.Drag(_startNextDrag);
                _startNextDrag = false;
            }
            else
            {
                _startNextDrag = true;
            }
        }
    }

    public virtual bool Handle(UserCommand @event)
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
        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        int chosenMarketIndex = _chosenPackage >= 0 ? _packages[_chosenPackage].MarketIndex : -1;
        for (int packageIndex = 0; packageIndex < _shownPackageCount; packageIndex++)
        {
            Package package = _packages[packageIndex];
            package.State = PackageState.PackageForSale;
            float requiredLevel = market.GetRequiredLevel(package.GoodId);
            float rank = market.GetRequiredReputation(package.GoodId);
            package.RequiredLevel = FloatToInt(requiredLevel);
            if (level >= 0 && level < 999 && level < requiredLevel)
            {
                if (GameMode.IsSinglePlayer())
                    package.State = PackageState.PackageLevelTooLow;
            }
            else if (rank > _baseFeeling)
            {
                package.State = PackageState.PackageRankTooLow;
            }
        }

        Package[] sorted = [.. _packages.Take(_shownPackageCount).OrderBy(package => package.State)];
        sorted.CopyTo(_packages, 0);

        for (int packageIndex = 0; packageIndex < _shownPackageCount; packageIndex++)
        {
            Package package = _packages[packageIndex];
            string buffer = "";
            if (Controls.ShipIcons[packageIndex] is { } icon)
                icon.SetModel(Require(package.IconModel), null);
            Controls.Names[packageIndex].ReplaceTextIds(package.IdsName);
            Controls.ClassTexts[packageIndex].ReplaceTextIds(s_shipClassNames[package.ShipClass]);
            NeuroNetInventory.FormatNumber(ref buffer, package.Price, NeuroNetInventory.IdsCurrencySymbol);
            Controls.PriceTexts[packageIndex].ReplaceText(buffer);

            bool grayed = package.State != PackageState.PackageForSale;
            Rgba dark = new Rgba(0x80, 0x80, 0x80, 0xFF);
            Controls.NameFrames[packageIndex].SetCustomColor(dark, grayed);
            Controls.IconFrames[packageIndex].SetCustomColor(dark, grayed);
            Rgba light = new Rgba(0xC0, 0xC0, 0xC0, 0xFF);
            Controls.Names[packageIndex].SetCustomColor(light, grayed);
            Controls.ClassTexts[packageIndex].SetCustomColor(light, grayed);
            Controls.PriceTexts[packageIndex].SetCustomColor(light, grayed);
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

    private sealed class ControlSet
    {
        public readonly ButtonControl CloseButton;
        public readonly WireButtonControl[] NameFrames;
        public readonly WireButtonControl[] IconFrames;
        public readonly StaticControl?[] ShipIcons;
        public readonly TextControl[] Names;
        public readonly TextControl[] PriceTexts;
        public readonly TextControl[] ClassTexts;
        public readonly ShipViewControl ShipView;
        public readonly RichTextWindow Facts;
        public readonly RichTextWindow Statistics;
        public readonly RichTextWindow Values;
        public readonly WireButtonControl BuyButton;
        public readonly TextControl ViewName;
        public readonly TextControl ViewClass;
        public readonly TextControl BuyText;
        public readonly TextControl Cash;
        public readonly TextControl Welcome;
        public readonly StaticControl WelcomeLine;
        public readonly TextControl WelcomeHelp;
        public readonly TextControl ErrorHelp;
        public readonly (WireButtonControl Button, WireButtonControl Frame)? OwnShip;
        public (WireButtonControl Button, WireButtonControl Frame) RequiredOwnShip =>
            OwnShip ?? throw new InvalidOperationException("The window shows no ship of the player.");

        public ControlSet(NeuroNetShipTrader window, LocationMarket market, List<LocationMarketGood> shipGoods)
        {
            string name;
            string buffer = "";
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);

            CloseButton = window.CreateButtonControl("ShipTraderCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db",
                null, "ui_select_item", null, new Vector(1.25f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false,
                false, ResourceStrings.IdsCancel, StringId.None, UserCommand.None);

            if (window._shownPackageCount > PackageCount)
                window._shownPackageCount = PackageCount;
            NameFrames = new WireButtonControl[window._shownPackageCount];
            IconFrames = new WireButtonControl[window._shownPackageCount];
            ShipIcons = new StaticControl?[window._shownPackageCount];
            Names = new TextControl[window._shownPackageCount];
            PriceTexts = new TextControl[window._shownPackageCount];
            ClassTexts = new TextControl[window._shownPackageCount];

            for (int packageIndex = 0; packageIndex < window._shownPackageCount; packageIndex++)
            {
                Package package = window._packages[packageIndex];
                StringId idsName = StringId.None;
                int price = 0;
                package.MarketIndex = packageIndex;
                package.GoodId = shipGoods[packageIndex].Entry.GoodId;
                package.Info = GoodList.FindById(package.GoodId);
                package.ShipClass = 0;
                if (package.Info is { } info && GoodList.FindById(info.HullGoodId) is { } hull)
                {
                    Archetype.Ship ship = Archetype.RequireShip(hull.ShipArchetypeId);
                    package.ShipClass = (int)ship.ShipClass;
                    if (package.ShipClass < 0 || package.ShipClass >= ShipClassCount)
                        package.ShipClass = 0;
                    idsName = ship.IdsName;
                    price = FloatToInt(market.GetPrice(hull.GoodId));
                    foreach (EquipmentItem part in info.Loadout.Equip)
                    {
                        GoodId good = GoodList.GetGoodId(part.GetArchetypeId());
                        if (good.IsValid)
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
                            StaticControl icon = window.CreateStatic(name, shipGood.ItemIcon, new Vector(0.277f, 0.13f - packageIndex * 0.068f, -1.288f),
                                null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, 80);
                            icon.Pickable = false;
                            ShipIcons[packageIndex] = icon;
                            package.IconModel = shipGood.ItemIcon;
                        }
                    }
                }

                float rowOffset = packageIndex * 0.068f;
                name = $"ShipTraderShipNameIconFrame{packageIndex}";
                IconFrames[packageIndex] = window.CreateButton(name, "ui_select_item", new Vector(0.916f, -0.2f - rowOffset, 0.0f),
                    new Vector(0.035f, 0.0335f, 0.0f), false, StringId.None, UserCommand.None);
                name = $"ShipTraderShipNameFrame{packageIndex}";
                NameFrames[packageIndex] = window.CreateButton(name, "ui_select_item", new Vector(1.098f, -0.2f - rowOffset, 0.0f),
                    new Vector(0.138f, 0.034f, 0.0f), false, StringId.None, UserCommand.None);
                name = $"ShipTraderShipName{packageIndex}";
                Names[packageIndex] = window.CreateText(name, "ItemName", new Vector(0.97f, -0.167f - rowOffset, 0.0f), null, 0.264f, 0.03f, idsName, TextAlignment.Near, StringId.None, true);
                package.IdsName = idsName;
                name = $"ShipTraderShipClass{packageIndex}";
                ClassTexts[packageIndex] = window.CreateText(name, "ItemName", new Vector(0.97f, -0.195f - rowOffset, 0.0f), null, 0.15f, 0.03f,
                    s_shipClassNames[package.ShipClass], TextAlignment.Near, StringId.None, true);
                name = $"ShipTraderShipPrice{packageIndex}";
                PriceTexts[packageIndex] = window.CreateText(name, "ItemName", new Vector(1.078f, -0.195f - rowOffset, 0.0f), null, 0.153f, 0.03f,
                    idsName, TextAlignment.Far, StringId.None, true);
                NeuroNetInventory.FormatNumber(ref buffer, price, NeuroNetInventory.IdsCurrencySymbol);
                PriceTexts[packageIndex].ReplaceText(buffer);
                package.Price = price;
            }

            ShipView = window.CreateShipView("ShipTrader3DShip", zero, new Vector(0.005f, 0.078f, -1.288f), zero,
                new Vector(0.18f, -0.162f, 0.0f), null, new Rgba(12, 220, 255, 255), new Rgba(255, 255, 255, 255));
            ViewName = window.CreateText("ShipTraderViewName", "PageHeader", new Vector(0.647f, -0.031f, 0.0f), null, 0.367f,
                0.03f, StringId.None, TextAlignment.Center, StringId.None, false);
            ViewClass = window.CreateText("ShipTraderViewClass", "SubHeader", new Vector(0.647f, -0.07f, 0.0f), null, 0.367f,
                0.03f, StringId.None, TextAlignment.Center, StringId.None, false);
            BuyButton = window.CreateButton("ShipTraderBuyButton", "ui_select_item", new Vector(0.642f, -0.472f, 0.0f),
                new Vector(0.15f, 0.026f, 0.0f), false, IdsBuyTip, UserCommand.None);
            BuyText = window.CreateText("ShipTraderBuytext", "ButtonText", new Vector(0.64f, -0.465f, 0.0f), null, 0.198f, 0.03f,
                IdsBuy, TextAlignment.Center, StringId.None, false);
            Facts = window.CreateRichText("ShipInfoCard_Facts", 0.4f, 0.2f, new Vector(-0.42f, -0.164f, -1.0f), true);
            Statistics = window.CreateRichText("ShipInfoCard_Stats", 0.24f, 0.2f, new Vector(0.01f, -0.164f, -1.0f), true);
            Values = window.CreateRichText("ShipInfoCard_Values", 0.14f, 0.2f, new Vector(0.27f, -0.164f, -1.0f), true);
            Cash = window.CreateText("PlayerCash", "Normal", new Vector(0.23f, -0.137f, 0.0f), null, 0.413f, 0.03f, StringId.None, TextAlignment.Center,
                StringId.None, false);
            NeuroNetInventory.FormatNumber(ref buffer, Player.GetCash(), ResourceStrings.IdsCreditsPrefix);
            Cash.ReplaceText(buffer);
            window.CreateText("ShipTraderTitle", "PageHeader", new Vector(1.07f, -0.085f, 0.0f), null, 0.422f, 0.03f, IdsTitle, TextAlignment.Center, StringId.None, false);

            ArchetypeId shipArchetypeId = Player.GetShipArchetype();
            if (shipArchetypeId != ArchetypeId.None)
            {
                window.CreateText("ShipTraderCurrentShipText", "PageHeader", new Vector(0.235f, -0.085f, 0.0f), null, 0.41f,
                    0.03f, IdsCurrentShip, TextAlignment.Center, StringId.None, false);
                Archetype.Ship? ship = Archetype.GetShip(shipArchetypeId);
                if (ship != null)
                {
                    GoodInfoList? goodList = GoodList.Get();
                    if (goodList != null)
                    {
                        GoodInfo? shipGood = goodList.FindByShipArchetype(shipArchetypeId);
                        if (shipGood != null)
                        {
                            StaticControl ownShipModel = window.CreateStatic("ShipTraderCurrentShipMesh", shipGood.ItemIcon,
                                new Vector(-0.557f, 0.13f, -1.288f), null, new Vector(0.035f, 0.041f, 0.0f), false, false,
                                false, true, true, true, 80);
                            ownShipModel.Pickable = false;
                        }
                    }
                    OwnShip = (window.CreateButton("ShipTraderCurrentShip", "ui_item_select", new Vector(0.082f, -0.2f, 0.0f),
                            new Vector(0.035f, 0.0335f, 0.0f), false, StringId.None, UserCommand.None),
                        window.CreateButton("ShipTraderCurrentShipFrame", "ui_item_select",
                            new Vector(0.264f, -0.2f, 0.0f), new Vector(0.138f, 0.034f, 0.0f), false, StringId.None, UserCommand.None));
                    window.CreateText("ShipTraderCurrentShipName", "ItemName", new Vector(0.135f, -0.167f, 0.0f), null, 0.26f,
                        0.03f, ship.IdsName, TextAlignment.Near, StringId.None, true);
                    window._ownShipClass = (int)ship.ShipClass;
                    if (window._ownShipClass < 0 || window._ownShipClass >= ShipClassCount)
                        window._ownShipClass = 0;
                    window.CreateText("ShipTraderCurrentShipClass", "ItemName", new Vector(0.135f, -0.198f, 0.0f), null, 0.146f,
                        0.03f, s_shipClassNames[window._ownShipClass], TextAlignment.Near, StringId.None, true);
                    int value = InventoryItems.GetShipValue(shipArchetypeId);
                    TextControl text = window.CreateText("ShipTraderCurrentShipPrice", "ItemName", new Vector(0.258f, -0.198f, 0.0f),
                        null, 0.14f, 0.03f, FormattedStringIds.IdsSpace, TextAlignment.Far, StringId.None, true);
                    NeuroNetInventory.FormatNumber(ref buffer, value, NeuroNetInventory.IdsCurrencySymbol);
                    text.ReplaceText(buffer);
                }
            }
            ShipView.Hide();
            BuyButton.Hide();
            BuyText.Hide();
            ViewName.Hide();
            ViewClass.Hide();

            Welcome = window.CreateText("WelcomeText", "SubHeader", new Vector(0.645f, -0.061f, 0.0f), null, 0.37f, 0.06f, StringId.None, TextAlignment.Center, StringId.None, false);
            Welcome.Block.SetWrap(true);
            WelcomeLine = window.CreateStatic("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
                new Vector(0.0f, 0.159f, -1.288f), null, zero, false, false, false, true, false, false, 0);
            WelcomeHelp = window.CreateText("WelcomeHelp", "Normal", new Vector(0.657f, -0.217f, 0.0f), null, 0.35f, 0.06f, IdsWelcomeHelp, TextAlignment.Near, StringId.None, false);
            WelcomeHelp.Block.SetWrap(true);
            StringId baseName = LocationController.Instance.GetBaseName();
            if (baseName != StringId.None)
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
                Welcome.ReplaceText(buffer);
            }
            ErrorHelp = window.CreateText("ErrorHelp", "Normal", new Vector(0.657f, -0.438f, 0.0f), null, 0.37f, 0.06f, IdsNotEnoughMoney, TextAlignment.Near, StringId.None, false);
            ErrorHelp.Hide();
            ErrorHelp.Block.SetWrap(true);
            Rgba white = new Rgba(255, 255, 255, 255);
            ErrorHelp.SetCustomColor(white, true);
        }
    }

    internal const int PackageCount = 3;
    internal static StringId[] s_shipClassNames = [(StringId)923, (StringId)924, (StringId)925, (StringId)926];
    internal const StringId IdsBuyTip = (StringId)0x325;
    internal const StringId IdsBuy = (StringId)0x39A;
    internal const StringId IdsTitle = (StringId)0x460;
    internal const StringId IdsCurrentShip = (StringId)0x62E;
    internal const StringId IdsWelcomeHelp = (StringId)0x485;
    internal const StringId IdsWelcome = (StringId)0x477;
    internal const StringId IdsShipDealer = (StringId)0x48D;
    internal const StringId IdsNotEnoughMoney = (StringId)0x49A;
    internal const StringId IdsLevelNeeded = (StringId)0x61B;
    internal const StringId IdsRankTooLow = (StringId)0x61C;
    internal static readonly Vector s_viewYpr = new(162.581f, -71.6442f, 0.0f);
    internal const int ChosenOwnShip = -2;

    public enum PackageState
    {
        PackageForSale,
        PackageLevelTooLow,
        PackageRankTooLow,
    }

    public class Package
    {
        public GoodId GoodId;
        public GoodInfo? Info;
        public int Price = 0;
        public int ShipClass = 0;
        public PackageState State = PackageState.PackageForSale;
        public int RequiredLevel = 0;
        public string? IconModel;
        public StringId IdsName = StringId.None;
        public int MarketIndex = 0;
    }

    internal const int ShipClassCount = 4;
}
