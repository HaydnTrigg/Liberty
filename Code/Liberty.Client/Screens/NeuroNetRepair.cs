using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetRepair : WindowControl, Event.IHandler
{
    private int GetTotal()
    {
        int total = 0;
        foreach (RepairItem item in _items)
        {
            if (item.Checked)
                total += item.Price;
        }
        return total;
    }

    private void UpdateTotal()
    {
        _totalCost!.ReplaceText(GetTotal().ToString(CultureInfo.InvariantCulture));
    }

    private void UpdateCash()
    {
        string text = "";
        NeuroNetInventory.FormatNumber(ref text, Player.GetCash(), (int)ResourceStrings.IdsCreditsPrefix);
        _playerCash!.ReplaceText(text);
    }

    private void Detach()
    {
        Hide();
        WindowManager.SetParent(this, null);
    }

    private void Close()
    {
        Detach();
        NavBar.ResumePendingEntry(false);
        WindowManager.Destroy(this);
    }

    private List<RepairItem> _items = [];
    private int _scrollPosition = 0;
    private WireButtonControl? _repairButton;
    private ButtonControl? _cancelButton;
    private ToggleButtonControl?[] _checkBoxes = new ToggleButtonControl?[9];
    private WireButtonControl?[] _checkBoxFrames = new WireButtonControl?[9];
    private WireButtonControl?[] _iconFrames = new WireButtonControl?[9];
    private StaticControl?[] _smallIcons = new StaticControl?[9];
    private WireButtonControl?[] _textAreas = new WireButtonControl?[9];
    private TextControl?[] _itemNames = new TextControl?[9];
    private TextControl?[] _itemPrices = new TextControl?[9];
    private CargoBarControl?[] _healthBars = new CargoBarControl?[9];
    private UIScroll? _scroll;
    private ButtonControl? _toggleChecks;
    private TextControl? _totalCost;
    private TextControl? _repairText;
    private TextControl? _playerCash;
    private TextControl? _notEnoughCash;
    private int _hoveredRow = -1;
    private int _equipmentVersion = -1;
    private int _groupsVersion = -1;
    private float _hullStatus = -1.0f;

    protected override void Destruct()
    {
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        string name;
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);

        SetModel("Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp", null);
        Size.Set(Object);

        _repairButton = CreateButton("RepairOkButton", "ui_execute_transaction", new Vector(0.0f, -0.204f, 0.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, (int)IdsRepairTip, 0, 0);
        _repairButton!.Hide();
        _repairText = CreateText("RepairText", "ButtonText", new Vector(0.0f, -0.216f, 0.0f), null, 0.265f, 0.06f, (int)IdsRepair, 1, 0, false);
        _repairText!.Hide();
        _cancelButton = CreateButtonControl("RepairCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db", null,
            "ui_select_item", null, new Vector(0.22f, 0.231f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, (int)ResourceStrings.IdsCancel, 0, 0);

        for (int row = 0; row < RowCount; row++)
        {
            float rowY = 0.141f - row * 0.0282f;
            float checkY = 0.14f - row * 0.0282f;
            name = $"RepairCheckBox{row}";
            _checkBoxes[row] = CreateToggleButton(name, "Interface\\NeuroNet\\Inventory\\check.3db", s_blackBox,
                "ui_select_item", null, new Vector(-0.215f, checkY, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false,
                true, (int)IdsCheckTip, 0);
            name = $"RepairCheckBoxFrame{row}";
            _checkBoxFrames[row] = CreateButton(name, "ui_select_item", new Vector(-0.215f, checkY, 0.0f),
                new Vector(0.014f, 0.014f, 0.0f), false, 0, 0, 0);

            name = $"RepairIconFrames{row}";
            _iconFrames[row] = CreateButton(name, "ui_select_item", new Vector(-0.176f, rowY, 0.0f),
                new Vector(0.014f, 0.014f, 0.0f), false, 0, 0, 0);
            name = $"RepairSmallIcons{row}";
            _smallIcons[row] = CreateStatic(name, s_blackBox, new Vector(-0.176f, rowY, -1.1f), null,
                new Vector(0.014f, 0.014f, 0.0f), false, false, false, true, false, true, 110);
            _smallIcons[row]!.Pickable = false;
            name = $"RepairTextArea{row}";
            _textAreas[row] = CreateButton(name, "ui_select_item", new Vector(0.02f, rowY, 0.0f), new Vector(0.171f, 0.014f, 0.0f),
                false, 0, 0, 0);

            name = $"RepairItemName{row}";
            _itemNames[row] = CreateText(name, "ItemName", new Vector(-0.01f, rowY, 0.0f), null, 0.27f, 0.03f, (int)IdsItemName, 0, 0, false);
            name = $"RepairItemPrice{row}";
            _itemPrices[row] = CreateText(name, "ItemName", new Vector(0.136f, rowY, 0.0f), null, 0.105f, 0.03f, (int)IdsItemPrice, 2, 0, false);
            name = $"RepairItemDamage{row}";
            _healthBars[row] = CreateCargobar(name, "", new Vector(-0.176f, 0.13f - row * 0.0282f, 0.001f), null,
                new Vector(0.014f, 0.002f, 0.0f), (int)IdsHealthTip, InterfaceColors.Green);
            _healthBars[row]!.Frame = false;
        }

        _scroll = CreateScroll("RepairScroll", new Vector(0.19f, 0.14f, -1.0f), 0.018f, 0.23f, 0, 5, RowCount, false);
        CreateText("RepairList", "PageHeader", new Vector(0.01f, 0.233f, 0.0f), null, 0.483f, 0.03f, (int)IdsListTitle, 1, 0, false);
        _toggleChecks = CreateButtonControl("RepairToggleChecks", "Interface\\NeuroNet\\Inventory\\checktoggle.3db",
            null, "ui_select_item", null, new Vector(-0.215f, -0.13f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
            false, false, (int)IdsToggleTip, 0, 0);
        _playerCash = CreateText("RepairPlayerCash", "Normal", new Vector(0.005f, 0.192f, 0.0f), null, 0.488f, 0.03f,
            0, 1, 0, false);
        CreateText("RepairTotalCostText", "Normal", new Vector(-0.067f, -0.13f, 0.0f), null, 0.15f, 0.03f, (int)IdsTotalCost, 0, 0, false);
        _totalCost = CreateText("RepairTotalCost", "Normal", new Vector(0.12f, -0.13f, 0.0f), null, 0.15f, 0.03f, 0, 2, 0, false);
        _notEnoughCash = CreateText("RepairNotEnoughCash", "Normal", new Vector(0.005f, -0.195f, 0.0f), null, 0.488f,
            0.03f, (int)IdsNotEnoughCash, 1, 0, false);
        _notEnoughCash!.Hide();

        UpdateCash();
        ((Event.IHandler)this).AddCancel();
        return base.Setup(parent, argument);
    }

    public override void ShowAt(Vector offset)
    {
        SetOffset(offset);
        MoveTo(Transform.Translation);
        InterfaceSound.PlayOrRestart(InterfaceSound.WindowOpen);
    }

    public override void CloseVendorWindow()
    {
        Detach();
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == _checkBoxFrames[row]
                        || sender == _iconFrames[row]
                        || sender == _textAreas[row]
                        || sender == _checkBoxes[row])
                    {
                        if (message == ControlNotification.MouseEnter)
                            _hoveredRow = row;
                        else if (_hoveredRow == row)
                            _hoveredRow = -1;
                        if (sender != _checkBoxFrames[row])
                            _checkBoxFrames[row]!.HandleMessage(message, null, 0);
                        if (sender != _checkBoxes[row])
                            _checkBoxes[row]!.HandleMessage(message, null, 0);
                        if (sender != _iconFrames[row])
                            _iconFrames[row]!.HandleMessage(message, null, 0);
                        if (sender != _textAreas[row])
                            _textAreas[row]!.HandleMessage(message, null, 0);
                        break;
                    }
                }
                break;

            case ControlNotification.ToggleChanged:
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == _checkBoxes[row])
                    {
                        uint index = (uint)(_scrollPosition + row);
                        if (index < (uint)_items.Count)
                            _items[(int)index].Checked = value == 0;
                    }
                }
                UpdateTotal();
                break;

            case ControlNotification.ScrollChanged:
                if (sender == _scroll)
                {
                    _scrollPosition = value;
                    Refresh();
                }
                break;

            case ControlNotification.Clicked:
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == _iconFrames[row]
                        || sender == _textAreas[row])
                    {
                        bool state = _checkBoxes[row]!.State;
                        _checkBoxes[row]!.SetState(!state);
                        HandleMessage(ControlNotification.ToggleChanged, _checkBoxes[row], state ? 0 : 1);
                        return false;
                    }
                }
                if (sender == _repairButton)
                {
                    Repair();
                    Messaging.Say(NicknameId.Create("repair_complete"));
                    return false;
                }
                if (sender == _cancelButton)
                {
                    Close();
                    return false;
                }
                if (sender == _toggleChecks)
                {
                    foreach (RepairItem item in _items)
                        item.Checked = !item.Checked;
                    Refresh();
                    UpdateTotal();
                }
                break;
        }
        return false;
    }

    private void BuildList()
    {
        _items.Clear();

        float repairCost = LocationController.Instance.GetCurrentBaseData()!.GetShipRepairCost();
        float hullStatus = Player.GetHullStatus();
        int price = 0;
        Archetype.Ship? ship = null;
        uint shipArchetypeId = Player.GetShipArchetype();
        if (shipArchetypeId != 0)
        {
            ship = Archetype.GetShip(shipArchetypeId);
            if (ship != null)
                price = FloatToInt((1.0f - hullStatus) * ship.HitPoints * repairCost);
        }
        if (hullStatus != 1.0f && price == 0)
            price = 1;
        if (price > 0)
            _items.Add(new RepairItem { Type = RepairType.RepairHull, Id = 0, IdsName = IdsHull, Price = price,
                HealthPercent = FloatToInt(hullStatus * 100.0f), IconModel = null, IconMaterials = null, Checked = true });

        foreach (CollisionGroupState group in Player.GetCollisionGroups()!)
        {
            if (group.Health == 1.0f)
                continue;
            uint name = IdsCollisionGroup;
            int groupPrice = 0;
            Archetype.CollisionGroup? groupArchetype = ship != null ? ship.GetGroupById(group.Id) : null;
            if (groupArchetype != null)
            {
                name = NeuroNet.GetTypeName((ObjectType)groupArchetype.Type);
                groupPrice = DoubleToInt((1.0f - group.Health) * (double)groupArchetype.HitPoints * repairCost);
            }
            if (groupPrice == 0)
                groupPrice = 1;
            _items.Add(new RepairItem { Type = RepairType.RepairGroup, Id = group.Id, IdsName = name, Price = groupPrice,
                HealthPercent = FloatToInt(group.Health * 100.0f), IconModel = null, IconMaterials = null, Checked = true });
        }

        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        foreach (EquipmentItem mounted in Player.GetEquipment()!.Equip)
        {
            Archetype.Gun? gun = null;
            Archetype.ShieldGenerator? shield = null;
            if (HardpointTypes.OfEquipment(mounted.GetArchetypeId(), ref gun, ref shield) == (int)HardpointType.Cargo)
                continue;

            uint good = GoodList.GetGoodId(mounted.GetArchetypeId());
            uint goodPrice = (uint)FloatToInt(market!.GetPrice(good));
            uint unitCost = (uint)FloatToInt(goodPrice * RepairPriceShare);
            float cost = unitCost * (1.0f - mounted.GetStatus()) * mounted.GetCount();
            Archetype.Equipment? equipmentArchetype = Archetype.GetEquipment(mounted.GetArchetypeId());
            if (equipmentArchetype == null || equipmentArchetype.IdsName == 0 || mounted.GetStatus() == 1.0f)
                continue;

            string? model;
            string? materials = null;
            ArchetypeClient.Root? clientArchetype = (ArchetypeClient.Root?)equipmentArchetype.ClientObject;
            GoodInfo? goodInfo = GoodList.FindById(good);
            if (goodInfo != null)
            {
                model = goodInfo.ItemIcon;
                if (string.IsNullOrEmpty(model))
                {
                    model = goodInfo.ShopArchetype;
                    if (clientArchetype != null && clientArchetype.MaterialLibraries.Count != 0)
                        materials = clientArchetype.MaterialLibraries[0].File;
                }
            }
            else
            {
                model = equipmentArchetype.ArchetypeFile;
                if (clientArchetype != null && clientArchetype.MaterialLibraries.Count != 0)
                    materials = clientArchetype.MaterialLibraries[0].File;
            }

            int repairPrice = FloatToInt(cost);
            if (repairPrice == 0)
                repairPrice = 1;
            _items.Add(new RepairItem { Type = RepairType.RepairEquipment, Id = mounted.GetId(), IdsName = equipmentArchetype.IdsName,
                Price = repairPrice, HealthPercent = FloatToInt(mounted.GetStatus() * 100.0f), IconModel = model, IconMaterials = materials,
                Checked = true });
        }

        _scroll!.SetScrollRange(0, _items.Count - 1);
    }

    private void Refresh()
    {
        string text;
        int row = 0;

        for (uint itemIndex = (uint)_scrollPosition; itemIndex < (uint)_items.Count; itemIndex++)
        {
            RepairItem item = _items[(int)itemIndex];
            _itemNames[row]!.Active = true;
            _itemPrices[row]!.Active = true;
            _checkBoxes[row]!.Active = true;
            _checkBoxFrames[row]!.Active = true;
            _iconFrames[row]!.Active = true;
            _smallIcons[row]!.Show();
            _textAreas[row]!.Active = true;
            _healthBars[row]!.Show();

            _itemNames[row]!.ReplaceTextIds(item.IdsName);
            text = item.Price.ToString(CultureInfo.InvariantCulture);
            _itemPrices[row]!.ReplaceText(text);
            _checkBoxes[row]!.SetState(!item.Checked);
            if (item.IconModel == null)
                _smallIcons[row]!.SetModel(s_blackBox, null);
            else
                _smallIcons[row]!.SetModel(item.IconModel, item.IconMaterials);

            _healthBars[row]!.SetAmount(100, item.HealthPercent);
            Rgba color = item.HealthPercent >= 70 ? s_healthGood : item.HealthPercent >= 30 ? s_healthDamaged : s_healthCritical;
            _healthBars[row]!.Color = color;

            if (++row >= RowCount)
                break;
        }

        for (; row < RowCount; row++)
        {
            _itemNames[row]!.ReplaceTextIds(0);
            _itemNames[row]!.Active = false;
            _itemPrices[row]!.ReplaceTextIds(0);
            _itemPrices[row]!.Active = false;
            _checkBoxes[row]!.Active = false;
            _checkBoxFrames[row]!.Active = false;
            _iconFrames[row]!.Active = false;
            _textAreas[row]!.Active = false;
            _healthBars[row]!.Hide();
            _checkBoxes[row]!.SetState(true);
            _smallIcons[row]!.Hide();
        }
    }

    private void Repair()
    {
        int total = GetTotal();
        if (Player.GetCash() < total)
            return;

        Player.RequestRemoveCash(total);
        List<CollisionGroupState> groups = [.. Player.GetCollisionGroups()!];
        EquipmentItemList equipment = Player.GetEquipment()!.Clone();
        bool groupsChanged = false;
        bool equipmentChanged = false;

        foreach (RepairItem item in _items)
        {
            if (!item.Checked)
                continue;
            switch (item.Type)
            {
                case RepairType.RepairHull:
                    Player.RequestHullStatus(1.0f);
                    break;

                case RepairType.RepairGroup:
                    foreach (ref CollisionGroupState group in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
                    {
                        if (group.Id == item.Id)
                        {
                            group.Health = 1.0f;
                            groupsChanged = true;
                        }
                    }
                    break;

                case RepairType.RepairEquipment:
                    foreach (EquipmentItem mounted in equipment.Equip)
                    {
                        if (mounted.GetId() == item.Id)
                        {
                            mounted.SetStatus(1.0f);
                            equipmentChanged = true;
                        }
                    }
                    break;
            }
        }

        if (groupsChanged)
            Player.RequestCollisionGroups(groups);
        if (equipmentChanged)
            Player.RequestEquipment(equipment);
        UpdateCash();
    }

    public override void Draw()
    {
        if (NeuroNet.IsUnavailable())
            return;

        int total = GetTotal();
        if (total == 0)
        {
            _notEnoughCash!.Hide();
            _repairButton!.Hide();
            _repairText!.Hide();
        }
        else
        {
            bool notEnough = total > Player.GetCash();
            _notEnoughCash!.SetShown(notEnough);
            _repairButton!.SetShown(!notEnough);
            _repairText!.SetShown(!notEnough);
        }

        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.ZOrder = OrderControls;
            if (_hoveredRow >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == _checkBoxFrames[_hoveredRow] || control == _iconFrames[_hoveredRow] || control == _textAreas[_hoveredRow])
                    window.ZOrder = OrderHover;
            }
        }

        WireControls.ShareSides(_iconFrames, RowCount);
        WireControls.ShareSides(_textAreas, RowCount);
        WireControls.ShareSides(_checkBoxFrames, RowCount);
        base.Draw();
    }

    public override void Update()
    {
        if (LocationController.Instance.CurrentBase == 0)
        {
            WindowManager.Destroy(this);
            return;
        }

        base.Update();
        if (_equipmentVersion != Player.GetEquipmentVersion() || _groupsVersion != Player.GetCollisionGroupsVersion()
            || Player.GetHullStatus() != _hullStatus)
        {
            _equipmentVersion = Player.GetEquipmentVersion();
            _groupsVersion = Player.GetCollisionGroupsVersion();
            _hullStatus = Player.GetHullStatus();
            BuildList();
            Refresh();
            UpdateTotal();
            UpdateCash();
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

    public static bool IsNeeded()
    {
        if (Player.GetHullStatus() != 1.0f)
            return true;

        foreach (CollisionGroupState group in Player.GetCollisionGroups()!)
        {
            if (group.Health != 1.0f)
                return true;
        }

        foreach (EquipmentItem mounted in Player.GetEquipment()!.Equip)
        {
            if (mounted.GetStatus() != 1.0f)
            {
                Archetype.Gun? gun = null;
                Archetype.ShieldGenerator? shield = null;
                if (HardpointTypes.OfEquipment(mounted.GetArchetypeId(), ref gun, ref shield) != (int)HardpointType.Cargo)
                    return true;
            }
        }
        return false;
    }

    internal const int RowCount = 9;
    internal const float RepairPriceShare = 0.3f;
    internal const uint IdsRepairTip = 0x438;
    internal const uint IdsRepair = 0x427;
    internal const uint IdsCheckTip = 0x43A;
    internal const uint IdsItemName = 0x3F6;
    internal const uint IdsItemPrice = 0x40E;
    internal const uint IdsHealthTip = 0x43C;
    internal const uint IdsListTitle = 0x4A8;
    internal const uint IdsToggleTip = 0x439;
    internal const uint IdsTotalCost = 0x4A9;
    internal const uint IdsNotEnoughCash = 0x4AA;
    internal const uint IdsHull = 0x428;
    internal const uint IdsCollisionGroup = 0x429;
    internal static readonly string? s_blackBox = "Interface\\NeuroNet\\Inventory\\repairblackbox.3db";
    internal static readonly Rgba s_healthGood = new(75, 194, 48, 255);
    internal static readonly Rgba s_healthDamaged = new(245, 234, 38, 255);
    internal static readonly Rgba s_healthCritical = new(255, 38, 38, 255);
    internal const uint OrderControls = 100;
    internal const uint OrderHover = 101;

    public enum RepairType
    {
        RepairHull = 0,
        RepairGroup = 1,
        RepairEquipment = 2,
    }

    public class RepairItem
    {
        public RepairType Type;
        public ushort Id;
        public uint IdsName;
        public int Price;
        public int HealthPercent;
        public string? IconModel;
        public string? IconMaterials;
        public bool Checked;
    }
}
