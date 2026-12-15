using System;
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
        Controls.TotalCost.ReplaceText(GetTotal().ToString(CultureInfo.InvariantCulture));
    }

    private void UpdateCash()
    {
        string text = "";
        NeuroNetInventory.FormatNumber(ref text, Player.GetCash(), ResourceStrings.IdsCreditsPrefix);
        Controls.PlayerCash.ReplaceText(text);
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
    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The repair window has no controls."); set; }
    private int _hoveredRow = -1;
    private int _equipmentVersion = -1;
    private int _groupsVersion = -1;
    private float _hullStatus = -1.0f;

    protected override void Destruct()
    {
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        SetModel("Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp", null);
        Size.Set(Object);

        Controls = new ControlSet(this);

        UpdateCash();
        ((Event.IHandler)this).AddCancel();
        return base.Setup(parent, setup);
    }

    public override void ShowAt(Vector offset)
    {
        SetOffset(offset);
        MoveTo(Transform.Translation);
        InterfaceSound.PlayOrRestart(InterfaceSoundId.WindowOpen);
    }

    public override void CloseVendorWindow()
    {
        Detach();
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == Controls.CheckBoxFrames[row]
                        || sender == Controls.IconFrames[row]
                        || sender == Controls.TextAreas[row]
                        || sender == Controls.CheckBoxes[row])
                    {
                        if (message == ControlNotification.MouseEnter)
                            _hoveredRow = row;
                        else if (_hoveredRow == row)
                            _hoveredRow = -1;
                        if (sender != Controls.CheckBoxFrames[row])
                            Controls.CheckBoxFrames[row].HandleMessage(message, null, 0);
                        if (sender != Controls.CheckBoxes[row])
                            Controls.CheckBoxes[row].HandleMessage(message, null, 0);
                        if (sender != Controls.IconFrames[row])
                            Controls.IconFrames[row].HandleMessage(message, null, 0);
                        if (sender != Controls.TextAreas[row])
                            Controls.TextAreas[row].HandleMessage(message, null, 0);
                        break;
                    }
                }
                break;

            case ControlNotification.ToggleChanged:
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == Controls.CheckBoxes[row])
                    {
                        uint index = (uint)(_scrollPosition + row);
                        if (index < (uint)_items.Count)
                            _items[(int)index].Checked = !Controls.CheckBoxes[row].State;
                    }
                }
                UpdateTotal();
                break;

            case ControlNotification.ScrollChanged:
                if (sender == Controls.Scroll)
                {
                    _scrollPosition = value;
                    Refresh();
                }
                break;

            case ControlNotification.Clicked:
                for (int row = 0; row < RowCount; row++)
                {
                    if (sender == Controls.IconFrames[row]
                        || sender == Controls.TextAreas[row])
                    {
                        Controls.CheckBoxes[row].SetState(!Controls.CheckBoxes[row].State);
                        HandleMessage(ControlNotification.ToggleChanged, Controls.CheckBoxes[row], 0);
                        return false;
                    }
                }
                if (sender == Controls.RepairButton)
                {
                    Repair();
                    Messaging.Say(NicknameId.Create("repair_complete"));
                    return false;
                }
                if (sender == Controls.CancelButton)
                {
                    Close();
                    return false;
                }
                if (sender == Controls.ToggleChecks)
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

        float repairCost = LocationController.Instance.RequiredCurrentBaseData.GetShipRepairCost();
        float hullStatus = Player.GetHullStatus();
        int price = 0;
        Archetype.Ship? ship = null;
        ArchetypeId shipArchetypeId = Player.GetShipArchetype();
        if (shipArchetypeId != ArchetypeId.None)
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

        foreach (CollisionGroupState group in Player.GetCollisionGroups())
        {
            if (group.Health == 1.0f)
                continue;
            StringId name = IdsCollisionGroup;
            int groupPrice = 0;
            Archetype.CollisionGroup? groupArchetype = ship != null ? ship.GetGroupById(group.Id) : null;
            if (groupArchetype != null)
            {
                name = NeuroNet.GetPartName(groupArchetype.Type);
                groupPrice = DoubleToInt((1.0f - group.Health) * (double)groupArchetype.HitPoints * repairCost);
            }
            if (groupPrice == 0)
                groupPrice = 1;
            _items.Add(new RepairItem { Type = RepairType.RepairGroup, Id = group.Id, IdsName = name, Price = groupPrice,
                HealthPercent = FloatToInt(group.Health * 100.0f), IconModel = null, IconMaterials = null, Checked = true });
        }

        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        foreach (EquipmentItem mounted in Player.GetEquipment().Equip)
        {
            Archetype.Gun? gun = null;
            Archetype.ShieldGenerator? shield = null;
            if (HardpointTypes.OfEquipment(mounted.GetArchetypeId(), ref gun, ref shield) == HardpointType.Cargo)
                continue;

            GoodId good = GoodList.GetGoodId(mounted.GetArchetypeId());
            uint goodPrice = (uint)FloatToInt(market.GetPrice(good));
            uint unitCost = (uint)FloatToInt(goodPrice * RepairPriceShare);
            float cost = unitCost * (1.0f - mounted.GetStatus()) * mounted.GetCount();
            Archetype.Equipment? equipmentArchetype = Archetype.GetEquipment(mounted.GetArchetypeId());
            if (equipmentArchetype == null || equipmentArchetype.IdsName == StringId.None || mounted.GetStatus() == 1.0f)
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

        Controls.Scroll.SetScrollRange(0, _items.Count - 1);
    }

    private void Refresh()
    {
        string text;
        int row = 0;

        for (uint itemIndex = (uint)_scrollPosition; itemIndex < (uint)_items.Count; itemIndex++)
        {
            RepairItem item = _items[(int)itemIndex];
            Controls.ItemNames[row].Active = true;
            Controls.ItemPrices[row].Active = true;
            Controls.CheckBoxes[row].Active = true;
            Controls.CheckBoxFrames[row].Active = true;
            Controls.IconFrames[row].Active = true;
            Controls.SmallIcons[row].Show();
            Controls.TextAreas[row].Active = true;
            Controls.HealthBars[row].Show();

            Controls.ItemNames[row].ReplaceTextIds(item.IdsName);
            text = item.Price.ToString(CultureInfo.InvariantCulture);
            Controls.ItemPrices[row].ReplaceText(text);
            Controls.CheckBoxes[row].SetState(!item.Checked);
            if (item.IconModel == null)
                Controls.SmallIcons[row].SetModel(s_blackBox, null);
            else
                Controls.SmallIcons[row].SetModel(item.IconModel, item.IconMaterials);

            Controls.HealthBars[row].SetAmount(100, item.HealthPercent);
            Rgba color = item.HealthPercent >= GoodHealthPercent ? s_healthGood : item.HealthPercent >= DamagedHealthPercent ? s_healthDamaged : s_healthCritical;
            Controls.HealthBars[row].Color = color;

            if (++row >= RowCount)
                break;
        }

        for (; row < RowCount; row++)
        {
            Controls.ItemNames[row].ReplaceTextIds(StringId.None);
            Controls.ItemNames[row].Active = false;
            Controls.ItemPrices[row].ReplaceTextIds(StringId.None);
            Controls.ItemPrices[row].Active = false;
            Controls.CheckBoxes[row].Active = false;
            Controls.CheckBoxFrames[row].Active = false;
            Controls.IconFrames[row].Active = false;
            Controls.TextAreas[row].Active = false;
            Controls.HealthBars[row].Hide();
            Controls.CheckBoxes[row].SetState(true);
            Controls.SmallIcons[row].Hide();
        }
    }

    private void Repair()
    {
        int total = GetTotal();
        if (Player.GetCash() < total)
            return;

        Player.RequestRemoveCash(total);
        List<CollisionGroupState> groups = [.. Player.GetCollisionGroups()];
        EquipmentItemList equipment = Player.GetEquipment().Clone();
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
            Controls.NotEnoughCash.Hide();
            Controls.RepairButton.Hide();
            Controls.RepairText.Hide();
        }
        else
        {
            bool notEnough = total > Player.GetCash();
            Controls.NotEnoughCash.SetShown(notEnough);
            Controls.RepairButton.SetShown(!notEnough);
            Controls.RepairText.SetShown(!notEnough);
        }

        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.ZOrder = NeuroNet.OrderControls;
            if (_hoveredRow >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == Controls.CheckBoxFrames[_hoveredRow] || control == Controls.IconFrames[_hoveredRow] || control == Controls.TextAreas[_hoveredRow])
                    window.ZOrder = NeuroNet.OrderHover;
            }
        }

        WireControls.ShareSides(Controls.IconFrames, RowCount);
        WireControls.ShareSides(Controls.TextAreas, RowCount);
        WireControls.ShareSides(Controls.CheckBoxFrames, RowCount);
        base.Draw();
    }

    public override void Update()
    {
        if (LocationController.Instance.CurrentBase == BaseId.None)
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

    public virtual bool Handle(UserCommand @event)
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

        foreach (CollisionGroupState group in Player.GetCollisionGroups())
        {
            if (group.Health != 1.0f)
                return true;
        }

        foreach (EquipmentItem mounted in Player.GetEquipment().Equip)
        {
            if (mounted.GetStatus() != 1.0f)
            {
                Archetype.Gun? gun = null;
                Archetype.ShieldGenerator? shield = null;
                if (HardpointTypes.OfEquipment(mounted.GetArchetypeId(), ref gun, ref shield) != HardpointType.Cargo)
                    return true;
            }
        }
        return false;
    }

    private sealed class ControlSet
    {
        public readonly WireButtonControl RepairButton;
        public readonly ButtonControl CancelButton;
        public readonly ToggleButtonControl[] CheckBoxes = new ToggleButtonControl[RowCount];
        public readonly WireButtonControl[] CheckBoxFrames = new WireButtonControl[RowCount];
        public readonly WireButtonControl[] IconFrames = new WireButtonControl[RowCount];
        public readonly StaticControl[] SmallIcons = new StaticControl[RowCount];
        public readonly WireButtonControl[] TextAreas = new WireButtonControl[RowCount];
        public readonly TextControl[] ItemNames = new TextControl[RowCount];
        public readonly TextControl[] ItemPrices = new TextControl[RowCount];
        public readonly CargoBarControl[] HealthBars = new CargoBarControl[RowCount];
        public readonly UIScroll Scroll;
        public readonly ButtonControl ToggleChecks;
        public readonly TextControl TotalCost;
        public readonly TextControl RepairText;
        public readonly TextControl PlayerCash;
        public readonly TextControl NotEnoughCash;

        public ControlSet(NeuroNetRepair window)
        {
            string name;
            RepairButton = window.CreateButton("RepairOkButton", "ui_execute_transaction", new Vector(0.0f, -0.204f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, IdsRepairTip, UserCommand.None);
            RepairButton.Hide();
            RepairText = window.CreateText("RepairText", "ButtonText", new Vector(0.0f, -0.216f, 0.0f), null, 0.265f, 0.06f, IdsRepair, TextAlignment.Center, StringId.None, false);
            RepairText.Hide();
            CancelButton = window.CreateButtonControl("RepairCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.22f, 0.231f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, ResourceStrings.IdsCancel, StringId.None, UserCommand.None);

            for (int row = 0; row < RowCount; row++)
            {
                float rowY = 0.141f - row * 0.0282f;
                float checkY = 0.14f - row * 0.0282f;
                name = $"RepairCheckBox{row}";
                CheckBoxes[row] = window.CreateToggleButton(name, "Interface\\NeuroNet\\Inventory\\check.3db", s_blackBox,
                    "ui_select_item", null, new Vector(-0.215f, checkY, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false,
                    true, IdsCheckTip, StringId.None);
                name = $"RepairCheckBoxFrame{row}";
                CheckBoxFrames[row] = window.CreateButton(name, "ui_select_item", new Vector(-0.215f, checkY, 0.0f),
                    new Vector(0.014f, 0.014f, 0.0f), false, StringId.None, UserCommand.None);

                name = $"RepairIconFrames{row}";
                IconFrames[row] = window.CreateButton(name, "ui_select_item", new Vector(-0.176f, rowY, 0.0f),
                    new Vector(0.014f, 0.014f, 0.0f), false, StringId.None, UserCommand.None);
                name = $"RepairSmallIcons{row}";
                SmallIcons[row] = window.CreateStatic(name, s_blackBox, new Vector(-0.176f, rowY, -1.1f), null,
                    new Vector(0.014f, 0.014f, 0.0f), false, false, false, true, false, true, 110);
                SmallIcons[row].Pickable = false;
                name = $"RepairTextArea{row}";
                TextAreas[row] = window.CreateButton(name, "ui_select_item", new Vector(0.02f, rowY, 0.0f), new Vector(0.171f, 0.014f, 0.0f),
                    false, StringId.None, UserCommand.None);

                name = $"RepairItemName{row}";
                ItemNames[row] = window.CreateText(name, "ItemName", new Vector(-0.01f, rowY, 0.0f), null, 0.27f, 0.03f, IdsItemName, TextAlignment.Near, StringId.None, false);
                name = $"RepairItemPrice{row}";
                ItemPrices[row] = window.CreateText(name, "ItemName", new Vector(0.136f, rowY, 0.0f), null, 0.105f, 0.03f, IdsItemPrice, TextAlignment.Far, StringId.None, false);
                name = $"RepairItemDamage{row}";
                HealthBars[row] = window.CreateCargobar(name, "", new Vector(-0.176f, 0.13f - row * 0.0282f, 0.001f), null,
                    new Vector(0.014f, 0.002f, 0.0f), IdsHealthTip, InterfaceColors.Green);
                HealthBars[row].Frame = false;
            }

            Scroll = window.CreateScroll("RepairScroll", new Vector(0.19f, 0.14f, -1.0f), 0.018f, 0.23f, 0, 5, RowCount, false);
            window.CreateText("RepairList", "PageHeader", new Vector(0.01f, 0.233f, 0.0f), null, 0.483f, 0.03f, IdsListTitle, TextAlignment.Center, StringId.None, false);
            ToggleChecks = window.CreateButtonControl("RepairToggleChecks", "Interface\\NeuroNet\\Inventory\\checktoggle.3db",
                null, "ui_select_item", null, new Vector(-0.215f, -0.13f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
                false, false, IdsToggleTip, StringId.None, UserCommand.None);
            PlayerCash = window.CreateText("RepairPlayerCash", "Normal", new Vector(0.005f, 0.192f, 0.0f), null, 0.488f, 0.03f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            window.CreateText("RepairTotalCostText", "Normal", new Vector(-0.067f, -0.13f, 0.0f), null, 0.15f, 0.03f, IdsTotalCost, TextAlignment.Near, StringId.None, false);
            TotalCost = window.CreateText("RepairTotalCost", "Normal", new Vector(0.12f, -0.13f, 0.0f), null, 0.15f, 0.03f, StringId.None, TextAlignment.Far, StringId.None, false);
            NotEnoughCash = window.CreateText("RepairNotEnoughCash", "Normal", new Vector(0.005f, -0.195f, 0.0f), null, 0.488f,
                0.03f, IdsNotEnoughCash, TextAlignment.Center, StringId.None, false);
            NotEnoughCash.Hide();
        }
    }

    internal const int RowCount = 9;
    internal const float RepairPriceShare = 0.3f;
    internal const StringId IdsRepairTip = (StringId)0x438;
    internal const StringId IdsRepair = (StringId)0x427;
    internal const StringId IdsCheckTip = (StringId)0x43A;
    internal const StringId IdsItemName = (StringId)0x3F6;
    internal const StringId IdsItemPrice = (StringId)0x40E;
    internal const StringId IdsHealthTip = (StringId)0x43C;
    internal const StringId IdsListTitle = (StringId)0x4A8;
    internal const StringId IdsToggleTip = (StringId)0x439;
    internal const StringId IdsTotalCost = (StringId)0x4A9;
    internal const StringId IdsNotEnoughCash = (StringId)0x4AA;
    internal const StringId IdsHull = (StringId)0x428;
    internal const StringId IdsCollisionGroup = (StringId)0x429;
    internal static readonly string s_blackBox = "Interface\\NeuroNet\\Inventory\\repairblackbox.3db";
    internal static readonly Rgba s_healthGood = new(75, 194, 48, 255);
    internal static readonly Rgba s_healthDamaged = new(245, 234, 38, 255);
    internal static readonly Rgba s_healthCritical = new(255, 38, 38, 255);

    public enum RepairType
    {
        RepairHull,
        RepairGroup,
        RepairEquipment,
    }

    public class RepairItem
    {
        public RepairType Type;
        public ushort Id;
        public StringId IdsName;
        public int Price;
        public int HealthPercent;
        public string? IconModel;
        public string? IconMaterials;
        public bool Checked;
    }

    internal const int GoodHealthPercent = 70;
    internal const int DamagedHealthPercent = 30;
}
