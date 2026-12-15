using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Game.Common;

namespace Liberty.Client.Screens;

public class NeuroNetInventory : WindowControl
{
    public InventoryCategory ShownCategory;
    public InventoryItems Items = new();
    public bool IsDealer;
    public NeuroNetDealer? Dealer;
    public WindowControl[]? TransferRow;
    public TextControl? Title;
    public int ChosenPrice;
    public int ChosenCount;
    public ArchetypeId ChosenArchetypeId;
    public CacheString FreeHardpoint = new();
    public InformationPanes? Panes;
    public int SelectedRow;
    public EquipmentItemList OpeningEquipment = new();
    public WindowControl? CashText;
    public bool Traded;
    public bool BoughtMountable;
    public GoodId LastBoughtGoodId;
    public bool BoughtCargo;
    public bool BoughtCargoListed;
    public uint FirstShownRow;
    public uint ListedRowCount;
    public int HoverRow;
    public WindowControl? ScrollBar;
    public WindowControl?[] Tabs = new WindowControl?[TabCount];
    public WindowControl?[] RowNames = new WindowControl?[RowsPerPage];
    public WindowControl?[] RowViews = new WindowControl?[RowsPerPage];
    public WindowControl?[] RowPrices = new WindowControl?[RowsPerPage];
    public WindowControl?[] RowCounts = new WindowControl?[RowsPerPage];
    public WindowControl?[] RowButtons = new WindowControl?[RowsPerPage];
    public StaticControl?[] RowMeshes = new StaticControl?[RowsPerPage];
    public WindowControl?[] RowDeals = new WindowControl?[RowsPerPage];
    public CargoBarControl?[] RowDamage = new CargoBarControl?[RowsPerPage];
    public ToggleButtonControl?[] RowMountToggles = new ToggleButtonControl?[RowsPerPage];
    public WindowControl?[] RowMissionTexts = new WindowControl?[RowsPerPage];
    public WindowControl? JettisonButton;
    public RichTextWindow? InformationText;
    private RichTextWindow RequiredInformationText =>
        InformationText ?? throw new InvalidOperationException("The window has no information text.");
    public WindowControl? EmptyCargoBar;
    public WindowControl? FullCargoBar;
    public WindowControl? SelectedCargoBar;
    public WindowControl? CloseButton;
    public WindowControl? CargoLabel;
    public bool ShowShip;
    public bool RefreshPending;
    public ArchetypeId ShownArchetypeId;
    public StringId ShownInfocardIds;
    public EquipmentItem? SelectedItem;
    public string ScratchText = "";
    public string CargoToolTipFormat = "";
    public int ListedEquipmentVersion;
    public int ShownCollisionGroupsVersion;
    public int PendingVolume;
    public float JettisonTimer;
    private WindowControl[]? _jettisonDialog;
    private WindowControl[] JettisonDialog =>
        _jettisonDialog ?? throw new InvalidOperationException("The window has no jettison dialog.");
    public int JettisonCount;
    public int JettisonMaximum;
    public WindowControl? InfocardTitle;
    public ushort ItemIdToChoose;
    public EquipmentItem MissingAmmoItem = new();
    public WindowControl? TradeRouteText;
    public WindowControl? TradeRouteButton;

    public NeuroNetInventory()
    {
        Reset();
    }

    protected override void Destruct()
    {
        if (Dealer != null)
        {
            WindowManager.SetParent(Dealer, null);
            WindowManager.Destroy(Dealer);
            Dealer = null;
            NavBar.RestoreEntries();
        }
        NeuroNet.SetWindowPosition(UserCommand.Inventory, new Vector(0.0f, 0.076f, -1.288f));
        OpeningEquipment.Delete();
        Items.Delete();
        base.Destruct();
    }

    public void Reset()
    {
        FirstShownRow = 0;
        ListedRowCount = unchecked((uint)(-1));
        SelectedRow = -1;
        HoverRow = -1;
        SelectedItem = null;
        ScrollBar = null;
        CashText = null;
        for (int tabIndex = 0; tabIndex < Tabs.Length; tabIndex++)
        {
            Tabs[tabIndex] = null;
        }
        JettisonButton = null;
        InformationText = null;
        EmptyCargoBar = null;
        SelectedCargoBar = null;
        FullCargoBar = null;
        CloseButton = null;
        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
        {
            RowNames[rowIndex] = null;
            RowViews[rowIndex] = null;
            RowPrices[rowIndex] = null;
            RowCounts[rowIndex] = null;
            RowButtons[rowIndex] = null;
            RowMeshes[rowIndex] = null;
            RowDeals[rowIndex] = null;
            RowMissionTexts[rowIndex] = null;
            RowDamage[rowIndex] = null;
            RowMountToggles[rowIndex] = null;
        }
        ListedEquipmentVersion = -1;
        ShownCollisionGroupsVersion = -1;
        ShowShip = false;
        RefreshPending = false;
        IsDealer = false;
        Dealer = null;
        TransferRow = null;
        ChosenPrice = 0;
        ChosenCount = 0;
        PendingVolume = 0;
        ChosenArchetypeId = ArchetypeId.None;
        CargoLabel = null;
        JettisonTimer = 0.0f;
        Panes = null;
        _jettisonDialog = null;
        JettisonCount = 1;
        JettisonMaximum = 1;
        InfocardTitle = null;
        ItemIdToChoose = SubObjectIds.None;
        BoughtMountable = false;
        Traded = false;
        BoughtCargo = false;
        BoughtCargoListed = false;
        ShownArchetypeId = ArchetypeId.None;
        ShownInfocardIds = StringId.None;
        TradeRouteButton = null;
        TradeRouteText = null;
    }

    public virtual void CreateControls()
    {
        string name;
        bool showTabs = true;
        bool commodityTab = true;
        Vector origin = new Vector(0.0f, 0.0f, 0.0f);
        Vector tabOrigin = new Vector(0.0f, 0.0f, 0.0f);
        bool standalone = false;
        float priceOffset = 0.025f;
        if (Dealer != null)
        {
            SetModel("Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp", null);
            Size = new WindowSize(0.66f, 0.397f, 0.0f);
            MouseAreaOffset = new Vector(0.64f, -0.398f, 0.0f);
            if (Dealer.Mode == DealerKind.Commodities)
            {
                commodityTab = showTabs = false;
                priceOffset = 0.0f;
            }
            else if (Dealer.Mode == DealerKind.Equipment)
                commodityTab = false;
        }
        else if (!IsDealer)
        {
            SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
            CloseButton = CreateButtonControl("Inventory_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
            Size.Set(Object);
            origin = new Vector(-0.43f, 0.258f, 0.0f);
            tabOrigin = new Vector(-0.43f, 0.244f, 0.0f);
            standalone = true;
        }
        if (Player.GetShipArchetype() == ArchetypeId.None && Dealer == null)
            commodityTab = showTabs = false;

        if (standalone)
            CreateText("PlayerTitle", "PageHeader", new Vector(-0.42f, 0.261f, 0.0f), null, 0.839f, 0.03f, IdsInventoryTitle, TextAlignment.Center,
                StringId.None, true);
        else
            CreateText("PlayerTitle", "PageHeader", origin + new Vector(0.219f, -0.039f, 0.0f), null, 0.394f, 0.03f, IdsInventoryTitle, TextAlignment.Center, StringId.None, false);
        CreateText("PlayerCash", "SubHeader", origin + new Vector(0.219f, -0.072f, 0.0f), null, 0.394f, 0.03f, StringId.None, TextAlignment.Center,
            StringId.None, false);

        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
        {
            int row = rowIndex + 1;
            float rowOffset = rowIndex * -0.068f;
            name = $"ItemButton{row}";
            CreateButton(name, "ui_item_select", origin + new Vector(0.067f, rowOffset - 0.131f, 0.0f), new Vector(0.035f, 0.0335f, 0.0f),
                false, StringId.None, UserCommand.None);
            name = $"ItemView0{row}";
            CreateButton(name, "ui_item_select", origin + new Vector(0.248f, rowOffset - 0.131f, 0.0f), new Vector(0.138f, 0.034f, 0.0f),
                false, StringId.None, UserCommand.None);
            name = $"ItemMesh{row}";
            CreateStatic(name, "equipment\\models\\weapons\\li_rad_launcher.cmp", origin + new Vector(0.067f, rowOffset - 0.131f, 0.0f),
                null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, 0x50);
            name = $"ItemName0{row}";
            CreateText(name, "ItemName", origin + new Vector(0.256f, rowOffset - 0.118f, 0.0f), null, 0.27f, 0.04f, StringId.None, TextAlignment.Near, StringId.None,
                false);
            name = $"ItemQuantity0{row}";
            CreateText(name, "ItemName", origin + new Vector(0.171f, rowOffset - 0.148f, 0.0f), null, 0.1f, 0.04f, StringId.None, TextAlignment.Near, IdsQuantityTip,
                false);
            name = $"EquipToggle{row}";
            CreateToggleButton(name, "Interface\\neuronet\\inventory\\unmount.3db",
                "Interface\\neuronet\\inventory\\mount.3db", null, null, origin + new Vector(0.047f, rowOffset - 0.11f, 0.001f),
                null, new Vector(0.012f, 0.012f, 0.0f), false, false, IdsUnmountedTip, IdsMountedTip);
            name = $"ItemDamage{row}";
            CreateCargobar(name, "", origin + new Vector(0.067f, rowOffset - 0.158f, 0.001f), null, new Vector(0.03f, 0.003f, 0.0f),
                NeuroNetRepair.IdsHealthTip, InterfaceColors.Green);
            name = $"ItemPrice0{row}";
            CreateText(name, "ItemName", origin + new Vector(priceOffset + 0.293f, rowOffset - 0.152f, 0.0f), null, 0.12f, 0.04f,
                IdsUnitSellPrice, TextAlignment.Far, IdsUnitSellPrice, false);
            if (Dealer != null && Dealer.Mode == DealerKind.Commodities)
            {
                name = $"ItemGoodDeal0{row}";
                CreateStatic(name, "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
                    origin + new Vector(0.365f, rowOffset - 0.148f, 0.001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
                    true, false, false, 0);
            }
            name = $"CargoMissionText{row}";
            RowMissionTexts[rowIndex] = CreateText(name, "ItemName", origin + new Vector(0.183f, rowOffset - 0.131f, 0.0f), null, 0.17f,
                0.04f, StringId.None, TextAlignment.Far, StringId.None, true);
        }
        if (standalone)
            CreateRichText("InfoCard_Info", 0.36f, 0.31f, new Vector(0.027f, 0.151f, 0.0f), true);
        CreateScroll("Inventory_Scroll", origin + new Vector(0.3989f, -0.099f, 0.0f), 0.019f, 0.335f, 0, RowsPerPage, RowsPerPage, false);

        if (showTabs)
        {
            CreateButtonControl("Filter_Weapons", "Interface\\NeuroNet\\Inventory\\weaponsicon.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.226f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, false, IdsWeaponsTip, StringId.None, UserCommand.None);
            CreateButtonControl("Filter_Ammo", "Interface\\NeuroNet\\Inventory\\ammo.3db", null, "ui_filter_select",
                null, tabOrigin + new Vector(0.26f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f), false, false,
                IdsAmmunitionTip, StringId.None, UserCommand.None);
            CreateButtonControl("Filter_Equipment", "Interface\\NeuroNet\\Inventory\\equipmenticon.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.294f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, false, IdsExternalEquipmentTip, StringId.None, UserCommand.None);
            CreateButtonControl("Filter_CargoBay", "Interface\\NeuroNet\\Inventory\\cargobay.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.33f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, false, IdsInternalEquipmentTip, StringId.None, UserCommand.None);
        }
        if (commodityTab)
            CreateButtonControl("Filter_Commodity", "Interface\\NeuroNet\\Inventory\\commodities.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.364f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, false, IdsCommoditiesTip, StringId.None, UserCommand.None);
        if (standalone)
        {
            TradeRouteButton = CreateButton("TradeRouteButton", "ui_item_select", origin + new Vector(0.641f, -0.455f, 0.0f),
                new Vector(0.146f, 0.026f, 0.0f), false, IdsTradeRoutesTip, UserCommand.None);
            TradeRouteText = CreateText("TradeRouteText", "ButtonText", origin + new Vector(0.54f, -0.433f, 0.0f), null,
                0.201f, 0.06f, IdsTradeRoutes, TextAlignment.Center, StringId.None, true);
        }

        if (Player.GetShipArchetype() != ArchetypeId.None)
        {
            Vector barPosition = tabOrigin + new Vector(0.0984f, -0.453f, 0.0f);
            FullCargoBar = CreateStatic("Full_Cargobar", "Interface\\NeuroNet\\Inventory\\cargofull.3db", barPosition,
                null, new Vector(0.06f, 0.014f, 0.0f), false, false, false, true, false, false, 0);
            FullCargoBar.ToolTip = IdsCargoSpace;
            EmptyCargoBar = CreateStatic("Empty_Cargobar", "Interface\\NeuroNet\\Inventory\\cargoempty.3db", barPosition,
                null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            EmptyCargoBar.Hide();
            SelectedCargoBar = CreateStatic("SelectedCargobar", "Interface\\NeuroNet\\Inventory\\cargoselected.3db",
                barPosition, null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            SelectedCargoBar.Hide();
            CargoLabel = CreateText("CargoLabel", "Normal", tabOrigin + new Vector(0.166f, -0.489f, 0.0f), null, 0.26f, 0.06f,
                IdsCargoSpace, TextAlignment.Near, StringId.None, false);
        }
        CreateShipView("ShipView_Control", new Vector(0.0f, 0.0f, 0.0f), origin + new Vector(0.25f, -0.245f, 0.0f),
            new Vector(0.0f, 0.0f, 0.0f), new Vector(0.13f, -0.147f, 0.0f), null, InterfaceColors.LightBlueAlpha,
            new Rgba(0xFF, 0xFF, 0xFF, 0xFF)).Hide();
        if (Player.GetShipArchetype() != ArchetypeId.None)
        {
            if (standalone)
                InfocardTitle = CreateText("Infocard_Title", "SubHeader", new Vector(0.027f, 0.202f, 0.0f), null, 0.364f, 0.016f,
                    IdsShipInfocard, TextAlignment.Center, StringId.None, true);
            else if (Dealer != null && Dealer.Mode != DealerKind.Commodities)
                CreateButtonControl("ShipView_Info", "Interface\\NeuroNet\\Inventory\\question.3db", null,
                    "ui_open_infocard", null, new Vector(0.478f, -0.424f, 0.388f), null, new Vector(0.012f, 0.012f, 0.0f), false,
                    false, IdsShipInfocardTip, StringId.None, UserCommand.None);
        }
        if (LocationController.Instance.CurrentBase != BaseId.None)
            return;

        CreateButtonControl("JettisonButton", "Interface\\NeuroNet\\Inventory\\INV_dump.3db", null, "ui_item_select",
            null, origin + new Vector(0.42f, -0.076f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false, IdsJettisonTip, StringId.None, UserCommand.None);
        WindowControl[] dialog = new WindowControl[JettisonSlotCount];
        dialog[JettisonTitleSlot] = CreateText("Inv_Jettison_Title", "SubHeader", origin + new Vector(0.62f, -0.121f, 0.0f), null,
            0.26f, 0.016f, IdsJettisonQuestion, TextAlignment.Center, StringId.None, false);
        UIScroll slider = CreateScroll("JettisonQuantitySlider", origin + new Vector(0.494f, -0.182f, 0.0f), 0.253f, 0.019f,
            0, RowsPerPage, 1, true);
        dialog[JettisonSliderSlot] = slider;
        slider.Discrete = true;
        slider.Page = 1.0f;
        dialog[JettisonQuantityTextSlot] = CreateText("JettisonQuantityText", "Normal", origin + new Vector(0.706f, -0.258f, 0.0f), null,
            0.384f, 0.06f, IdsQuantityLabel, TextAlignment.Near, StringId.None, false);
        EditControl jettisonEdit = CreateEdit("JettisonQuantityEdit", "Normal", origin + new Vector(0.864f, -0.258f, 0.0f),
            null, 0.384f, 0.06f, StringId.None, TextAlignment.Near, StringId.None);
        dialog[JettisonQuantityEditSlot] = jettisonEdit;
        jettisonEdit.StartEditing(8);
        jettisonEdit.SetDigitsOnly();
        dialog[JettisonCancelButtonSlot] = CreateButton("JettisonCancelButton", "ui_item_select", origin + new Vector(0.621f, -0.319f, 0.0f),
            new Vector(0.104f, 0.026f, 0.0f), false, IdsCancelJettisonTip, UserCommand.None);
        dialog[JettisonCancelTextSlot] = CreateText("JettisonCancelText", "ButtonText", origin + new Vector(0.52f, -0.297f, 0.0f), null,
            0.201f, 0.06f, ResourceStrings.IdsCancel, TextAlignment.Center, StringId.None, true);
        dialog[JettisonAcceptButtonSlot] = CreateButton("JettisonAcceptButton", "ui_item_select", origin + new Vector(0.621f, -0.391f, 0.0f),
            new Vector(0.104f, 0.026f, 0.0f), false, IdsAcceptJettisonTip, UserCommand.None);
        dialog[JettisonAcceptTextSlot] = CreateText("JettisonAcceptText", "ButtonText", origin + new Vector(0.52f, -0.369f, 0.0f), null,
            0.201f, 0.06f, IdsJettison, TextAlignment.Center, StringId.None, true);
        _jettisonDialog = dialog;
        JettisonCount = 1;
        JettisonMaximum = 100;
        ShowJettisonDialog(false);
    }

    public void Deselect()
    {
        SelectedRow = -1;
        SelectedItem = null;
        Items.Show(null);
        ShowJettisonDialog(false);
        if (Dealer != null)
        {
            Dealer.ShownArchetypeId = ArchetypeId.None;
            Dealer.ShownInfocardIds = StringId.None;
        }
    }

    public void ShowJettisonDialog(bool show)
    {
        if (_jettisonDialog == null)
            return;

        foreach (WindowControl control in _jettisonDialog)
        {
            if (show)
                control.Show();
            else
                control.Hide();
        }
        if (InformationText != null && InfocardTitle != null)
        {
            if (show)
            {
                InformationText.Hide();
                InfocardTitle.Hide();
            }
            else
            {
                InformationText.Show();
                InfocardTitle.Show();
            }
        }
    }

    public virtual bool IsScanner()
    {
        return false;
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Hud) || RefreshPending)
            return;

        int hoveredPageRow = -1;
        if (HoverRow >= 0)
        {
            hoveredPageRow = (int)((uint)HoverRow - FirstShownRow);
            if (hoveredPageRow < 0 || hoveredPageRow >= RowsPerPage)
                hoveredPageRow = -1;
        }
        int chosenPageRow = -1;
        if (SelectedRow >= 0)
        {
            chosenPageRow = (int)((uint)SelectedRow - FirstShownRow);
            if (chosenPageRow < 0 || chosenPageRow >= RowsPerPage)
                chosenPageRow = -1;
        }
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.ZOrder = 0;
            if (hoveredPageRow >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == RowButtons[hoveredPageRow] || control == RowViews[hoveredPageRow] || control == RowDamage[hoveredPageRow] ||
                    control == RowMountToggles[hoveredPageRow] || control == RowMeshes[hoveredPageRow])
                    window.ZOrder = 1;
            }
            if (chosenPageRow >= 0)
            {
                WindowControl? control = window.AsControl();
                if (control == RowButtons[chosenPageRow] || control == RowViews[chosenPageRow] || control == RowDamage[chosenPageRow] ||
                    control == RowMountToggles[chosenPageRow] || control == RowMeshes[chosenPageRow])
                    window.ZOrder = 2;
            }
        }
        WireButtonControl?[] wires = new WireButtonControl?[RowsPerPage];
        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
            wires[rowIndex] = (WireButtonControl?)RowButtons[rowIndex];
        WireControls.ShareSides(wires, RowsPerPage);
        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
            wires[rowIndex] = (WireButtonControl?)RowViews[rowIndex];
        WireControls.ShareSides(wires, RowsPerPage);
        base.Draw();

        if (EmptyCargoBar == null || FullCargoBar == null || SelectedCargoBar == null)
            return;

        int freedVolume = 0;
        if (PendingVolume == 0 && Dealer != null && Dealer.ChosenArchetypeId != ArchetypeId.None)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(Dealer.ChosenArchetypeId);
            if (archetype != null)
            {
                if (SelectedRow != -1)
                {
                    PendingVolume = FloatToInt(Dealer.Quantity * archetype.Volume);
                    if (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment)
                    {
                        EquipmentItem? item = GetSelectedItem();
                        if (IsDealer || (item != null && item.IsEquipped()))
                            PendingVolume = 0;
                    }
                }
                else
                {
                    PendingVolume = 0;
                    if (FreeHardpoint.Value.Length == 0)
                        freedVolume = FloatToInt(Dealer.Quantity * archetype.Volume);
                    if (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment)
                        freedVolume = 0;
                }
            }
        }

        float capacity = 0.0f, used = 0.0f;
        Items.GetCargo(ref capacity, ref used);
        float freeShare = 0.0f;
        float pendingVolumeShare = 0.0f;
        float freedVolumeShare = 0.0f;
        if (capacity > 0.0f)
        {
            float scale = 1.0f / capacity;
            freeShare = (capacity - used) * scale;
            pendingVolumeShare = PendingVolume * scale;
            freedVolumeShare = freedVolume * scale;
        }

        WindowControl bar = FullCargoBar;
        WindowSize size = bar.Size;
        float width = size.X + size.X;
        float freeEdge = size.X - width * freeShare;
        if (PendingVolume > 0 || freedVolume > 0)
        {
            float end;
            if (PendingVolume > 0)
            {
                if (pendingVolumeShare < 0.025f)
                    pendingVolumeShare = 0.025f;
                end = freeEdge - width * pendingVolumeShare;
            }
            else
            {
                end = freeEdge;
                freeEdge = width * freedVolumeShare + freeEdge;
            }
            RenderHost.Pipeline.SetZEnable(true);
            RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.Always);
            RenderHost.Pipeline.SetZWriteEnable(true);
            OpenGl.WorldTransform(null, new Transform(bar.Transform.Orientation, bar.Transform.Translation + bar.Offset));
            OpenGl.Disable(GlCapability.Texture2D);
            OpenGl.Enable(GlCapability.Blend);
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceColor);
            OpenGl.Color4ub(0, 0, 0, 10);
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.Vertex3f(end, size.Y, 0.001f);
            OpenGl.Vertex3f(end, -size.Y, 0.001f);
            OpenGl.Vertex3f(-size.X, -size.Y, 0.001f);
            OpenGl.Vertex3f(-size.X, size.Y, 0.001f);
            OpenGl.End();
            RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.LessEqual);
            RenderHost.Pipeline.SetZWriteEnable(false);
            bar = SelectedCargoBar;
            RenderHost.Renderer.RenderInstance(WindowManager.Camera, bar.Object.Instance, 1.0f, default, null, null);
        }

        RenderHost.Pipeline.SetZEnable(true);
        RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.Always);
        RenderHost.Pipeline.SetZWriteEnable(true);
        OpenGl.WorldTransform(null, new Transform(bar.Transform.Orientation, bar.Transform.Translation + bar.Offset));
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceColor);
        OpenGl.Color4ub(0, 0, 0, 10);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.Vertex3f(freeEdge, size.Y, 0.001f);
        OpenGl.Vertex3f(freeEdge, -size.Y, 0.001f);
        OpenGl.Vertex3f(-size.X, -size.Y, 0.001f);
        OpenGl.Vertex3f(-size.X, size.Y, 0.001f);
        OpenGl.End();
        RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.LessEqual);
        RenderHost.Renderer.RenderInstance(WindowManager.Camera, EmptyCargoBar.Object.Instance, 1.0f, default, null, null);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.HandlesToolTip:
            {
                WindowControl? control = sender;
                if (FullCargoBar is { } cargoBar && control == cargoBar)
                {
                    float capacity = 0.0f, used = 0.0f;
                    Items.GetCargo(ref capacity, ref used);
                    ResourceStrings.Load(IdsCargoSpaceFormat, ref CargoToolTipFormat, 255);
                    ScratchText = ResourceFormat.FormatWide(CargoToolTipFormat, FloatToInt(capacity - used), FloatToInt(capacity));
                    using ToolTipInfo tip = new();
                    tip.Text.Assign(ScratchText);
                    tip.Id = (int)IdsCargoSpace;
                    tip.TextId = IdsCargoSpace;
                    tip.Position = EngineHost.Engine.GetTransform(cargoBar.Object.Instance).Translation;
                    tip.Offset = cargoBar.Size;
                    tip.HasPosition = true;
                    Liberty.Client.Screens.ToolTip.RequestTip(tip);
                    return true;
                }
                for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
                {
                    if (RowButtons[rowIndex] is not { } button || control != button)
                        continue;
                    ToggleButtonControl? mountToggle = RowMountToggles[rowIndex];
                    if (mountToggle == null || !mountToggle.Visible || button.ToolTip == StringId.None)
                        return false;

                    bool state = mountToggle.State;
                    string toolTipText = "";
                    string mountStateText = "";
                    ResourceStrings.Load(button.ToolTip, ref toolTipText, NeuroNet.BufferSize);
                    ResourceStrings.Load(state ? IdsMounted : IdsInCargo, ref mountStateText, NeuroNet.BufferSize);
                    toolTipText += mountStateText;
                    using ToolTipInfo tip = new();
                    tip.Text.Assign(toolTipText);
                    tip.Id = 0;
                    tip.Position = ((WireButtonControl)button).Center.Translation;
                    tip.Offset = button.Size;
                    tip.HasPosition = true;
                    Liberty.Client.Screens.ToolTip.RequestTip(tip);
                    return true;
                }
                return false;
            }

            case ControlNotification.MouseLeave:
            case ControlNotification.MouseEnter:
            {
                WindowControl? control = sender;
                for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
                {
                    if (control == RowButtons[rowIndex] || control == RowViews[rowIndex] || control == RowDeals[rowIndex] ||
                        control == RowDamage[rowIndex] || control == RowMountToggles[rowIndex])
                    {
                        if (message == ControlNotification.MouseEnter)
                            HoverRow = (int)(FirstShownRow + (uint)rowIndex);
                        else if (HoverRow == (int)FirstShownRow + rowIndex)
                            HoverRow = -1;
                        if (control != RowButtons[rowIndex])
                            Require(RowButtons[rowIndex]).HandleMessage(message, null, 0);
                        if (control != RowViews[rowIndex])
                            Require(RowViews[rowIndex]).HandleMessage(message, null, 0);
                        break;
                    }
                }
                break;
            }

            case ControlNotification.ScrollChanged:
                if (sender == ScrollBar)
                {
                    FirstShownRow = (uint)value;
                    break;
                }
                if (sender != _jettisonDialog?[JettisonSliderSlot])
                    break;
                JettisonCount = value;
                if (JettisonCount < 0)
                    JettisonCount = 0;
                ScratchText = $"{JettisonCount}";
                JettisonDialog[JettisonQuantityEditSlot].ReplaceText(ScratchText);
                break;

            case ControlNotification.StaticClicked:
            case ControlNotification.Clicked:
            {
                WindowControl? control = sender;
                if (control == CloseButton)
                {
                    NeuroNet.CloseWindow();
                    return true;
                }
                if (control == TradeRouteButton)
                {
                    if (ShownCategory == InventoryCategory.Commodities && SelectedRow != -1)
                    {
                        EquipmentItem? item = GetSelectedItem();
                        if (item != null)
                        {
                            ArchetypeId archetypeId = item.GetArchetypeId();
                            NeuroNet.CloseWindow();
                            WindowManager.CreateWindow("NN_CommodityByBase", "NN_CommodityByBase", null, new CommoditySetup(archetypeId));
                        }
                    }
                    return true;
                }
                if (control == _jettisonDialog?[JettisonCancelButtonSlot])
                {
                    ShowJettisonDialog(false);
                    return true;
                }
                if (control == _jettisonDialog?[JettisonAcceptButtonSlot])
                {
                    ShowJettisonDialog(false);
                    JettisonChosen(this);
                    return true;
                }

                for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
                {
                    if (control == RowButtons[rowIndex] || control == RowViews[rowIndex] || control == RowDeals[rowIndex])
                    {
                        SelectRow(rowIndex);
                        ShowShip = false;
                        if (Dealer != null)
                            Dealer.Deselect();
                        break;
                    }
                    if (RowMountToggles[rowIndex] is { } mountToggle && control == mountToggle)
                    {
                        SelectRow(rowIndex);
                        bool state = mountToggle.State;
                        EquipmentItem? item = GetSelectedItem();
                        if (item != null)
                            MountItem(item, state);
                        break;
                    }
                }
                if (control == Tabs[CargoBayTab])
                    SelectCategory(InventoryCategory.Internal, true);
                else if (control == Tabs[WeaponsTab])
                    SelectCategory(InventoryCategory.Weapons, true);
                else if (control == Tabs[EquipmentTab])
                    SelectCategory(InventoryCategory.Equipment, true);
                else if (control == Tabs[CommodityTab])
                    SelectCategory(InventoryCategory.Commodities, true);
                else if (control == Tabs[AmmoTab])
                    SelectCategory(InventoryCategory.Ammo, true);
                else if (control == JettisonButton)
                    Jettison();
                else if (control == Items.InformationButton)
                {
                    SelectRow(-1);
                    ShowShip = true;
                }
                break;
            }
        }

        FollowDealerShip();
        return false;
    }

    public override void OnEditChanged(string? text)
    {
        if (text == null)
        {
            JettisonDialog[JettisonSliderSlot].SetScrollPosition(1);
        }
        else
        {
            int typedCount = 0;
            ScanInteger(text, ref typedCount);
            if (typedCount >= 1 && typedCount <= JettisonMaximum)
                JettisonCount = typedCount;
            else if (typedCount < 1)
                JettisonCount = 1;
            else
                JettisonCount = JettisonMaximum;
            ScratchText = $"{JettisonCount}";
            if (!string.Equals(text, ScratchText, StringComparison.OrdinalIgnoreCase))
                JettisonDialog[JettisonQuantityEditSlot].ReplaceText(ScratchText);
            JettisonDialog[JettisonSliderSlot].SetScrollPosition(JettisonCount);
        }
        FollowDealerShip();
    }

    public void FollowDealerShip()
    {
        if (Dealer != null && Dealer.Mode == DealerKind.Ships && Dealer.Items.ShipView != null &&
            GetSelectedItem() != null)
        {
            Dealer.Deselect();
            Dealer.Items.ShipView.Deselect();
            Dealer.Items.ShipView.Select(Items.RequiredShipView.Selected);
        }
    }

    public void ShowDealerPackage(GoodId good)
    {
        if (Dealer != null)
            Dealer.ShowPackage(good);
        FollowDealerShip();
    }

    public void SetDealerMode(DealerKind mode)
    {
        if (Dealer != null)
        {
            Dealer.Mode = mode;
        }
        FollowDealerShip();
    }

    public void OpenWithDealer()
    {
        DealerKind mode = Dealer != null ? Dealer.Mode : DealerKind.None;
        if (Dealer != null)
        {
            Dealer.HandleCommand(WindowCommand.Show, null, 0);
        }
        switch (mode)
        {
            case DealerKind.Commodities:
                SelectCategory(InventoryCategory.Commodities, true);
                break;
            case DealerKind.Ships:
            case DealerKind.Equipment:
                SelectCategory(InventoryCategory.Weapons, true);
                break;
        }
        OpeningEquipment.CopyFrom(Player.GetEquipment());
        Items.ShipArchetypeId = Player.GetShipArchetype();
        Items.SetShip(Player.GetEquipment(), true);
        if (Dealer != null)
            TransferRow = Dealer.TransferRow;
        FillList(Items.Equipment, true);
        if (Parent != null)
            KeyMap.SendEvent(UserCommand.Inventory, false);
        FollowDealerShip();
    }

    public void GoodsChanged()
    {
        FollowDealerShip();
    }

    public void Close()
    {
        if (Dealer != null && Dealer.Visible)
        {
            Dealer.Hide();
            Dealer.Mode = DealerKind.None;
        }
        Items.SetShip(Player.GetEquipment(), true);
        WindowManager.SetParent(this, null);
        WindowManager.Destroy(this);
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Hide)
        {
            Close();
            return true;
        }
        if (command == WindowCommand.Show)
        {
            base.HandleCommand(command, sender, value);
            if (Dealer != null)
                Dealer.Show();
            Update();
            if (Dealer != null)
            {
                Dealer.Update();
                if (Dealer.Mode == DealerKind.Ships)
                {
                    Dealer.ResetTradeIn();
                    Update();
                    Dealer.Update();
                }
            }
            return true;
        }
        return base.HandleCommand(command, sender, value);
    }

    public void TransferEquipment()
    {
        if (Dealer == null)
            return;
        Archetype.Ship? ship = Archetype.GetShip(Items.ShipArchetypeId);
        if (ship == null)
            return;

        Dealer.Items.SetShip(Player.GetEquipment(), false);
        EquipmentItemList oldEquipment = Dealer.Items.Equipment;
        LocationMarket? market = null;
        if (LocationController.Instance.CurrentBase != BaseId.None)
            market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        List<PricedItem> pricedItems = [];
        foreach (EquipmentItem item in oldEquipment.Equip)
        {
            PricedItem entry = new() { Id = item.Id, Price = 1e8f };
            if (market != null)
            {
                GoodId goodId = GoodList.GetGoodId(item.GetArchetypeId());
                Archetype.ClassType type = Archetype.RequireEquipment(item.GetArchetypeId()).GetClassType();
                if (goodId == GoodId.None || type == Archetype.ClassType.Engine || type == Archetype.ClassType.Scanner || type == Archetype.ClassType.Tractor ||
                    type == Archetype.ClassType.Power)
                {
                    entry.Id = 0;
                    entry.Price = 0.0f;
                }
                else
                {
                    entry.Price = market.GetPrice(goodId);
                    if (entry.Price == 0.0f)
                        entry.Price = 1e8f;
                }
            }
            pricedItems.Add(entry);
        }
        pricedItems = [.. pricedItems.OrderByDescending(entry => entry.Price)];

        foreach (PricedItem entry in pricedItems)
        {
            if (entry.Id == 0)
                continue;
            EquipmentItem? item = oldEquipment.FindEquipmentItem(entry.Id);
            if (item == null)
                continue;

            CacheString hardpoint = new CacheString(Items.RequiredShipView.FindFreeHardpoint(item, false));
            if (hardpoint.Value.Length == 0)
                hardpoint = EquipmentItem.CargoBayHardpointName;
            int moveCount = item.Count;
            if (item.GetArchetypeId() == RepairItems.NanobotsId)
            {
                if (moveCount > ship.NanobotLimit && ship.NanobotLimit >= 0)
                    moveCount = ship.NanobotLimit;
            }
            else if (item.GetArchetypeId() == RepairItems.BatteriesId)
            {
                if (moveCount > ship.ShieldBatteryLimit && ship.ShieldBatteryLimit >= 0)
                    moveCount = ship.ShieldBatteryLimit;
            }
            if (Items.Install(item, hardpoint, moveCount, false))
                Dealer.Items.Remove(item, moveCount);
            else if (item.Count > 1)
            {
                float capacity = 0.0f, used = 0.0f;
                Items.GetCargo(ref capacity, ref used);
                float volume = item.GetArchetypeId() != ArchetypeId.None ? GetArchetypeVolume(item.GetArchetypeId()) : 0.0f;
                if (volume > 0.0f)
                {
                    int fitCount = FloatToInt((capacity - used) / volume);
                    if (fitCount > moveCount)
                        fitCount = moveCount;
                    if (fitCount > 0 && Items.Install(item, hardpoint, fitCount, false))
                        Dealer.Items.Remove(item, fitCount);
                }
            }
        }
        Dealer.SelectedItem = null;
        Deselect();
        Dealer.Deselect();
    }

    public override void Update()
    {
        base.Update();
        if (RefreshPending)
        {
            FindControls();
            NeuroNetMainButton.Required.DestroyBackground();
        }
        FillList(Items.Equipment, true);
        if (Player.GetShipArchetype() == ArchetypeId.None && ScrollBar != null)
            ScrollBar.SetScrollRange(0, 0);
        if (JettisonTimer > 0.0f)
        {
            JettisonTimer -= (float)FrameTiming.GetDelta();
            if (JettisonTimer < 0.0f)
                JettisonTimer = 0.0f;
        }
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        WindowManager.SetParent(this, parent);
        WindowManager.Open(this);
        IsClosed = false;
        Active = false;
        Visible = false;
        RefreshPending = true;
        return true;
    }

    public void FindControls()
    {
        RefreshPending = false;
        CreateControls();
        ScrollBar = FindChild("Inventory_Scroll");
        CashText = FindChild("PlayerCash");

        string name;
        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
        {
            int row = rowIndex + 1;
            name = $"ItemName0{row}";
            RowNames[rowIndex] = FindChild(name);
            name = $"ItemView0{row}";
            RowViews[rowIndex] = FindChild(name);
            name = $"ItemPrice0{row}";
            RowPrices[rowIndex] = FindChild(name);
            name = $"ItemQuantity0{row}";
            RowCounts[rowIndex] = FindChild(name);
            name = $"ItemButton{row}";
            RowButtons[rowIndex] = FindChild(name);
            name = $"ItemMesh{row}";
            RowMeshes[rowIndex] = FindChild(name) as StaticControl;
            name = $"ItemGoodDeal0{row}";
            RowDeals[rowIndex] = FindChild(name);
            name = $"ItemDamage{row}";
            RowDamage[rowIndex] = FindChild(name) as CargoBarControl;
            name = $"EquipToggle{row}";
            RowMountToggles[rowIndex] = FindChild(name) as ToggleButtonControl;
        }
        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
        {
            WindowControl? deal = RowDeals[rowIndex];
            if (deal != null)
                deal.PickOrder = 100;
            WindowControl? missionText = RowMissionTexts[rowIndex];
            if (missionText != null)
                missionText.PickOrder = 100;
            CargoBarControl? damage = RowDamage[rowIndex];
            if (damage != null)
                damage.Frame = false;
            ToggleButtonControl? mountToggle = RowMountToggles[rowIndex];
            if (mountToggle != null)
            {
                mountToggle.PickOrder = 100;
                mountToggle.SetDrawDisabled(true);
            }
            WindowControl? button = RowButtons[rowIndex];
            if (button != null)
                button.SetDrawWire(true);
        }

        InformationText = (RichTextWindow?)FindChild("InfoCard_Info");

        Tabs[WeaponsTab] = FindChild("Filter_Weapons");
        Tabs[CargoBayTab] = FindChild("Filter_CargoBay");
        Tabs[EquipmentTab] = FindChild("Filter_Equipment");
        Tabs[CommodityTab] = FindChild("Filter_Commodity");
        Tabs[AmmoTab] = FindChild("Filter_Ammo");

        Items.InformationButton = FindChild("ShipView_Info");
        Items.ShipView = (ShipViewControl?)FindChild("ShipView_Control");
        SelectCategory(s_inventoryTab, true);
        JettisonButton = FindChild("JettisonButton");

        Items.ShipArchetypeId = Player.GetShipArchetype();
        Items.SetShip(Player.GetEquipment(), true);
        if (!IsDealer)
            Items.RequiredShipView.ListHardpoints();
        FillList(Items.Equipment, true);
        Title = (TextControl?)FindChild("PlayerTitle");
        if (!IsDealer && Dealer == null)
            ShowShip = true;
    }

    public void ShowInformation(ArchetypeId archetypeId, StringId ids)
    {
        if (_jettisonDialog != null && _jettisonDialog[JettisonTitleSlot].Visible)
            return;
        if (InformationText == null && Dealer != null)
            InformationText = Dealer.InformationText;

        InformationPanes? panes = Panes;
        if (archetypeId == ArchetypeId.None)
        {
            ShownArchetypeId = ArchetypeId.None;
            if (ids == StringId.None)
            {
                ShownInfocardIds = StringId.None;
                ForgetOtherInformation(this);
                return;
            }
            ForgetOtherInformation(this);
            if (ShownInfocardIds == ids)
                return;
            ShownInfocardIds = ids;
            RenderDisplayList infocard = InfocardText(ShownInfocardIds);
            if (panes != null)
            {
                panes.Facts.Hide();
                panes.StatisticNames.Hide();
                panes.StatisticValues.Hide();
                RequiredInformationText.Show();
            }
            else if (InfocardTitle != null)
                InfocardTitle.ReplaceTextIds(IdsItemInfocard);
            SetRichText(RequiredInformationText, infocard);
            return;
        }

        if (ShownArchetypeId == archetypeId)
            return;
        ShownArchetypeId = archetypeId;
        ShownInfocardIds = StringId.None;
        ForgetOtherInformation(this);

        StringId textIds = StringId.None;
        StringId moreIds = StringId.None;
        bool cargo = false;
        if (ShowShip)
        {
            Archetype.Ship? ship = Archetype.GetShip(archetypeId);
            if (ship != null)
            {
                textIds = ship.IdsInfo1;
                moreIds = ship.IdsInfo;
                if ((IsDealer || Dealer != null) && panes != null)
                {
                    panes.Facts.Show();
                    panes.StatisticNames.Show();
                    panes.StatisticValues.Show();
                    RequiredInformationText.Hide();
                    SetRichText(panes.Facts, InfocardText(ship.IdsInfo1));
                    SetRichText(panes.StatisticNames, InfocardText(ship.IdsInfo2));
                    SetRichText(panes.StatisticValues, InfocardText(ship.IdsInfo3));
                    return;
                }
            }
        }
        else
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
            GoodInfo? good = GoodList.FindByArchetype(archetypeId);
            if (good != null)
            {
                Archetype.Gun? gun = null;
                Archetype.ShieldGenerator? shield = null;
                cargo = HardpointTypes.OfEquipment(archetypeId, ref gun, ref shield) == HardpointType.Cargo;
                textIds = good.IdsInfo;
            }
            else if (archetype != null)
            {
                textIds = archetype.IdsInfo;
            }
        }
        if (InformationText == null)
            return;

        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        if (textIds != StringId.None)
            RichText.ReadInfocard(textIds, list);
        if (moreIds != StringId.None)
            RichText.ReadInfocard(moreIds, list);

        bool showPanes = false;
        if (!ShowShip && panes != null)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
            if (archetype != null)
            {
                switch (archetype.GetClassType())
                {
                    case Archetype.ClassType.ShieldGenerator:
                    case Archetype.ClassType.Thruster:
                    case Archetype.ClassType.Gun:
                    case Archetype.ClassType.MineDropper:
                    case Archetype.ClassType.CounterMeasureDropper:
                    case Archetype.ClassType.RepairKit:
                    case Archetype.ClassType.ShieldBattery:
                    case Archetype.ClassType.Munition:
                    case Archetype.ClassType.Mine:
                    case Archetype.ClassType.CounterMeasure:
                        showPanes = true;
                        break;
                    default:
                        break;
                }
            }
        }

        if (showPanes && panes != null)
        {
            panes.Facts.Show();
            panes.StatisticNames.Show();
            panes.StatisticValues.Show();
            InformationText.Hide();
            SetRichText(panes.Facts, list);

            RenderDisplayList statisticNameLines = new();
            statisticNameLines.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Heading)));
            RichText.ReadInfocard(IdsStatistics, statisticNameLines);
            RichText.Read("\n", 1, statisticNameLines, false);
            statisticNameLines.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
            AppendEquipmentStatistics(statisticNameLines, archetypeId, true, false);
            SetRichText(panes.StatisticNames, statisticNameLines);

            RenderDisplayList statisticValueLines = new();
            statisticValueLines.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
            RichText.Read("\n", 1, statisticValueLines, false);
            AppendEquipmentStatistics(statisticValueLines, archetypeId, false, true);
            SetRichText(panes.StatisticValues, statisticValueLines);
        }
        else
        {
            if (panes != null)
            {
                panes.Facts.Hide();
                panes.StatisticNames.Hide();
                panes.StatisticValues.Hide();
                InformationText.Show();
            }
            else if (ShowShip)
                InfocardTitle?.ReplaceTextIds(IdsShipInfocard);
            else
                InfocardTitle?.ReplaceTextIds(IdsItemInfocard);
            if (cargo && (IsDealer || Dealer != null))
                NeuroNetCommodityByBase.AppendBases(list, archetypeId);
            else if (!ShowShip)
                AppendEquipmentStatistics(list, archetypeId, true, true);
            SetRichText(InformationText, list);
        }
    }

    public bool AddRow(ref uint listedCount, ArchetypeId archetypeId, InventoryCategory category, int itemCount, int price, int health, bool mountable, bool mounted, bool noPrice, byte highlighted, StringId ids, bool showCount)
    {
        if (archetypeId == ArchetypeId.None && ids == StringId.None)
            return false;

        WindowControl[]? transfer = IsDealer || Dealer != null ? TransferRow : null;
        bool chosen = false;
        if (category != ShownCategory && category != InventoryCategory.All)
            return chosen;

        chosen = listedCount == (uint)SelectedRow;
        if (!chosen)
            transfer = null;
        if (archetypeId == ArchetypeId.None)
        {
            transfer = null;
            if (chosen)
            {
                if (Dealer == null)
                    ChosenArchetypeId = ArchetypeId.None;
                else
                    Dealer.ChosenArchetypeId = ArchetypeId.None;
            }
        }
        else if (transfer != null)
        {
            NeuroNetInventory keeper = Dealer != null ? Dealer : this;
            keeper.ChosenCount = itemCount;
            keeper.ChosenArchetypeId = archetypeId;
            keeper.ChosenPrice = price;
        }

        GoodInfo? good = null;
        if (archetypeId != ArchetypeId.None)
            good = GoodList.FindByArchetype(archetypeId);
        if (good == null && ids == StringId.None)
            return false;

        uint pageRow = listedCount - FirstShownRow;
        if (pageRow < (uint)RowsPerPage)
        {
            WindowControl? name = RowNames[pageRow];
            WindowControl? counts = RowCounts[pageRow];
            WindowControl? priceText = RowPrices[pageRow];
            WindowControl? deal = RowDeals[pageRow];
            WindowControl? missionText = RowMissionTexts[pageRow];
            CargoBarControl? damage = RowDamage[pageRow];
            ToggleButtonControl? mountToggle = RowMountToggles[pageRow];
            WindowControl? view = RowViews[pageRow];
            WindowControl? button = RowButtons[pageRow];
            if (name != null)
            {
                if (archetypeId == ArchetypeId.None)
                {
                    if (ids != StringId.None)
                        name.ReplaceTextIds(IdsBlankName);
                }
                else
                {
                    Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
                    if (archetype != null)
                    {
                        int hardpointClass = 0;
                        if (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment)
                            hardpointClass = GetHardpointClass(GetBestHardpointType(archetype));
                        if (hardpointClass == 0)
                        {
                            name.ReplaceTextIds(archetype.IdsName);
                            if (transfer != null)
                                transfer[TransferNameSlot].ReplaceTextIds(archetype.IdsName);
                        }
                        else
                        {
                            string nameText = "";
                            string namePart = "";
                            ResourceStrings.Load(archetype.IdsName, ref nameText, NeuroNet.BufferSize);
                            ResourceStrings.Load(IdsClassPrefix, ref namePart, NeuroNet.BufferSize);
                            nameText += namePart;
                            namePart = hardpointClass.ToString(CultureInfo.InvariantCulture);
                            nameText += namePart;
                            ResourceStrings.Load(IdsClassSuffix, ref namePart, NeuroNet.BufferSize);
                            nameText += namePart;
                            name.ReplaceText(nameText);
                            if (transfer != null)
                                transfer[TransferNameSlot].ReplaceText(nameText);
                        }
                    }
                    else
                        name.ReplaceTextIds(StringId.None);
                }
                name.SetSelected(chosen);
            }

            if (counts != null)
            {
                if (IsDealer)
                {
                    if (((NeuroNetDealer)this).Mode != DealerKind.Ships)
                        itemCount = 0;
                    else if (good != null && !good.MultiCount)
                        itemCount = 0;
                }
                if (itemCount > 0 || showCount)
                {
                    ScratchText = $"{itemCount}";
                    counts.ReplaceText(ScratchText);
                    counts.SetSelected(chosen);
                    counts.Show();
                }
                else
                    counts.ReplaceText("");
                if (ShownCategory == InventoryCategory.Internal)
                {
                    bool hideCount = !(archetypeId == RepairItems.NanobotsId || archetypeId == RepairItems.BatteriesId || IsDealer);
                    counts.SetShown(!hideCount);
                }
                if (ids != StringId.None)
                {
                    counts.ReplaceTextIds(ids);
                    counts.Show();
                    counts.SetSelected(chosen);
                }
                else if (!IsDealer && (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment))
                    counts.Hide();
            }

            if (priceText != null)
            {
                if (price > 0 && !noPrice)
                {
                    string text = ScratchText;
                    FormatNumber(ref text, price, IdsCurrencySymbol);
                    ScratchText = text;
                    priceText.ReplaceText(ScratchText);
                    priceText.SetSelected(chosen);
                    if (transfer != null)
                    {
                        transfer[TransferPriceSlot].ReplaceText(ScratchText);
                        bool otherDealer;
                        if (IsDealer)
                            otherDealer = ((NeuroNetDealer)this).Mode != DealerKind.Commodities;
                        else
                            otherDealer = Dealer != null && Dealer.Mode != DealerKind.Commodities;
                        if (otherDealer)
                            transfer[TransferDealSlot].Hide();
                        else
                            transfer[TransferDealSlot].Show();
                    }
                    if (deal != null)
                        deal.Active = true;
                }
                else
                {
                    priceText.ReplaceText("");
                    if (deal != null)
                        deal.Active = false;
                    if (transfer != null)
                    {
                        transfer[TransferPriceSlot].ReplaceText("");
                        transfer[TransferDealSlot].Active = false;
                    }
                }
            }
            if (missionText != null)
            {
                if (noPrice)
                    missionText.ReplaceTextIds(IdsMissionCargo);
                else
                    missionText.ReplaceText("");
            }

            if (damage != null)
            {
                damage.SetAmount(100, health);
                Rgba color = new Rgba();
                if (health >= NeuroNetRepair.GoodHealthPercent)
                    color.SetRgba(0x4B, 0xC2, 0x30, 0xFF);
                else if (health >= NeuroNetRepair.DamagedHealthPercent)
                    color.SetRgba(0xF5, 0xEA, 0x26, 0xFF);
                else
                    color.SetRgba(0xFF, 0x26, 0x26, 0xFF);
                damage.Color = color;
                if (transfer != null)
                {
                    CargoBarControl transferDamage = (CargoBarControl)transfer[TransferHealthSlot];
                    transferDamage.SetAmount(100, health);
                    transferDamage.Color = color;
                }
            }

            if (mountToggle != null)
            {
                if (archetypeId == RepairItems.NanobotsId || archetypeId == RepairItems.BatteriesId)
                    mountable = false;
                else if (!mounted && (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment))
                {
                    if (good == null || Items.RequiredShipView.FindFreeHardpoint(good.GoodId, false) == null)
                        mountable = false;
                }
                mountToggle.SetShown(mountable);
                if (mountable)
                    mountToggle.SetState(mounted);
            }

            if (deal != null && good != null)
            {
                DealIcon dealIcon = DealIcon.SellGood;
                StringId toolTipIds = StringId.None;
                if (LocationController.Instance.CurrentBase != BaseId.None)
                {
                    LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
                    if (Dealer != null)
                    {
                        float value = market.GetPrice(good.GoodId);
                        if (value >= good.GoodSellPrice)
                        {
                            toolTipIds = IdsGoodSellPriceTip;
                            dealIcon = DealIcon.SellGood;
                        }
                        else if (value > good.BadSellPrice)
                        {
                            toolTipIds = IdsAverageSellPriceTip;
                            dealIcon = DealIcon.SellAverage;
                        }
                        else
                        {
                            toolTipIds = IdsBadSellPriceTip;
                            dealIcon = DealIcon.SellBad;
                        }
                    }
                    else
                    {
                        float value = market.GetPrice(GoodList.GetGoodId(archetypeId));
                        if (value <= good.GoodBuyPrice)
                        {
                            toolTipIds = IdsGoodBuyPriceTip;
                            dealIcon = DealIcon.BuyGood;
                        }
                        else if (value < good.BadBuyPrice)
                        {
                            toolTipIds = IdsAverageBuyPriceTip;
                            dealIcon = DealIcon.BuyAverage;
                        }
                        else
                        {
                            toolTipIds = IdsBadBuyPriceTip;
                            dealIcon = DealIcon.BuyBad;
                        }
                    }
                }
                deal.SetModel(s_dealIcons[(int)dealIcon], null);
                deal.SetToolTip(toolTipIds);
                if (transfer != null)
                {
                    transfer[TransferDealSlot].SetToolTip(toolTipIds);
                    transfer[TransferDealSlot].SetModel(s_dealIcons[(int)dealIcon], null);
                }
            }
            if (view != null)
                view.SetSelected(chosen);

            StaticControl? mesh = RowMeshes[pageRow];
            if (mesh != null && button != null)
            {
                StringId toolTipIds = StringId.None;
                if (good != null)
                {
                    string? icon = good.ItemIcon.Value;
                    if (icon != null)
                    {
                        mesh.SetModel(icon, null);
                        if (transfer != null)
                            transfer[TransferMeshSlot].SetModel(icon, null);
                    }
                    toolTipIds = good.IdsName;
                }
                else
                    mesh.SetInstance(global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
                mesh.SetRenderFlags(false, true, false, true);
                mesh.SetSelected(chosen);
                button.SetSelected(chosen);
                button.SetToolTip(toolTipIds);
            }

            if (button != null && view != null && name != null && priceText != null && counts != null)
            {
                bool dimmed = highlighted == 0 && !chosen;
                Rgba grayColor = new Rgba(0x80, 0x80, 0x80, 0xFF);
                button.SetCustomColor(grayColor, dimmed);
                view.SetCustomColor(grayColor, dimmed);
                Rgba lightGrayColor = new Rgba(0xC0, 0xC0, 0xC0, 0xFF);
                priceText.SetCustomColor(lightGrayColor, dimmed);
                if (archetypeId == ArchetypeId.None)
                    dimmed = true;
                name.SetCustomColor(lightGrayColor, dimmed);
                if (ids != StringId.None)
                    dimmed = true;
                counts.SetCustomColor(lightGrayColor, dimmed);
            }
        }
        ++listedCount;
        return chosen;
    }

    public void FillList(EquipmentItemList list, bool ownShip)
    {
        DealerKind mode = Dealer != null ? Dealer.Mode : DealerKind.None;
        if (ownShip && Player.GetShipArchetype() != ArchetypeId.None)
        {
            if (ListedEquipmentVersion != Player.GetEquipmentVersion())
            {
                Traded = false;
                ListedEquipmentVersion = Player.GetEquipmentVersion();
                if (Items.ShipView != null)
                    Items.ShipView.SetEquipment(Player.GetEquipment());
                Items.Sort(Player.GetEquipment());
                SelectedItem = null;
                if (Dealer != null && Dealer.Mode == DealerKind.Equipment && Dealer.Inventory != null)
                    Dealer.UpdateFreeHardpoint();
                if (BoughtMountable)
                {
                    BoughtMountable = false;
                    if (Items.RequiredShipView.FindFreeHardpoint(LastBoughtGoodId, false) == null && Dealer != null)
                        Dealer.Deselect();
                }
                if (BoughtCargo)
                {
                    BoughtCargo = false;
                    BoughtCargoListed = true;
                }
            }
            if (ShownCollisionGroupsVersion != Player.GetCollisionGroupsVersion())
            {
                ShownCollisionGroupsVersion = Player.GetCollisionGroupsVersion();
                Archetype.Ship? ship = Archetype.GetShip(Items.ShipArchetypeId);
                if (ship != null && Items.ShipView != null)
                {
                    Items.ShipView.SetEquipment(null);
                    Items.ShipView.SetInstance(-1, true);
                    Items.ShipView.SetShip(ship.GetId(), true, true);
                }
                if (Items.ShipView != null)
                    Items.ShipView.SetEquipment(Player.GetEquipment());
                Items.Sort(Player.GetEquipment());
                if (mode == DealerKind.Equipment)
                {
                    ShipObject? @object = ShipObject.GetPlayer();
                    if (@object != null)
                    {
                        @object.SetEquipment(Items.Equipment);
                        @object.Load();
                    }
                }
            }
        }
        if (CashText != null)
        {
            string cashText = ScratchText;
            FormatNumber(ref cashText, Player.GetCash(), ResourceStrings.IdsCreditsPrefix);
            ScratchText = cashText;
            CashText.ReplaceText(ScratchText);
        }

        uint rowCount = 0;
        EquipmentItem? chosenItem = null;
        EquipmentItem? hoveredItem = null;
        LocationMarket? market = null;
        if (LocationController.Instance.CurrentBase != BaseId.None)
            market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        bool shipMode = IsDealer && ((NeuroNetDealer)this).Mode == DealerKind.Ships;
        int rowToChoose = -1;
        int emptyHardpointGroup = -1;

        if (!IsDealer)
        {
            ShipViewControl shipView = Items.RequiredShipView;
            int hardpointCount = shipView.GetHardpointCount();
            for (int hardpointIndex = 0; hardpointIndex < hardpointCount; hardpointIndex++)
            {
                ShipViewHardpoint? hardpoint = shipView.GetHardpoint(hardpointIndex);
                if (hardpoint == null)
                    continue;

                ArchetypeId archetypeId = ArchetypeId.None;
                int price = 0;
                int health = 0;
                bool mountable = false;
                bool mounted = false;
                bool temporary = false;
                InventoryCategory category = hardpoint.Kind == HardpointKind.Equipment ? InventoryCategory.Equipment : InventoryCategory.Weapons;
                EquipmentItem? item = list.FindEquipmentItem((CacheString)hardpoint.Name);
                GoodInfo? good = null;
                if (item != null)
                {
                    archetypeId = item.GetArchetypeId();
                    temporary = item.GetTemporary();
                    mountable = true;
                    mounted = true;
                    health = FloatToInt(item.Status * 100.0f);
                    good = GoodList.FindByArchetype(archetypeId);
                    if ((category == ShownCategory || shipMode) && rowCount == (uint)HoverRow && hoveredItem == null)
                        hoveredItem = item;
                    if (good != null && market != null)
                    {
                        TransactionType? transactionType = market.GetTransactionType(good.GoodId);
                        if (transactionType == TransactionType.BuysAndSells || transactionType == TransactionType.BuysOnly)
                        {
                            price = FloatToInt(market.GetPrice(good.GoodId) * item.GetStatus());
                            if (transactionType == TransactionType.BuysAndSells && !good.MultiCount && OpeningEquipment.FindEquipmentItem(item.GetId()) != null)
                                price = UsedPrice(price);
                        }
                    }
                    if (ItemIdToChoose != SubObjectIds.None && item.GetId() == ItemIdToChoose)
                        rowToChoose = (int)rowCount;
                }
                bool added = AddRow(ref rowCount, archetypeId, category, 1, price, health, mountable, mounted, temporary, 1,
                    hardpoint.Ids, false);
                if (chosenItem == null && added)
                {
                    chosenItem = item;
                    if (archetypeId == ArchetypeId.None)
                        emptyHardpointGroup = hardpoint.Group;
                }
            }
        }

        foreach (EquipmentItem item in list.Equip)
        {
            GoodInfo? good = GoodList.FindByArchetype(item.GetArchetypeId());
            InventoryCategory category = GetCategory(item.GetArchetypeId());
            int price = 0;
            if (good != null && market != null)
            {
                TransactionType? transactionType = market.GetTransactionType(good.GoodId);
                if (transactionType == TransactionType.BuysAndSells || transactionType == TransactionType.BuysOnly)
                {
                    if (category == InventoryCategory.Commodities)
                        price = FloatToInt(market.GetPrice(good.GoodId));
                    else
                        price = FloatToInt(market.GetPrice(good.GoodId) * item.GetStatus());
                    if (transactionType == TransactionType.BuysAndSells && category != InventoryCategory.Commodities && !good.MultiCount &&
                        OpeningEquipment.FindEquipmentItem(item.GetId()) != null)
                        price = UsedPrice(price);
                    else if (shipMode && category != InventoryCategory.Commodities && !good.MultiCount)
                    {
                        NeuroNetInventory? partner = ((NeuroNetDealer)this).Inventory;
                        if (partner != null && partner.OpeningEquipment.FindEquipmentItem(item.GetId()) != null)
                            price = UsedPrice(price);
                    }
                }
            }
            int health = FloatToInt(item.Status * 100.0f);
            bool mountable = false;
            bool mounted = false;
            if (good != null && category != InventoryCategory.Ammo && category != InventoryCategory.Commodities)
            {
                mountable = true;
                mounted = item.IsEquipped();
            }
            if (shipMode)
                category = InventoryCategory.All;

            bool added = false;
            if ((category != InventoryCategory.Weapons && category != InventoryCategory.Equipment) || !mounted)
            {
                if (ItemIdToChoose != SubObjectIds.None && item.GetId() == ItemIdToChoose)
                    rowToChoose = (int)rowCount;
                bool unusable = false;
                if (!mounted && !IsDealer && good != null && (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment))
                {
                    if (Items.RequiredShipView.FindFreeHardpoint(good.GoodId, true) == null)
                        unusable = true;
                }
                else if (ShownCategory == InventoryCategory.Ammo)
                    unusable = !HasLauncherFor(list, item.GetArchetypeId());
                if ((category == ShownCategory || shipMode) && rowCount == (uint)HoverRow && hoveredItem == null)
                    hoveredItem = item;
                added = AddRow(ref rowCount, item.GetArchetypeId(), category, item.GetCount(), price, health, mountable, mounted,
                    item.GetTemporary(), (byte)(!unusable ? 1 : 0), StringId.None, false);
            }
            if (chosenItem == null && added)
            {
                chosenItem = item;
            }
        }

        List<ArchetypeId> listedAmmo = [];
        foreach (EquipmentItem item in list.Equip)
        {
            ArchetypeId ammoId = GetLauncherAmmo(item.GetArchetypeId());
            if (ammoId == ArchetypeId.None || list.FindMatchingCargo(ammoId, 0, 1.0f) != null)
                continue;
            if (listedAmmo.Contains(ammoId))
                continue;
            if ((ShownCategory == InventoryCategory.Ammo || shipMode) && rowCount == (uint)HoverRow && hoveredItem == null)
                hoveredItem = item;
            bool added = AddRow(ref rowCount, ammoId, InventoryCategory.Ammo, 0, 0, 100, false, false, false, 0, StringId.None, true);
            listedAmmo.Add(ammoId);
            if (chosenItem == null && added)
            {
                MissingAmmoItem.SetArchetypeId(ammoId);
                chosenItem = MissingAmmoItem;
            }
        }

        PendingVolume = 0;
        if (hoveredItem != null)
        {
            PendingVolume = FloatToInt(hoveredItem.GetCargoSpaceOccupied());
            if ((ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment) && (IsDealer || hoveredItem.IsEquipped()))
                PendingVolume = 0;
        }
        UpdateRows(rowCount);

        if (JettisonButton != null)
        {
            bool mounted = false;
            bool temporary = false;
            bool lootable = false;
            if (chosenItem != null)
            {
                mounted = chosenItem.IsEquipped();
                temporary = chosenItem.GetTemporary();
                Archetype.Equipment? archetype = Archetype.GetEquipment(chosenItem.GetArchetypeId());
                if (archetype != null)
                    lootable = archetype.Lootable;
            }
            JettisonButton.Active = !(SelectedRow == -1 || mounted || JettisonTimer > 0.0f || temporary ||
                !lootable || chosenItem == MissingAmmoItem);
        }
        if (rowCount != ListedRowCount)
        {
            SelectedRow = rowToChoose;
            if (ScrollBar != null)
                ScrollBar.SetScrollRange(0, (int)(rowCount - 1));
            if (rowToChoose != -1)
            {
                uint row = (uint)rowToChoose;
                if (row > FirstShownRow + RowsPerPage - 1)
                    FirstShownRow = row - (RowsPerPage - 1);
                if (FirstShownRow > row)
                    FirstShownRow = row;
                if (ScrollBar != null)
                    ScrollBar.SetScrollPosition((int)FirstShownRow);
            }
            if (FirstShownRow != 0 && FirstShownRow + RowsPerPage > rowCount)
            {
                FirstShownRow = rowCount > (uint)RowsPerPage ? rowCount - RowsPerPage : 0;
                if (ScrollBar != null)
                    ScrollBar.SetScrollPosition((int)FirstShownRow);
            }
            ListedRowCount = rowCount;
            FillList(list, ownShip);
        }

        if (SelectedRow != -1 || (Dealer != null && Dealer.SelectedRow != -1))
        {
            ShowShip = false;
            if (Dealer != null)
                Dealer.ShowShip = false;
            if (IsDealer)
                ((NeuroNetDealer)this).RequiredInventory.ShowShip = false;
        }
        if (!IsDealer && Dealer == null && SelectedRow == -1)
            ShowShip = true;
        if (ShowShip)
            ShowInformation(Items.ShipArchetypeId, StringId.None);
        else if (!shipMode && SelectedRow != -1)
        {
            if (emptyHardpointGroup != -1)
                ShowInformation(ArchetypeId.None, s_emptyHardpointInfocardIds[emptyHardpointGroup]);
            else
                ShowInformation(chosenItem != null ? chosenItem.GetArchetypeId() : ArchetypeId.None, StringId.None);
        }
        else if (SelectedRow == -1 && Dealer != null && Dealer.SelectedRow == -1)
        {
            if (Dealer.Mode == DealerKind.Ships)
                ShowInformation(ArchetypeId.None, IdsMovedCargo);
            else
                ClearInformation();
        }
        ItemIdToChoose = SubObjectIds.None;
    }

    public void SelectRow(int row)
    {
        ShowJettisonDialog(false);
        if (row == -1)
        {
            FirstShownRow = 0;
            if (ScrollBar != null)
                ScrollBar.SetScrollPosition(0);
        }
        SelectedItem = null;
        SelectedRow = (int)FirstShownRow + row;
        if (Dealer != null)
        {
            int quantity = 1;
            EquipmentItem? selectedItem = GetSelectedItem();
            if (selectedItem != null)
                quantity = selectedItem.Count;
            Dealer.SelectQuantity(quantity);
        }
        EquipmentItem? item = GetSelectedItem();
        Items.Show(item);
        if (Dealer != null)
        {
            Dealer.Deselect();
            Dealer.ShownArchetypeId = ArchetypeId.None;
            Dealer.ShownInfocardIds = StringId.None;
        }
    }

    public InventoryCategory GetCategory(EquipmentItem? item)
    {
        if (item == null)
            return InventoryCategory.NotTraded;
        return GetCategory(item.GetArchetypeId());
    }

    public void UpdateTabs()
    {
        Tabs[CargoBayTab]?.SetSelected(ShownCategory == InventoryCategory.Internal);
        Tabs[WeaponsTab]?.SetSelected(ShownCategory == InventoryCategory.Weapons);
        Tabs[EquipmentTab]?.SetSelected(ShownCategory == InventoryCategory.Equipment);
        Tabs[CommodityTab]?.SetSelected(ShownCategory == InventoryCategory.Commodities);
        Tabs[AmmoTab]?.SetSelected(ShownCategory == InventoryCategory.Ammo);
    }

    public void Jettison()
    {
        if (SelectedRow == -1)
            return;
        EquipmentItem? item = GetSelectedItem();
        if (item == null || item.IsEquipped())
            return;

        JettisonCount = 1;
        JettisonMaximum = item.Count;
        if (JettisonMaximum == 1)
        {
            ShowJettisonDialog(false);
            JettisonChosen(this);
        }
        else
        {
            ShowJettisonDialog(true);
            JettisonDialog[JettisonSliderSlot].SetScrollRange(1, JettisonMaximum);
            JettisonDialog[JettisonSliderSlot].SetScrollPosition(JettisonCount);
            ScratchText = $"{JettisonCount}";
            JettisonDialog[JettisonQuantityEditSlot].ReplaceText(ScratchText);
        }
    }

    public EquipmentItem? GetSelectedItem()
    {
        if (SelectedRow == -1)
        {
            SelectedItem = null;
            return null;
        }
        if (SelectedItem != null)
        {
            foreach (EquipmentItem item in Items.Equipment.Equip)
            {
                if (item == SelectedItem)
                    return SelectedItem;
            }
            SelectedItem = null;
        }

        bool allCategories = IsDealer && ((NeuroNetDealer)this).Mode == DealerKind.Ships;
        int row = 0;
        if (!IsDealer)
        {
            ShipViewControl shipView = Items.RequiredShipView;
            int hardpointCount = shipView.GetHardpointCount();
            for (int hardpointIndex = 0; hardpointIndex < hardpointCount; hardpointIndex++)
            {
                ShipViewHardpoint? hardpoint = shipView.GetHardpoint(hardpointIndex);
                if (hardpoint == null)
                    continue;
                InventoryCategory category = hardpoint.Kind == HardpointKind.Equipment ? InventoryCategory.Equipment : InventoryCategory.Weapons;
                if (allCategories || category == ShownCategory)
                {
                    EquipmentItem? item = Items.Equipment.FindEquipmentItem((CacheString)hardpoint.Name);
                    if (row == SelectedRow)
                        return SelectedItem = item;
                    row++;
                }
            }
        }
        foreach (EquipmentItem item in Items.Equipment.Equip)
        {
            InventoryCategory category = GetCategory(item);
            if (category == InventoryCategory.NotTraded || (!allCategories && category != ShownCategory))
                continue;
            if (!item.IsEquipped() || (ShownCategory != InventoryCategory.Weapons && ShownCategory != InventoryCategory.Equipment))
            {
                if (row == SelectedRow)
                    return SelectedItem = item;
                row++;
            }
        }
        return SelectedItem;
    }

    public void TakeDealerItem()
    {
        if (Dealer == null)
            return;
        EquipmentItem? item = Dealer.GetSelectedItem();
        if (item == null)
            return;
        int quantity = Dealer.Quantity;
        if (quantity == 0)
            return;

        item.MakeInternal();
        item.SetEquipped(false);
        string? hardpoint = Items.RequiredShipView.FindFreeHardpoint(item, false);
        if (hardpoint == null)
            hardpoint = EquipmentItem.CargoBayHardpointName.Value;
        if (Items.Install(item, (CacheString)hardpoint, quantity, true))
            Dealer.Items.Remove(item, quantity);
        SelectedItem = null;
        Dealer.SelectedItem = null;
    }

    public void ClearInformation()
    {
        if (InformationText != null && IsDealer)
            ClearRichText(InformationText);
        if (Dealer != null && Dealer.InformationText != null)
            ClearRichText(Dealer.InformationText);
        if (Panes != null)
        {
            ClearRichText(Panes.Facts);
            ClearRichText(Panes.StatisticNames);
            ClearRichText(Panes.StatisticValues);
        }
        ShownArchetypeId = ArchetypeId.None;
        if (Dealer != null)
            Dealer.ShownArchetypeId = ArchetypeId.None;
    }

    public void Buy(uint amount)
    {
        if (amount == 0 || Dealer == null)
            return;
        GoodId goodId = Dealer.GetChosenGood();
        GoodInfo? goodInfo = GoodList.FindById(goodId);
        if (goodInfo == null)
            return;

        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        LocationMarketGood? stock = market.FindGood(goodId);
        if (stock != null && stock.Count > 0)
        {
            if ((uint)stock.Count < amount)
                amount = (uint)stock.Count;
            stock.Count -= (int)amount;
            if (stock.Count == 0 && Panes != null)
                ClearInformation();

            ArchetypeId archetypeId = goodInfo.ArchetypeId;
            bool carried = true;
            if (Dealer.Mode == DealerKind.Equipment)
            {
                if (FreeHardpoint.Value.Length != 0)
                {
                    Player.RequestMountItem(archetypeId, FreeHardpoint, 1.0f);
                    carried = false;
                    if (FiresWithoutAmmo(archetypeId))
                        WeaponGroups.Instance.AddWeapon(0, FreeHardpoint.Value);
                    Messaging.Say(VoiceLine("mounted"));
                    Items.PlaySound(archetypeId);
                }
                else if (GetCategory(archetypeId) != InventoryCategory.Internal || amount != 1 || archetypeId == RepairItems.NanobotsId ||
                    archetypeId == RepairItems.BatteriesId || IsClassMounted(archetypeId))
                {
                    Player.RequestAddCargo(archetypeId, (int)amount, 1.0f);
                    Messaging.Say(VoiceLine("loaded_into_cargo_hold"));
                }
                else
                {
                    Player.RequestAddInternalItem(archetypeId, 1.0f);
                    Messaging.Say(VoiceLine("mounted"));
                }
            }
            else
                Player.RequestAddCargo(archetypeId, (int)amount, 1.0f);
            Player.RequestRemoveCash((int)((uint)GetPriceWithAmmo(stock.Entry.GoodId) * amount));
            Traded = true;

            if (goodInfo.FreeAmmoArchetype != ArchetypeId.None && goodInfo.FreeAmmoCount > 0)
            {
                float volume = carried ? GetArchetypeVolume(archetypeId) : 0.0f;
                float ammoVolume = 0.0f;
                Archetype.Equipment? ammoArchetype = Archetype.GetEquipment(goodInfo.FreeAmmoArchetype);
                int ammoCount = goodInfo.FreeAmmoCount;
                GoodId ammoGood = GoodList.GetGoodId(goodInfo.FreeAmmoArchetype);
                LocationMarketGood? ammoStock = null;
                if (ammoArchetype != null)
                {
                    ammoVolume = ammoArchetype.Volume;
                    ammoStock = market.FindGood(ammoGood);
                    if (ammoStock == null || ammoStock.Count <= 0)
                        ammoCount = 0;
                    else if (ammoStock.Count < ammoCount)
                        ammoCount = ammoStock.Count;
                }
                float freeSpace = Player.GetCargoCapacity() - Player.GetCargoSpaceOccupied() - amount * volume;
                int fitCount = ammoCount;
                if (ammoVolume != 0.0f)
                {
                    fitCount = FloatToInt(freeSpace / ammoVolume);
                    if (fitCount > ammoCount)
                        fitCount = ammoCount;
                }
                int ammoRoom = GameConstants.MaxPlayerAmmo;
                EquipmentItem? heldAmmo = Items.Equipment.FindMatchingCargo(goodInfo.FreeAmmoArchetype, 0, 1.0f);
                if (heldAmmo != null)
                    ammoRoom -= heldAmmo.Count;
                if (fitCount > ammoRoom)
                    fitCount = ammoRoom;
                if (fitCount > 0)
                {
                    if (ammoStock != null)
                    {
                        ammoStock.Count -= fitCount;
                    }
                    Player.RequestAddCargo(goodInfo.FreeAmmoArchetype, fitCount, 1.0f);
                }
            }
        }
        if (Dealer.Mode != DealerKind.Ships)
        {
            LastBoughtGoodId = goodId;
            if (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment)
                BoughtMountable = true;
            else
                BoughtCargo = true;
        }
    }

    public void Sell(uint amount)
    {
        if (amount == 0)
            return;
        EquipmentItem? item = GetSelectedItem();
        if (item == null)
            return;

        if (ShownCategory == InventoryCategory.Weapons)
            WeaponGroups.Instance.RemoveWeapon(item.Hardpoint.Value);
        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        GoodId goodId = GoodList.GetGoodId(item.GetArchetypeId());
        LocationMarketGood? marketGood = market.FindGood(goodId);
        if (marketGood != null)
        {
            uint heldCount = (uint)item.Count;
            if (heldCount < amount)
                amount = heldCount;
            marketGood.Count += (int)amount;
            int paid;
            if (GetCategory(item.GetArchetypeId()) != InventoryCategory.Commodities &&
                !GoodList.IsCombinable(item.GetArchetypeId()) && OpeningEquipment.FindEquipmentItem(item.GetId()) != null)
            {
                paid = (int)((uint)UsedPrice(FloatToInt(market.GetPrice(marketGood.Entry.GoodId) * item.GetStatus())) * amount);
            }
            else
                paid = FloatToInt(market.GetPrice(marketGood.Entry.GoodId) * amount);
            Player.RequestAddCash(paid);
            Traded = true;
            Player.RequestRemoveItem(item.GetId(), (int)amount);
            Items.SetShip(Player.GetEquipment(), true);
            if (amount == heldCount && Panes != null)
                ClearInformation();
        }
        NavBar.SetRepairDisabled(false);
    }

    public int GetPriceWithAmmo(GoodId goodId)
    {
        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        if (market == null)
            return 0;

        int price = FloatToInt(market.GetPrice(goodId));
        GoodInfo? goodInfo = GoodList.FindById(goodId);
        if (goodInfo != null && goodInfo.FreeAmmoArchetype != ArchetypeId.None && goodInfo.FreeAmmoCount > 0)
        {
            GoodId ammoGoodId = GoodList.GetGoodId(goodInfo.FreeAmmoArchetype);
            int ammoPrice = FloatToInt(market.GetPrice(ammoGoodId));
            int ammoCount = goodInfo.FreeAmmoCount;
            LocationMarketGood? stock = market.FindGood(ammoGoodId);
            if (stock == null || stock.Count <= 0)
                ammoCount = 0;
            else if (stock.Count < ammoCount)
                ammoCount = stock.Count;

            InventoryItems playerItems = IsDealer ? ((NeuroNetDealer)this).RequiredInventory.Items : Items;
            float volume = GetGoodVolume(goodId);
            float ammoVolume = GetGoodVolume(ammoGoodId);
            if (volume > 0.0f && ammoVolume > 0.0f)
            {
                float capacity = 0, used = 0;
                playerItems.GetCargo(ref capacity, ref used);
                int fitCount = FloatToInt((capacity - used - volume) / ammoVolume);
                if (fitCount < 0)
                    fitCount = 0;
                if (ammoCount > fitCount)
                    ammoCount = fitCount;
            }
            int ammoRoom = GameConstants.MaxPlayerAmmo;
            EquipmentItem? heldAmmo = playerItems.Equipment.FindMatchingCargo(goodInfo.FreeAmmoArchetype, 0, 1.0f);
            if (heldAmmo != null)
                ammoRoom -= heldAmmo.Count;
            if (ammoCount > ammoRoom)
                ammoCount = ammoRoom;
            price += ammoCount * ammoPrice;
        }
        return price;
    }

    public void SelectCategory(InventoryCategory category, bool dealerToo)
    {
        ShownCategory = category;
        if (Dealer == null && !IsDealer)
            s_inventoryTab = category;
        FirstShownRow = 0;
        SelectedRow = -1;
        UpdateTabs();
        ShowJettisonDialog(false);
        Deselect();
        if (ScrollBar != null)
            ScrollBar.SetScrollPosition(0);
        if (Dealer != null && dealerToo && Dealer.Mode != DealerKind.Commodities)
        {
            Dealer.SelectCategory(ShownCategory, true);
            Dealer.Deselect();
        }
    }

    public void UpdateRows(uint rowCount)
    {
        bool tradeInPending = IsDealer && ((NeuroNetDealer)this).TradeInPending;
        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
        {
            bool empty = FirstShownRow + (uint)rowIndex >= rowCount || tradeInPending;
            bool noDealer = empty || (Dealer != null && !Dealer.Visible);
            bool noTrade = true;
            if (Dealer != null)
            {
                if (Dealer.Mode == DealerKind.Equipment)
                {
                    if (ShownCategory != InventoryCategory.Commodities)
                        noTrade = false;
                }
                else if (Dealer.Mode == DealerKind.Commodities && ShownCategory == InventoryCategory.Commodities)
                    noTrade = false;
                if (Dealer.Mode == DealerKind.Ships)
                    noTrade = false;
            }
            if (IsDealer)
                noTrade = false;

            WindowControl? name = RowNames[rowIndex];
            if (name != null)
                name.SetShown(!empty);
            WindowControl? price = RowPrices[rowIndex];
            if (price != null)
                price.SetShown(!(noDealer || noTrade));
            WindowControl? counts = RowCounts[rowIndex];
            if (counts != null && empty)
                counts.Hide();
            WindowControl? deal = RowDeals[rowIndex];
            if (deal != null)
                deal.SetShown(!(noDealer || noTrade));
            CargoBarControl? damage = RowDamage[rowIndex];
            if (damage != null)
                damage.SetShown(!empty);
            WindowControl? missionText = RowMissionTexts[rowIndex];
            if (missionText != null)
                missionText.SetShown(!empty);
            ToggleButtonControl? mountToggle = RowMountToggles[rowIndex];
            if (mountToggle != null)
            {
                if (empty || ShownCategory == InventoryCategory.Commodities || ShownCategory == InventoryCategory.Ammo)
                    mountToggle.Hide();
                if (IsDealer)
                {
                    if (((NeuroNetDealer)this).Mode != DealerKind.Ships)
                        mountToggle.Active = false;
                }
                else if (!Player.IsDocked())
                    mountToggle.Active = false;
            }
            WindowControl? view = RowViews[rowIndex];
            WindowControl? button = RowButtons[rowIndex];
            StaticControl? mesh = RowMeshes[rowIndex];
            if (view != null && button != null && mesh != null)
            {
                button.Show();
                mesh.SetShown(!empty);
                view.Show();
                view.Active = !empty;
                button.Active = !empty;
                if (empty)
                {
                    view.SetToolTip(StringId.None);
                    button.SetToolTip(StringId.None);
                }
            }
        }

        if (TradeRouteButton != null && TradeRouteText != null)
        {
            EquipmentItem? item = GetSelectedItem();
            bool temporary = item != null && item.GetTemporary();
            if (ShownCategory == InventoryCategory.Commodities && SelectedRow != -1 && !temporary && !IsScanner() &&
                (_jettisonDialog == null || !_jettisonDialog[JettisonTitleSlot].Visible))
            {
                TradeRouteButton.Show();
                TradeRouteText.Show();
                return;
            }
            TradeRouteButton.Hide();
            TradeRouteText.Hide();
        }
    }

    public void MountItem(EquipmentItem item, bool unmount)
    {
        InventoryCategory category = GetCategory(item);
        if (category != InventoryCategory.Weapons && category != InventoryCategory.Equipment)
        {
            bool throughServer = Dealer != null && Dealer.Mode == DealerKind.Equipment;
            if (!unmount)
            {
                Archetype.Equipment? archetype = Archetype.GetEquipment(item.GetArchetypeId());
                if (archetype != null)
                {
                    Archetype.ClassType type = archetype.GetClassType();
                    foreach (EquipmentItem other in Items.Equipment.Equip)
                    {
                        if (other == item)
                            continue;
                        Archetype.Equipment? otherArchetype = Archetype.GetEquipment(other.GetArchetypeId());
                        if (otherArchetype == null || otherArchetype.GetClassType() != type)
                            continue;
                        if (throughServer)
                            Player.RequestModifyItem(other.Id, other.Hardpoint, other.Count, other.GetStatus(), false);
                        else
                            other.SetEquipped(false);
                    }
                }
                if (throughServer)
                    Player.RequestModifyItem(item.Id, item.Hardpoint, item.Count, item.GetStatus(), true);
                else
                    item.SetEquipped(true);
            }
            else if (throughServer)
                Player.RequestModifyItem(item.Id, item.Hardpoint, item.Count, item.GetStatus(), false);
            else
                item.SetEquipped(false);
            return;
        }

        ItemIdToChoose = item.Id;
        if (unmount)
        {
            float volume = item.GetArchetypeId() != ArchetypeId.None ? GetArchetypeVolume(item.GetArchetypeId()) : 0.0f;
            int itemCount = item.Count;
            if (itemCount < 1)
                itemCount = 1;
            float capacity = 0, used = 0;
            Items.GetCargo(ref capacity, ref used);
            int neededSpace = FloatToInt(itemCount * volume);
            if (neededSpace > 0 && neededSpace > FloatToInt(capacity - used))
            {
                Messaging.Say(VoiceLine("insufficient_cargo_space"));
                return;
            }
            InterfaceSound.PlayOrRestart(InterfaceSoundId.EquipDetach);
            if (category == InventoryCategory.Weapons)
                WeaponGroups.Instance.RemoveWeapon(item.Hardpoint.Value);
            item.MakeInternal();
            item.SetEquipped(false);
        }
        else
        {
            string? hardpoint = Items.RequiredShipView.FindFreeHardpoint(item, false);
            if (hardpoint == null)
            {
                Messaging.Say(VoiceLine("no_place_to_mount"));
                return;
            }
            item.SetHardpoint((CacheString)hardpoint);
            item.SetEquipped(true);
            Messaging.Say(VoiceLine("mounted"));
            Items.PlaySound(item.GetArchetypeId());
            if (FiresWithoutAmmo(item.GetArchetypeId()))
                WeaponGroups.Instance.AddWeapon(0, hardpoint);
        }

        Items.Show(item);
        if (Dealer != null)
        {
            if (Dealer.Mode != DealerKind.Equipment)
                Items.UpdateView();
            else
                SendEquipment(Items.Equipment);
        }
        else if (unmount && IsDealer)
        {
            if (((NeuroNetDealer)this).Mode == DealerKind.Ships)
                Items.UpdateView();
        }
        else
            SendEquipment(Items.Equipment);
    }

    public bool IsClassMounted(ArchetypeId archetypeId)
    {
        Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
        if (archetype == null)
            return false;

        Archetype.ClassType type = archetype.GetClassType();
        foreach (EquipmentItem item in Items.Equipment.Equip)
        {
            Archetype.Equipment? other = Archetype.GetEquipment(item.GetArchetypeId());
            if (other != null && other.GetClassType() == type && item.IsEquipped())
                return true;
        }
        return false;
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position);
        if (Dealer != null)
            Dealer.MoveTo(position);
    }

    public static string? FormatNumber(ref string buffer, int value, StringId prefix)
    {
        ResourceStrings.Load(prefix, ref buffer, 255);
        if (value == 0)
            return buffer += "0";
        if (value < 0)
            buffer += "-";

        string text;
        uint remaining = value < 0 ? 0u - (uint)value : (uint)value;
        uint divisor = 1000000;
        bool started = false;
        do
        {
            if (remaining >= divisor || started)
            {
                uint thousandsGroup = remaining / divisor;
                text = started ? $"{thousandsGroup:D3}" : $"{thousandsGroup}";
                buffer += text;
                if (divisor > 1)
                    buffer += ",";
                remaining -= thousandsGroup * divisor;
                started = true;
            }
            divisor /= 1000;
        }
        while (divisor > 0);

        return buffer;
    }

    public static void OpenDealer(DealerKind mode, GoodId good)
    {
        if (WindowManager.Find("NN_Dealer") != null)
            return;

        Window3D? window = WindowManager.Find("NN_Inventory");
        bool created = false;
        if (window == null || window.IsClosed)
        {
            window = WindowManager.CreateWindow("NN_Inventory", "NN_Inventory", NeuroNet.GetButton(UserCommand.Inventory), null);
            if (window == null)
                return;
            window.Hide();
            created = true;
        }
        NeuroNet.SetWindowPosition(UserCommand.Inventory, new Vector(-0.64f, 0.33f, -1.288f));
        NeuroNetMainButton.Required.UseBigInfocard();

        NeuroNetInventory inventory = (NeuroNetInventory)window;
        Window3D? dealer = WindowManager.CreateWindow("NN_Dealer", "NN_Dealer", inventory.Parent, null);
        if (dealer != null)
        {
            dealer.Hide();
            NeuroNetDealer dealerWindow = (NeuroNetDealer)dealer;
            inventory.Dealer = dealerWindow;
            inventory.SetDealerMode(mode);
            dealerWindow.FindControls();
            if (created)
                inventory.FindControls();
            if (inventory.Dealer != null)
            {
                inventory.Dealer.Inventory = inventory;
                inventory.Dealer.Hide();
            }
        }
        inventory.OpenWithDealer();
        inventory.ShowDealerPackage(good);
    }

    public static void OpenShipDealer(uint index)
    {
        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        List<LocationMarketGood> goods = [];
        market.FindGoods(goods, GoodType.Ship);
        if (goods.Count == 0)
            return;

        LocationMarketGood good = goods[0];
        uint packageIndex = 0;
        foreach (LocationMarketGood package in goods)
        {
            if (packageIndex++ == index)
            {
                good = package;
                break;
            }
        }
        OpenDealer(DealerKind.Ships, good.Entry.GoodId);
    }

    public static InventoryCategory GetCategory(ArchetypeId archetypeId)
    {
        Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
        if (archetype == null || archetype.IdsName == StringId.None)
            return InventoryCategory.NotTraded;

        if (LocationController.Instance.CurrentBase != BaseId.None)
        {
            LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
            if (market != null && market.GetPrice(GoodList.GetGoodId(archetypeId)) == 0.0f)
                return InventoryCategory.NotTraded;
        }
        if (GoodList.FindById(GoodList.GetGoodId(archetypeId)) == null)
            return InventoryCategory.NotTraded;

        switch (archetype.GetHardpointType())
        {
            case HardpointType.Gun:
            case HardpointType.Torpedo:
            case HardpointType.MineDropper:
            case HardpointType.CountermeasureDropper:
            case HardpointType.Turret:
            case HardpointType.GunSpecial1:
            case HardpointType.GunSpecial2:
            case HardpointType.GunSpecial3:
            case HardpointType.GunSpecial4:
            case HardpointType.GunSpecial5:
            case HardpointType.GunSpecial6:
            case HardpointType.GunSpecial7:
            case HardpointType.GunSpecial8:
            case HardpointType.GunSpecial9:
            case HardpointType.GunSpecial10:
            case HardpointType.TurretSpecial1:
            case HardpointType.TurretSpecial2:
            case HardpointType.TurretSpecial3:
            case HardpointType.TurretSpecial4:
            case HardpointType.TurretSpecial5:
            case HardpointType.TurretSpecial6:
            case HardpointType.TurretSpecial7:
            case HardpointType.TurretSpecial8:
            case HardpointType.TurretSpecial9:
            case HardpointType.TurretSpecial10:
            case HardpointType.TorpedoSpecial1:
            case HardpointType.TorpedoSpecial2:
                return InventoryCategory.Weapons;
            case HardpointType.Ammo:
                return InventoryCategory.Ammo;
            case HardpointType.ShieldGenerator:
            case HardpointType.FighterShieldGenerator:
            case HardpointType.EliteShieldGenerator:
            case HardpointType.FreighterShieldGenerator:
            case HardpointType.Thruster:
            case HardpointType.FighterShieldSpecial1:
            case HardpointType.FighterShieldSpecial2:
            case HardpointType.FighterShieldSpecial3:
            case HardpointType.FighterShieldSpecial4:
            case HardpointType.FighterShieldSpecial5:
            case HardpointType.FighterShieldSpecial6:
            case HardpointType.FighterShieldSpecial7:
            case HardpointType.FighterShieldSpecial8:
            case HardpointType.FighterShieldSpecial9:
            case HardpointType.FighterShieldSpecial10:
            case HardpointType.EliteShieldSpecial1:
            case HardpointType.EliteShieldSpecial2:
            case HardpointType.EliteShieldSpecial3:
            case HardpointType.EliteShieldSpecial4:
            case HardpointType.EliteShieldSpecial5:
            case HardpointType.EliteShieldSpecial6:
            case HardpointType.EliteShieldSpecial7:
            case HardpointType.EliteShieldSpecial8:
            case HardpointType.EliteShieldSpecial9:
            case HardpointType.EliteShieldSpecial10:
            case HardpointType.FreighterShieldSpecial1:
            case HardpointType.FreighterShieldSpecial2:
            case HardpointType.FreighterShieldSpecial3:
            case HardpointType.FreighterShieldSpecial4:
            case HardpointType.FreighterShieldSpecial5:
            case HardpointType.FreighterShieldSpecial6:
            case HardpointType.FreighterShieldSpecial7:
            case HardpointType.FreighterShieldSpecial8:
            case HardpointType.FreighterShieldSpecial9:
            case HardpointType.FreighterShieldSpecial10:
                return InventoryCategory.Equipment;
            case HardpointType.Internal:
                return InventoryCategory.Internal;
            default:
                return InventoryCategory.Commodities;
        }
    }

    public static bool HasLauncherFor(EquipmentItemList list, ArchetypeId ammoId)
    {
        foreach (EquipmentItem item in list.Equip)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(item.GetArchetypeId());
            if (archetype == null)
                continue;
            Archetype.ClassType type = archetype.GetClassType();
            if (type != Archetype.ClassType.Gun && type != Archetype.ClassType.MineDropper && type != Archetype.ClassType.CounterMeasureDropper)
                continue;
            Archetype.Launcher launcher = (Archetype.Launcher)archetype;
            if (launcher.ProjectileArchetype.IsEmpty())
                continue;
            Archetype.Equipment? ammo = Archetype.GetEquipmentByName(launcher.ProjectileArchetype);
            if (ammo != null && ammo.GetId() == ammoId)
                return true;
        }
        return false;
    }

    public static float GetBaseFeeling()
    {
        ReputationGroupId faction = default;
        if (!GetBaseFaction(ref faction))
            return 1.0f;

        int reputation = Player.GetReputation();
        float feeling = 0;
        if (Reputation.Vibe.GetGroupFeelingsTowards(reputation, faction, ref feeling))
            return feeling;
        return 1.0f;
    }

    public static void SetDealerReputation(global::System.Collections.Generic.List<ReputationRelation> feelings)
    {
        NeuroNetDealer? dealer = (NeuroNetDealer?)WindowManager.Find("NN_Dealer");
        if (dealer == null)
            return;

        ReputationGroupId faction = default;
        if (!GetBaseFaction(ref faction) || faction == ReputationGroupId.None)
            return;
        foreach (ReputationRelation feeling in feelings)
        {
            if (feeling.Group == faction)
            {
                dealer.Reputation = feeling.Feeling;
                return;
            }
        }
    }

    internal const int RowsPerPage = 5;

    internal static uint VoiceLine(string? name)
    {
        return NicknameId.Create(name);
    }

    internal static InventoryCategory s_inventoryTab = InventoryCategory.Weapons;
    internal static readonly string[] s_dealIcons = new string[] { "Interface\\NeuroNet\\Inventory\\INV_green_circle.3db", "Interface\\NeuroNet\\Inventory\\INV_red_circle.3db", "Interface\\NeuroNet\\Inventory\\INV_yellow_circle.3db", "Interface\\NeuroNet\\Inventory\\INV_green_square.3db", "Interface\\NeuroNet\\Inventory\\INV_red_square.3db", "Interface\\NeuroNet\\Inventory\\INV_yellow_square.3db" };
    internal static readonly StringId[] s_emptyHardpointInfocardIds = [(StringId)0x38B, (StringId)0x38C, (StringId)0x394, (StringId)0x38F, (StringId)0x38D, (StringId)0x38E, (StringId)0x390, (StringId)0x391, (StringId)0x392, (StringId)0x393];

    internal static HardpointType GetBestHardpointType(Archetype.Equipment archetype)
    {
        HardpointType type = archetype.GetHardpointType();
        if (archetype.GetClassType() == Archetype.ClassType.Gun)
        {
            Archetype.Gun gun = (Archetype.Gun)archetype;
            int typeCount = gun.GetHardpointTypeCount();
            for (int typeIndex = 0; typeIndex < typeCount; typeIndex++)
            {
                if (gun.GetHardpointTypeByIndex(typeIndex) > type)
                    type = gun.GetHardpointTypeByIndex(typeIndex);
            }
        }
        return type;
    }

    internal static int GetHardpointClass(HardpointType type)
    {
        switch (type)
        {
            case HardpointType.GunSpecial1:
            case HardpointType.TurretSpecial1:
            case HardpointType.FighterShieldSpecial1:
            case HardpointType.EliteShieldSpecial1:
            case HardpointType.FreighterShieldSpecial1:
                return 1;
            case HardpointType.GunSpecial2:
            case HardpointType.TurretSpecial2:
            case HardpointType.FighterShieldSpecial2:
            case HardpointType.EliteShieldSpecial2:
            case HardpointType.FreighterShieldSpecial2:
                return 2;
            case HardpointType.GunSpecial3:
            case HardpointType.TurretSpecial3:
            case HardpointType.FighterShieldSpecial3:
            case HardpointType.EliteShieldSpecial3:
            case HardpointType.FreighterShieldSpecial3:
                return 3;
            case HardpointType.GunSpecial4:
            case HardpointType.TurretSpecial4:
            case HardpointType.FighterShieldSpecial4:
            case HardpointType.EliteShieldSpecial4:
            case HardpointType.FreighterShieldSpecial4:
                return 4;
            case HardpointType.GunSpecial5:
            case HardpointType.TurretSpecial5:
            case HardpointType.FighterShieldSpecial5:
            case HardpointType.EliteShieldSpecial5:
            case HardpointType.FreighterShieldSpecial5:
                return 5;
            case HardpointType.GunSpecial6:
            case HardpointType.TurretSpecial6:
            case HardpointType.FighterShieldSpecial6:
            case HardpointType.EliteShieldSpecial6:
            case HardpointType.FreighterShieldSpecial6:
                return 6;
            case HardpointType.GunSpecial7:
            case HardpointType.TurretSpecial7:
            case HardpointType.FighterShieldSpecial7:
            case HardpointType.EliteShieldSpecial7:
            case HardpointType.FreighterShieldSpecial7:
                return 7;
            case HardpointType.GunSpecial8:
            case HardpointType.TurretSpecial8:
            case HardpointType.FighterShieldSpecial8:
            case HardpointType.EliteShieldSpecial8:
            case HardpointType.FreighterShieldSpecial8:
                return 8;
            case HardpointType.GunSpecial9:
            case HardpointType.TurretSpecial9:
            case HardpointType.FighterShieldSpecial9:
            case HardpointType.EliteShieldSpecial9:
            case HardpointType.FreighterShieldSpecial9:
                return 9;
            case HardpointType.GunSpecial10:
            case HardpointType.TurretSpecial10:
            case HardpointType.FighterShieldSpecial10:
            case HardpointType.EliteShieldSpecial10:
            case HardpointType.FreighterShieldSpecial10:
                return 10;
            default:
                return 0;
        }
    }

    internal static StringId GetHardpointClassName(HardpointType type)
    {
        switch (type)
        {
            case HardpointType.GunSpecial1:
            case HardpointType.GunSpecial2:
            case HardpointType.GunSpecial3:
            case HardpointType.GunSpecial4:
            case HardpointType.GunSpecial5:
            case HardpointType.GunSpecial6:
            case HardpointType.GunSpecial7:
            case HardpointType.GunSpecial8:
            case HardpointType.GunSpecial9:
            case HardpointType.GunSpecial10:
                return IdsGunClass;
            case HardpointType.TurretSpecial1:
            case HardpointType.TurretSpecial2:
            case HardpointType.TurretSpecial3:
            case HardpointType.TurretSpecial4:
            case HardpointType.TurretSpecial5:
            case HardpointType.TurretSpecial6:
            case HardpointType.TurretSpecial7:
            case HardpointType.TurretSpecial8:
            case HardpointType.TurretSpecial9:
            case HardpointType.TurretSpecial10:
                return IdsTurretClass;
            case HardpointType.FighterShieldSpecial1:
            case HardpointType.FighterShieldSpecial2:
            case HardpointType.FighterShieldSpecial3:
            case HardpointType.FighterShieldSpecial4:
            case HardpointType.FighterShieldSpecial5:
            case HardpointType.FighterShieldSpecial6:
            case HardpointType.FighterShieldSpecial7:
            case HardpointType.FighterShieldSpecial8:
            case HardpointType.FighterShieldSpecial9:
            case HardpointType.FighterShieldSpecial10:
                return IdsFighterShieldClass;
            case HardpointType.EliteShieldSpecial1:
            case HardpointType.EliteShieldSpecial2:
            case HardpointType.EliteShieldSpecial3:
            case HardpointType.EliteShieldSpecial4:
            case HardpointType.EliteShieldSpecial5:
            case HardpointType.EliteShieldSpecial6:
            case HardpointType.EliteShieldSpecial7:
            case HardpointType.EliteShieldSpecial8:
            case HardpointType.EliteShieldSpecial9:
            case HardpointType.EliteShieldSpecial10:
                return IdsEliteShieldClass;
            case HardpointType.FreighterShieldSpecial1:
            case HardpointType.FreighterShieldSpecial2:
            case HardpointType.FreighterShieldSpecial3:
            case HardpointType.FreighterShieldSpecial4:
            case HardpointType.FreighterShieldSpecial5:
            case HardpointType.FreighterShieldSpecial6:
            case HardpointType.FreighterShieldSpecial7:
            case HardpointType.FreighterShieldSpecial8:
            case HardpointType.FreighterShieldSpecial9:
            case HardpointType.FreighterShieldSpecial10:
                return IdsFreighterShieldClass;
            default:
                return StringId.None;
        }
    }

    internal static ArchetypeId GetLauncherAmmo(ArchetypeId archetypeId)
    {
        Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
        if (archetype == null)
            return ArchetypeId.None;
        Archetype.ClassType type = archetype.GetClassType();
        if (type != Archetype.ClassType.Gun && type != Archetype.ClassType.MineDropper && type != Archetype.ClassType.CounterMeasureDropper)
            return ArchetypeId.None;
        Archetype.Launcher launcher = (Archetype.Launcher)archetype;
        if (launcher.ProjectileArchetype.IsEmpty())
            return ArchetypeId.None;
        return new ArchetypeId(launcher.ProjectileArchetype.GetId());
    }

    internal static bool FiresWithoutAmmo(ArchetypeId archetypeId)
    {
        Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
        if (archetype == null || archetype.GetClassType() != Archetype.ClassType.Gun)
            return false;
        Archetype.Launcher launcher = (Archetype.Launcher)archetype;
        if (launcher.ProjectileArchetype.IsEmpty())
            return false;
        Archetype.Munition? ammo =
            (Archetype.Munition?)Archetype.GetEquipmentByName(launcher.ProjectileArchetype);
        return ammo != null && !ammo.RequiresAmmo;
    }

    internal static float GetArchetypeVolume(ArchetypeId archetypeId)
    {
        Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
        return archetype != null ? archetype.Volume : 0.0f;
    }

    internal static float GetGoodVolume(GoodId good)
    {
        ArchetypeId archetypeId = GoodList.GetArchetypeId(good);
        return archetypeId != ArchetypeId.None ? GetArchetypeVolume(archetypeId) : 0.0f;
    }

    internal static int UsedPrice(int price)
    {
        return FloatToInt(price * 0.3f + 0.49999f);
    }

    internal static void SendEquipment(EquipmentItemList equipment)
    {
        if (!Player.IsDocked())
            return;
        Player.RequestEquipment(equipment);
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.SetEquipment(equipment);
            ship.Load();
        }
    }

    internal static void SetRichText(RichTextWindow window, RenderDisplayList list)
    {
        window.SetScroll(0, 0);
        window.Clear();
        window.Append(list);
    }

    internal static bool GetBaseFaction(ref ReputationGroupId faction)
    {
        Universe.StarSystem? system = Universe.GetSystem(Player.GetSystem());
        if (system == null)
            return false;

        BaseId @base = Player.GetBase();
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = system.GetObjectCount();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (system.GetObject((int)objectIndex, systemObject) && systemObject.DockWith == @base)
            {
                string reputation = systemObject.Reputation;
                faction = Reputation.GetId(reputation.Length > KnowledgeMap.ReputationNameLength ? reputation[..KnowledgeMap.ReputationNameLength] : reputation);
                return true;
            }
        }
        return false;
    }

    internal static void JettisonChosen(NeuroNetInventory inventory)
    {
        if (inventory.SelectedRow == -1)
            return;

        EquipmentItem? item = inventory.GetSelectedItem();
        if (item == null || item.IsEquipped())
            return;
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
            return;
        player.JettisonCargo(item.GetId(), (uint)inventory.JettisonCount, Player.ClientId);
        inventory.JettisonTimer = 1.0f;
        Messaging.Say(VoiceLine("cargo_jettisoned"));
    }

    internal static void ForgetOtherInformation(NeuroNetInventory inventory)
    {
        if (inventory.Dealer != null)
        {
            inventory.Dealer.ShownArchetypeId = ArchetypeId.None;
            inventory.Dealer.ShownInfocardIds = StringId.None;
        }
        if (inventory.IsDealer)
        {
            NeuroNetInventory partner = ((NeuroNetDealer)inventory).RequiredInventory;
            partner.ShownArchetypeId = ArchetypeId.None;
            partner.ShownInfocardIds = StringId.None;
        }
    }

    internal static RenderDisplayList InfocardText(StringId ids)
    {
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        RichText.ReadInfocard(ids, list);
        return list;
    }

    internal static void ClearRichText(RichTextWindow window)
    {
        window.SetScroll(0, 0);
        window.Clear();
    }

    public sealed record InformationPanes(RichTextWindow Facts, RichTextWindow StatisticNames, RichTextWindow StatisticValues);

    public class PricedItem
    {
        public ushort Id;
        public float Price;
    }

    internal static bool ScanInteger(string text, ref int number)
    {
        ReadOnlySpan<char> rest = text.AsSpan().TrimStart(" \t\n\v\f\r");
        int signLength = rest.Length != 0 && rest[0] is '+' or '-' ? 1 : 0;
        int end = signLength;
        while (end < rest.Length && char.IsAsciiDigit(rest[end]))
            end++;
        if (end == signLength)
            return false;
        number = int.TryParse(rest[..end], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed) ? parsed :
            rest[0] == '-' ? int.MinValue : int.MaxValue;
        return true;
    }

    internal static void AppendStatisticLine(RenderDisplayList list, bool labels, StringId label, string? value)
    {
        string line = "";
        if (labels)
            ResourceStrings.Load(label, ref line, 255);
        line += value != null ? value : "\n";
        RichText.Read(line, (uint)line.Length, list, false);
    }

    internal static string? IntegerValueLine(ref string text, int value)
    {
        text = value.ToString(CultureInfo.InvariantCulture) + "\n";
        return text;
    }

    internal static string? DecimalValueLine(ref string text, float value)
    {
        text = value.ToString("F2", CultureInfo.InvariantCulture) + "\n";
        return text;
    }

    internal static string? UnitValueLine(ref string text, int value, StringId unit)
    {
        text = value.ToString(CultureInfo.InvariantCulture);
        string unitText = "";
        ResourceStrings.Load(unit, ref unitText, 255);
        text += unitText;
        text += "\n";
        return text;
    }

    internal static void AppendClassLine(RenderDisplayList list, HardpointType type, bool labels, bool values, ref string text)
    {
        StringId label = GetHardpointClassName(type);
        if (label != StringId.None)
            AppendStatisticLine(list, labels, label, values ? IntegerValueLine(ref text, GetHardpointClass(type)) : null);
    }

    internal static void AppendEquipmentStatistics(RenderDisplayList list, ArchetypeId archetypeId, bool labels, bool values)
    {
        string text = "";
        Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
        if (archetype == null)
            return;

        switch (archetype.GetClassType())
        {
            case Archetype.ClassType.MineDropper:
            {
                Archetype.MineDropper dropper = (Archetype.MineDropper)archetype;
                if (dropper.ProjectileArchetype.IsEmpty())
                    return;
                Archetype.Equipment? mineArchetype = Archetype.GetEquipmentByName(dropper.ProjectileArchetype);
                if (mineArchetype == null || mineArchetype.GetClassType() != Archetype.ClassType.Mine)
                    return;
                Archetype.Mine mine = (Archetype.Mine)mineArchetype;
                float hullDamage = 0.0f;
                float energyDamage = 0.0f;
                if (!mine.ExplosionArchetype.IsEmpty())
                {
                    Archetype.Explosion? explosion = Archetype.GetExplosion(mine.ExplosionArchetype);
                    if (explosion != null)
                    {
                        hullDamage = explosion.HullDamage;
                        energyDamage = explosion.EnergyDamage;
                    }
                }
                AppendStatisticLine(list, labels, IdsHullDamage, values ? IntegerValueLine(ref text, FloatToInt(hullDamage)) : null);
                AppendStatisticLine(list, labels, IdsShieldDamage, values ?
                    IntegerValueLine(ref text, FloatToInt(hullDamage * ShieldConstants.HullDamageFactor + energyDamage)) : null);
                AppendStatisticLine(list, labels, IdsTopSpeed, values ? UnitValueLine(ref text, FloatToInt(mine.TopSpeed), IdsMetersPerSecond) : null);
                return;
            }

            case Archetype.ClassType.Gun:
            {
                Archetype.Gun gun = (Archetype.Gun)archetype;
                AppendClassLine(list, GetBestHardpointType(archetype), labels, values, ref text);
                if (gun.ProjectileArchetype.IsEmpty())
                    return;
                Archetype.Equipment? munitionArchetype = Archetype.GetEquipmentByName(gun.ProjectileArchetype);
                if (munitionArchetype == null || munitionArchetype.GetClassType() != Archetype.ClassType.Munition)
                    return;
                Archetype.Munition munition = (Archetype.Munition)munitionArchetype;
                float hullDamage = 0.0f;
                float energyDamage = 0.0f;
                if (!munition.ExplosionArchetype.IsEmpty())
                {
                    Archetype.Explosion? explosion = Archetype.GetExplosion(munition.ExplosionArchetype);
                    if (explosion != null)
                    {
                        hullDamage = explosion.HullDamage;
                        energyDamage = explosion.EnergyDamage;
                    }
                }
                float totalHullDamage = hullDamage + munition.HullDamage;
                AppendStatisticLine(list, labels, IdsHullDamage, values ? IntegerValueLine(ref text, FloatToInt(totalHullDamage)) : null);
                AppendStatisticLine(list, labels, IdsShieldDamage, values ? IntegerValueLine(ref text,
                    FloatToInt((energyDamage + munition.EnergyDamage) + totalHullDamage * ShieldConstants.HullDamageFactor)) : null);

                float range = munition.LifeTime * gun.MuzzleVelocity;
                float speed = gun.MuzzleVelocity;
                if (!munition.MotorId.IsEmpty())
                {
                    Archetype.MotorData? motor = Archetype.GetMotor(new ArchetypeId(munition.MotorId.GetId()));
                    if (motor != null && motor.Lifetime > 0.0f)
                    {
                        range = munition.SeekerRange;
                        speed += (motor.Lifetime - motor.Delay) * motor.Acceleration;
                    }
                }
                AppendStatisticLine(list, labels, IdsRange, values ? UnitValueLine(ref text, FloatToInt(range), IdsMeters) : null);
                AppendStatisticLine(list, labels, IdsProjectileSpeed, values ? UnitValueLine(ref text, FloatToInt(speed), IdsMetersPerSecond) : null);
                float refireRate = gun.RefireDelay > 0.0f ? 1.0f / gun.RefireDelay : 0.0f;
                AppendStatisticLine(list, labels, IdsRefireRate, values ? DecimalValueLine(ref text, refireRate) : null);
                if (munition.Seeker != Archetype.Munition.SeekerType.None)
                    AppendStatisticLine(list, labels, IdsTurnRate, values ? DecimalValueLine(ref text, munition.MaxAngularVelocity) : null);
                else
                    AppendStatisticLine(list, labels, IdsEnergyUsage, values ? IntegerValueLine(ref text, FloatToInt(gun.PowerUsage)) : null);
                break;
            }

            case Archetype.ClassType.Munition:
            case Archetype.ClassType.Mine:
            {
                if (archetype.ExplosionArchetype.IsEmpty())
                    return;
                Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
                if (explosion == null)
                    return;
                float hullDamage = explosion.HullDamage;
                AppendStatisticLine(list, labels, IdsHullDamage, values ? IntegerValueLine(ref text, FloatToInt(hullDamage)) : null);
                AppendStatisticLine(list, labels, IdsShieldDamage, values ? IntegerValueLine(ref text,
                    FloatToInt(hullDamage * ShieldConstants.HullDamageFactor + explosion.EnergyDamage)) : null);
                AppendStatisticLine(list, labels, IdsExplosionRange, values ? UnitValueLine(ref text, FloatToInt(explosion.Radius), IdsMeters) : null);
                break;
            }

            case Archetype.ClassType.RepairKit:
                AppendStatisticLine(list, labels, IdsRepairCapacity, values ? IntegerValueLine(ref text, FloatToInt(archetype.HitPoints)) : null);
                break;

            case Archetype.ClassType.ShieldBattery:
                AppendStatisticLine(list, labels, IdsEnergyCapacity, values ? IntegerValueLine(ref text, FloatToInt(archetype.HitPoints)) : null);
                break;

            case Archetype.ClassType.Thruster:
            {
                Archetype.Thruster thruster = (Archetype.Thruster)archetype;
                AppendStatisticLine(list, labels, IdsThrusterDrain, values ? IntegerValueLine(ref text, FloatToInt(thruster.PowerUsage)) : null);
                AppendStatisticLine(list, labels, IdsThrusterTopSpeed, values ?
                    DecimalValueLine(ref text, (thruster.MaxForce + 48000.0f) * (1.0f / 600.0f)) : null);
                break;
            }

            case Archetype.ClassType.ShieldGenerator:
            {
                Archetype.ShieldGenerator shield = (Archetype.ShieldGenerator)archetype;
                AppendClassLine(list, archetype.GetHardpointType(), labels, values, ref text);
                AppendStatisticLine(list, labels, IdsShieldCapacity, values ? IntegerValueLine(ref text, FloatToInt(shield.MaxCapacity)) : null);
                AppendStatisticLine(list, labels, IdsRegenerationRate, values ? IntegerValueLine(ref text, FloatToInt(shield.RegenerationRate)) : null);
                AppendStatisticLine(list, labels, IdsRegenerationPowerDrain, values ? IntegerValueLine(ref text, FloatToInt(shield.RebuildPowerDraw)) : null);
                break;
            }

            case Archetype.ClassType.CounterMeasure:
            case Archetype.ClassType.CounterMeasureDropper:
            {
                Archetype.CounterMeasure? countermeasure = null;
                if (archetype.GetClassType() == Archetype.ClassType.CounterMeasureDropper)
                {
                    Archetype.Equipment? countermeasureArchetype = Archetype.GetEquipmentByName(
                        ((Archetype.CounterMeasureDropper)archetype).ProjectileArchetype);
                    if (countermeasureArchetype == null || countermeasureArchetype.GetClassType() != Archetype.ClassType.CounterMeasure)
                        return;
                    countermeasure = (Archetype.CounterMeasure)countermeasureArchetype;
                }
                else
                    countermeasure = (Archetype.CounterMeasure)archetype;
                AppendStatisticLine(list, labels, IdsDecoyRange, values ? UnitValueLine(ref text, FloatToInt(countermeasure.Range), IdsMeters) : null);
                if (values)
                    text = countermeasure.DiversionPercentage.ToString(CultureInfo.InvariantCulture) + "%\n";
                AppendStatisticLine(list, labels, IdsDecoyEffectiveness, values ? text : null);
                break;
            }

            default:
                AppendStatisticLine(list, false, StringId.None, null);
                break;
        }
    }

    internal const int TransferButtonSlot = 0;
    internal const int TransferViewSlot = 1;
    internal const int TransferMeshSlot = 2;
    internal const int TransferNameSlot = 3;
    internal const int TransferHealthSlot = 4;
    internal const int TransferPriceSlot = 5;
    internal const int TransferDealSlot = 6;
    internal const int TransferSlotCount = 7;
    internal const int JettisonTitleSlot = 0;
    internal const int JettisonSliderSlot = 1;
    internal const int JettisonQuantityTextSlot = 2;
    internal const int JettisonQuantityEditSlot = 3;
    internal const int JettisonCancelButtonSlot = 4;
    internal const int JettisonCancelTextSlot = 5;
    internal const int JettisonAcceptButtonSlot = 6;
    internal const int JettisonAcceptTextSlot = 7;
    internal const int JettisonSlotCount = 8;
    internal const int WeaponsTab = 0;
    internal const int CargoBayTab = 1;
    internal const int EquipmentTab = 2;
    internal const int CommodityTab = 3;
    internal const int AmmoTab = 4;
    internal const int TabCount = 5;

    internal const StringId IdsCargoSpace = (StringId)0x43B;
    internal const StringId IdsQuantityTip = (StringId)0xBCF;
    internal const StringId IdsUnitSellPrice = (StringId)0xBD4;
    internal const StringId IdsQuantityLabel = (StringId)0x47A;
    internal const StringId IdsInventoryTitle = (StringId)0x213F;
    internal const StringId IdsWeaponsTip = (StringId)0x2135;
    internal const StringId IdsAmmunitionTip = (StringId)0x214A;
    internal const StringId IdsExternalEquipmentTip = (StringId)0x2142;
    internal const StringId IdsInternalEquipmentTip = (StringId)0x2141;
    internal const StringId IdsCommoditiesTip = (StringId)0x2138;
    internal const StringId IdsTradeRoutesTip = (StringId)0x3D4;
    internal const StringId IdsTradeRoutes = (StringId)0x3DC;
    internal const StringId IdsShipInfocardTip = (StringId)0xBC4;
    internal const StringId IdsJettisonTip = (StringId)0xBC6;
    internal const StringId IdsJettisonQuestion = (StringId)0x638;
    internal const StringId IdsCancelJettisonTip = (StringId)0x639;
    internal const StringId IdsAcceptJettisonTip = (StringId)0x63A;
    internal const StringId IdsJettison = (StringId)0x2146;
    internal const StringId IdsMountedTip = (StringId)0x425;
    internal const StringId IdsUnmountedTip = (StringId)0x426;
    internal const StringId IdsShipInfocard = (StringId)0x387;
    internal const StringId IdsItemInfocard = (StringId)0x388;
    internal const StringId IdsBlankName = (StringId)0x38A;
    internal const StringId IdsMissionCargo = (StringId)0x576;
    internal const StringId IdsCargoSpaceFormat = (StringId)0x49B;
    internal const StringId IdsMounted = (StringId)0x52A;
    internal const StringId IdsInCargo = (StringId)0x52B;
    internal const StringId IdsMovedCargo = (StringId)0x487;
    internal const StringId IdsStatistics = (StringId)0x6E1;
    internal const StringId IdsClassPrefix = (StringId)0x3DF;
    internal const StringId IdsClassSuffix = (StringId)0x3E0;
    internal const StringId IdsGoodBuyPriceTip = (StringId)0x417;
    internal const StringId IdsBadBuyPriceTip = (StringId)0x418;
    internal const StringId IdsAverageBuyPriceTip = (StringId)0x419;
    internal const StringId IdsGoodSellPriceTip = (StringId)0x41A;
    internal const StringId IdsBadSellPriceTip = (StringId)0x41B;
    internal const StringId IdsAverageSellPriceTip = (StringId)0x41C;
    internal const StringId IdsGunClass = (StringId)0x395;
    internal const StringId IdsTurretClass = (StringId)0x396;
    internal const StringId IdsFighterShieldClass = (StringId)0x397;
    internal const StringId IdsEliteShieldClass = (StringId)0x398;
    internal const StringId IdsFreighterShieldClass = (StringId)0x399;
    internal const StringId IdsHullDamage = (StringId)0x6CF;
    internal const StringId IdsShieldDamage = (StringId)0x6D0;
    internal const StringId IdsRange = (StringId)0x6D1;
    internal const StringId IdsProjectileSpeed = (StringId)0x6D2;
    internal const StringId IdsRefireRate = (StringId)0x6D3;
    internal const StringId IdsEnergyUsage = (StringId)0x6D4;
    internal const StringId IdsExplosionRange = (StringId)0x6D5;
    internal const StringId IdsDecoyRange = (StringId)0x6D6;
    internal const StringId IdsDecoyEffectiveness = (StringId)0x6D7;
    internal const StringId IdsShieldCapacity = (StringId)0x6D8;
    internal const StringId IdsRegenerationRate = (StringId)0x6D9;
    internal const StringId IdsRegenerationPowerDrain = (StringId)0x6DA;
    internal const StringId IdsThrusterTopSpeed = (StringId)0x6DC;
    internal const StringId IdsRepairCapacity = (StringId)0x6DD;
    internal const StringId IdsEnergyCapacity = (StringId)0x6DE;
    internal const StringId IdsThrusterDrain = (StringId)0x3C6;
    internal const StringId IdsTurnRate = (StringId)0x3D1;
    internal const StringId IdsTopSpeed = (StringId)0x3B1;
    internal const StringId IdsMeters = (StringId)0x6DF;
    internal const StringId IdsMetersPerSecond = (StringId)0x6E0;

    internal const StringId IdsCurrencySymbol = (StringId)0x2140;
}
