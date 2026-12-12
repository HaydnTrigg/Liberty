using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Files.Text;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetDealer : NeuroNetInventory
{
    public NeuroNetInventory? Inventory;
    public int Mode;
    public int Quantity;
    public bool TradeInPending;
    public float Reputation;
    public WindowControl? WelcomeText;
    public WindowControl? WelcomeLine;
    public WindowControl? WelcomeHelp;
    public WindowControl? BuyText;
    public WindowControl? BuyArrow;
    public WindowControl? SellText;
    public WindowControl? SellArrow;
    public WindowControl? TradeButton;
    public WindowControl? QuantityPrompt;
    public WindowControl? QuantitySlider;
    public WindowControl? QuantityText;
    public WindowControl? QuantityPrice;
    public WindowControl? QuantityTotal;
    public WindowControl? QuantityTotalText;
    public EditControl? QuantityEdit;
    public WindowControl? TransferQuantity;
    public WindowControl? MessageText;
    public WindowControl? PlusMinus;
    public WindowControl? ContinueButton;
    public WindowControl? ContinueText;
    public WindowControl? ShipBuyProblem;
    public WindowControl? BackButton;
    public WindowControl? ShipPrice;
    public bool NoneChosen;
    public int HullPrice;
    public int TradeInValue;

    public NeuroNetDealer()
    {
        Inventory = null;
        Mode = DealerCommodities;
        Quantity = 1;
        TradeInPending = false;
        WelcomeText = null;
        WelcomeLine = null;
        WelcomeHelp = null;
        BuyText = null;
        BuyArrow = null;
        SellText = null;
        SellArrow = null;
        TradeButton = null;
        QuantityPrompt = null;
        QuantitySlider = null;
        QuantityText = null;
        QuantityPrice = null;
        QuantityTotal = null;
        QuantityTotalText = null;
        QuantityEdit = null;
        TransferQuantity = null;
        MessageText = null;
        PlusMinus = null;
        ContinueButton = null;
        ContinueText = null;
        ShipBuyProblem = null;
        BackButton = null;
        ShipPrice = null;
        NoneChosen = true;
        HullPrice = 0;
        TradeInValue = 0;
        IsDealer = true;
        Reputation = GetBaseFeeling();
        if (GameMode.IsSinglePlayer())
            Player.RequestRankLevel();
        else
            ClientMain.Server!.RequestPlayerStats(Player.ClientId);
    }

    public void ShowMessage(uint ids, int value)
    {
        MessageText!.Show();
        BuyText!.Hide();
        BuyArrow!.Hide();
        SellText!.Hide();
        SellArrow!.Hide();
        TradeButton!.Hide();
        QuantityPrompt!.Hide();
        QuantitySlider!.Hide();
        QuantityText!.Hide();
        QuantityPrice!.Hide();
        QuantityTotal!.Hide();
        TransferPrice!.Hide();
        QuantityTotalText!.Hide();
        QuantityEdit!.Hide();
        PlusMinus!.Hide();
        if (value == 0)
            MessageText.ReplaceTextIds(ids);
        else
        {
            string pattern = "";
            ResourceStrings.Load(ids, ref pattern, NeuroNet.BufferSize);
            string text = ResourceFormat.FormatWide(pattern, value);
            MessageText.ReplaceText(text);
        }
    }

    public override void Update()
    {
        if (Inventory != null)
        {
            Visible = Inventory.Visible;
            if (Inventory.FactsPane == null)
            {
                Inventory.FactsPane = FactsPane;
                Inventory.StatisticNamesPane = StatisticNamesPane;
                Inventory.StatisticValuesPane = StatisticValuesPane;
            }
        }
        UpdateOwn();
        if (!Active)
            return;

        switch (Mode)
        {
            case DealerCommodities:
            case DealerEquipment:
                ListGoods();
                break;
            case DealerShips:
            {
                FillList(Items.Equipment, false);
                EquipmentItem? item = GetSelectedItem();
                if (item != null)
                    ShowInformation(item.GetArchetypeId(), 0);
                break;
            }
        }
        MessageText!.Hide();

        bool dealerGoodChosen = SelectedRow != -1;
        bool playerItemChosen = Inventory!.GetSelectedItem() != null;
        bool anyChosen = dealerGoodChosen || playerItemChosen;
        if (TradeInPending)
        {
            anyChosen = false;
            playerItemChosen = false;
        }
        WelcomeText!.SetShown(!anyChosen);
        WelcomeLine!.SetShown(!anyChosen);
        WelcomeHelp!.SetShown(!anyChosen);
        BuyText!.SetShown(dealerGoodChosen);
        BuyArrow!.SetShown(dealerGoodChosen);
        SellText!.SetShown(playerItemChosen);
        SellArrow!.SetShown(playerItemChosen);
        TradeButton!.SetShown(anyChosen);
        TransferRow[0]!.SetShown(anyChosen);
        TransferRow[1]!.SetShown(anyChosen);
        TransferRow[2]!.SetShown(anyChosen);
        TransferRow[3]!.SetShown(anyChosen);
        TransferQuantity!.SetShown(anyChosen);
        TransferRow[4]!.SetShown(playerItemChosen);
        TransferRow[5]!.SetShown(anyChosen);
        if (Mode != DealerCommodities)
            TransferRow[6]!.Hide();
        else
        {
            TransferRow[6]!.SetShown(anyChosen);
            ((WireButtonControl)TradeButton).InterfaceSoundId =
                dealerGoodChosen ? InterfaceSound.BuyCommodity : InterfaceSound.SelectItem;
        }
        QuantityPrompt!.SetShown(anyChosen);
        QuantitySlider!.SetShown(anyChosen);
        QuantityText!.SetShown(anyChosen);
        QuantityPrice!.SetShown(anyChosen);
        QuantityTotal!.SetShown(anyChosen);
        TransferPrice!.SetShown(anyChosen);
        QuantityTotalText!.SetShown(anyChosen);
        QuantityEdit!.SetShown(anyChosen);
        PlusMinus!.SetShown(anyChosen);
        if (Mode == DealerShips)
            TradeButton.SetToolTip(0x32D);
        else if (dealerGoodChosen)
            TradeButton.SetToolTip(0x32E);
        else
            TradeButton.SetToolTip(0x32F);
        PlusMinus.ReplaceTextIds(dealerGoodChosen ? 0x482u : 0x481u);

        if (NoneChosen != !anyChosen)
        {
            NoneChosen = !anyChosen;
            Quantity = 1;
            EquipmentItem? item = Inventory.GetSelectedItem();
            if (item != null)
                Quantity = item.Count;
            QuantitySlider.SetScrollPosition(Quantity);
            ScratchText = $"{Quantity}";
            QuantityEdit.ReplaceText(ScratchText);
        }

        int buyableCount = 0;
        if (anyChosen)
        {
            string formatted = ScratchText;
            FormatNumber(ref formatted, ChosenPrice, -1);
            ScratchText = formatted;
            TransferPrice.ReplaceText(ScratchText);
            if (Quantity == 0)
            {
                Quantity = 1;
                ScratchText = "1";
                QuantityEdit.ReplaceText(ScratchText);
            }
            if (SelectedRow != -1)
            {
                float requiredLevel = 0.0f;
                buyableCount = ChosenCount;
                int reason = (int)BuyLimit.BuyAllowed;
                if (Mode != DealerShips)
                {
                    uint good = GetChosenGood();
                    buyableCount = GetBuyCount(good, ref reason);
                    if ((reason == (int)BuyLimit.BuyAllowed || reason == (int)BuyLimit.BuyNoMoney) && LocationController.Instance.CurrentBase > 0)
                    {
                        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
                        if (market != null)
                        {
                            requiredLevel = market.GetRequiredLevel(good);
                            int level = (int)Player.GetRankLevel();
                            float requiredReputation = market.GetRequiredReputation(good);
                            if (GameMode.IsSinglePlayer() && level >= 0 && level < 999 && level < requiredLevel)
                            {
                                reason = (int)BuyLimit.BuyLowRank;
                                buyableCount = 0;
                            }
                            else if (Reputation < requiredReputation)
                            {
                                reason = (int)BuyLimit.BuyLowReputation;
                                buyableCount = 0;
                            }
                            if (Inventory.ShownCategory == CategoryWeapons || Inventory.ShownCategory == CategoryEquipment)
                            {
                                if (Inventory.Items.ShipView!.FindFreeHardpoint(good, true) == null)
                                {
                                    reason = (int)BuyLimit.BuyNoHardpoint;
                                    buyableCount = 0;
                                }
                                else if (buyableCount > 0 && Inventory.Items.ShipView.FindFreeHardpoint(good, false) == null)
                                {
                                    reason = (int)BuyLimit.BuyNoFreeHardpoint;
                                    buyableCount = 0;
                                }
                            }
                        }
                    }
                }
                else
                {
                    EquipmentItem? item = GetSelectedItem();
                    if (item != null && Inventory != null)
                    {
                        if (item.GetArchetypeId() != 0)
                        {
                            float volume = GetArchetypeVolume(item.GetArchetypeId());
                            if (volume > 0.0f)
                            {
                                float capacity = 0, used = 0;
                                Inventory.Items.GetCargo(ref capacity, ref used);
                                int room = FloatToInt((capacity - used) / volume);
                                if (buyableCount >= room)
                                    buyableCount = room;
                                if (buyableCount == 0)
                                    reason = (int)BuyLimit.BuyHoldFull;
                            }
                        }
                        uint archetypeId = item.GetArchetypeId();
                        if (archetypeId == RepairItems.NanobotsId || archetypeId == RepairItems.BatteriesId)
                        {
                            Archetype.Ship? ship = Archetype.GetShip(Inventory.Items.ShipArchetypeId);
                            if (ship != null)
                            {
                                if (archetypeId == RepairItems.NanobotsId)
                                {
                                    buyableCount = LimitToShip(buyableCount, ship.NanobotLimit, Inventory.Items.Equipment, RepairItems.NanobotsId);
                                    if (buyableCount <= 0)
                                    {
                                        buyableCount = 0;
                                        reason = (int)BuyLimit.BuyNanobotLimit;
                                    }
                                }
                                else
                                {
                                    buyableCount = LimitToShip(buyableCount, ship.ShieldBatteryLimit, Inventory.Items.Equipment,
                                        RepairItems.BatteriesId);
                                    if (buyableCount <= 0)
                                    {
                                        buyableCount = 0;
                                        reason = (int)BuyLimit.BuyBatteryLimit;
                                    }
                                }
                            }
                        }
                    }
                }

                if (buyableCount == 0)
                {
                    switch (reason)
                    {
                        case (int)BuyLimit.BuyHoldFull:
                            ShowMessage(0x490, 0);
                            break;
                        case (int)BuyLimit.BuyNoRoom:
                            ShowMessage(0x47E, 0);
                            break;
                        case (int)BuyLimit.BuyNoMoney:
                            ShowMessage(0x47F, 0);
                            break;
                        case (int)BuyLimit.BuyNoShip:
                            ShowMessage(0x480, 0);
                            break;
                        case (int)BuyLimit.BuyLowReputation:
                            ShowMessage(0x61C, 0);
                            break;
                        case (int)BuyLimit.BuyLowRank:
                            ShowMessage(0x61B, FloatToInt(requiredLevel));
                            break;
                        case (int)BuyLimit.BuyNoHardpoint:
                            ShowMessage(0x637, 0);
                            break;
                        case (int)BuyLimit.BuyNoFreeHardpoint:
                            ShowMessage(0x63F, 0);
                            break;
                        case (int)BuyLimit.BuyNanobotLimit:
                            ShowMessage(0x3A4, 0);
                            break;
                        case (int)BuyLimit.BuyBatteryLimit:
                            ShowMessage(0x3A5, 0);
                            break;
                        case (int)BuyLimit.BuyAmmoLimit:
                            ShowMessage(0x3CF, 0);
                            break;
                    }
                }
                else
                {
                    QuantitySlider.SetScrollRange(1, buyableCount);
                    if (Quantity > buyableCount)
                    {
                        Quantity = buyableCount;
                        QuantitySlider.SetScrollPosition(buyableCount);
                        ScratchText = $"{Quantity}";
                        QuantityEdit.ReplaceText(ScratchText);
                    }
                }
                ScratchText = $"{buyableCount}";
                TransferQuantity.ReplaceText(ScratchText);
                if (buyableCount > 1)
                {
                    QuantityEdit.StartEditing(8);
                    QuantityPrompt.Show();
                }
                else
                {
                    QuantityEdit.StopEditing();
                    QuantityPrompt.Hide();
                }
                Archetype.Equipment? archetype = Archetype.GetEquipment(ChosenArchetypeId);
                if (archetype != null && archetype.GetClassType() == Archetype.ClassType.Engine && Mode == DealerShips)
                    ShowMessage(0x52D, 0);
            }
            else
            {
                QuantitySlider.SetScrollRange(1, ChosenCount);
                if ((Mode == DealerCommodities || Mode == DealerEquipment) && Inventory != null)
                {
                    EquipmentItem? item = Inventory.GetSelectedItem();
                    if (item != null && item.GetTemporary())
                        ShowMessage(0x575, 0);
                }
                Archetype.Equipment? archetype = Archetype.GetEquipment(ChosenArchetypeId);
                if (archetype != null && archetype.GetClassType() == Archetype.ClassType.Engine)
                    ShowMessage(Mode != DealerShips ? 0x52Cu : 0x52Du, 0);
                ScratchText = $"{ChosenCount}";
                TransferQuantity.ReplaceText(ScratchText);
                if (ChosenCount > 1)
                    QuantityEdit.StartEditing(8);
                else
                    QuantityEdit.StopEditing();
            }
            string total = ScratchText;
            FormatNumber(ref total, Quantity * ChosenPrice, -1);
            ScratchText = total;
            QuantityTotalText.ReplaceText(ScratchText);
        }

        if (Mode == DealerShips)
        {
            if (SelectedRow == -1 && Inventory.SelectedRow == -1)
                WelcomeHelp.Show();
            else
                WelcomeHelp.Hide();
            int leftItemsValue = InventoryItems.GetItemsValue(Items.Equipment, Items.OwnerMark,
                Inventory.OpeningEquipment);
            int takenItemsValue = InventoryItems.GetItemsValue(Inventory.Items.Equipment,
                Inventory.Items.OwnerMark, Inventory.OpeningEquipment);
            int cost = HullPrice - leftItemsValue + takenItemsValue;
            if (cost < 0)
                cost = 0;
            string costText = ScratchText;
            FormatNumber(ref costText, cost, 0x3C9);
            ScratchText = costText;
            if (ShipPrice != null)
                ShipPrice.ReplaceText(ScratchText);
            int price = HullPrice - TradeInValue - leftItemsValue + takenItemsValue;
            if (ShipBuyProblem != null && price > Player.GetCash())
            {
                ContinueButton!.Hide();
                ContinueText!.Hide();
                price -= Player.GetCash();
                FormatNumber(ref ScratchText, price, -1);
                string pattern = "";
                ResourceStrings.Load(0x630, ref pattern, NeuroNet.BufferSize);
                string text = ResourceFormat.FormatWide(pattern, ScratchText);
                ShipBuyProblem.ReplaceText(text);
            }
            else
            {
                ContinueButton!.Show();
                ContinueText!.Show();
                ShipBuyProblem?.ReplaceTextIds(0);
            }
        }

        if (Inventory.Traded)
        {
            TradeButton.Hide();
            BuyText.Hide();
            BuyArrow.Hide();
            SellText.Hide();
            SellArrow.Hide();
        }
        if (Inventory.BoughtCargo || Inventory.BoughtMountable)
            MessageText.ReplaceTextIds(0);
        if (Inventory.BoughtCargoListed)
        {
            Inventory.BoughtCargoListed = false;
            if (SelectedRow != -1 && Mode != DealerShips)
            {
                uint good = GetChosenGood();
                if (buyableCount == 0 && good == Inventory.LastBoughtGoodId)
                {
                    Deselect();
                    MessageText.ReplaceTextIds(0);
                }
            }
        }
    }

    public override void CreateControls()
    {
        string name;
        string dealerKind;
        float priceOffsetX = 0.025f;
        float originX = 0.836f;
        float transferX = 0.435f;
        float transferY = -0.04f;
        if (Mode == DealerCommodities)
            priceOffsetX = 0.0f;

        CreateText("PlayerTitle", "PageHeader", new Vector(originX + 0.219f, -0.039f, 0.0f), null, 0.394f, 0.03f, 0x2143, 1, 0, false);
        for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
        {
            int row = rowIndex + 1;
            float rowOffset = rowIndex * -0.068f;
            name = $"ItemButton{row}";
            CreateButton(name, "ui_item_select", new Vector(originX + 0.067f, rowOffset - 0.131f, 0.0f), new Vector(0.035f, 0.0335f, 0.0f),
                false, 0, 0, 0);
            name = $"ItemView0{row}";
            CreateButton(name, "ui_item_select", new Vector(originX + 0.248f, rowOffset - 0.131f, 0.0f), new Vector(0.138f, 0.034f, 0.0f),
                false, 0, 0, 0);
            name = $"ItemMesh{row}";
            CreateStatic(name, "equipment\\models\\weapons\\li_rad_launcher.cmp", new Vector(originX + 0.067f, rowOffset - 0.131f, 0.0f),
                null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, 0x50);
            name = $"ItemName0{row}";
            CreateText(name, "ItemName", new Vector(originX + 0.256f, rowOffset - 0.118f, 0.0f), null, 0.27f, 0.04f, 0, 0, 0,
                false);
            name = $"ItemQuantity0{row}";
            CreateText(name, "ItemName", new Vector(originX + 0.174f, rowOffset - 0.148f, 0.0f), null, 0.1f, 0.04f, 0, 0, 0xBCF,
                false);
            name = $"ItemPrice0{row}";
            CreateText(name, "ItemName", new Vector(priceOffsetX + (originX + 0.293f), rowOffset - 0.152f, 0.0f), null, 0.12f, 0.04f, 0xBD4, 2, 0xBD4, false);
            if (Mode == DealerCommodities)
            {
                name = $"ItemGoodDeal0{row}";
                CreateStatic(name, "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
                    new Vector(originX + 0.365f, rowOffset - 0.148f, 0.0001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
                    true, false, false, 0);
            }
        }

        CreateRichText("InfoCard_Info", 1.09f, 0.255f, new Vector(0.09f, -0.537f, 0.0f), true);
        FactsPane = CreateRichText("InfoCard_Facts", 0.5f, 0.265f, new Vector(0.09f, -0.537f, 0.0f), true);
        FactsPane!.Hide();
        StatisticNamesPane = CreateRichText("InfoCard_Stats", 0.29f, 0.265f, new Vector(0.69f, -0.537f, 0.0f), true);
        StatisticNamesPane!.Hide();
        StatisticValuesPane = CreateRichText("InfoCard_Values", 0.17f, 0.265f, new Vector(0.99f, -0.537f, 0.0f), true);
        StatisticValuesPane!.Hide();
        CreateScroll("Inventory_Scroll", new Vector(originX + 0.3989f, -0.099f, 0.0f), 0.019f, 0.335f, 0, RowsPerPage, RowsPerPage, false);
        CloseButton = CreateButtonControl("Inventory_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(1.251f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false,
            (int)ResourceStrings.IdsClose, 0, 0);

        TextControl? welcome = CreateText("WelcomeText", "SubHeader", new Vector(0.645f, -0.05f, 0.0f), null, 0.37f, 0.06f,
            0, 1, 0, false);
        WelcomeText = welcome;
        welcome!.Block!.SetWrap(true);
        float lineY = -0.143f;
        float helpY = -0.2f;
        if (Mode == DealerShips)
        {
            helpY = -0.131f;
            lineY = -0.072f;
        }
        WelcomeLine = CreateStatic("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
            new Vector(0.643f, lineY, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);

        int helpIds = 0;
        dealerKind = "";
        switch (Mode)
        {
            case DealerCommodities:
                if (ResourceStrings.Load(0x48B, ref dealerKind, 64) == 0)
                    dealerKind = "";
                helpIds = 0x478;
                break;
            case DealerShips:
                if (ResourceStrings.Load(0x486, ref dealerKind, 64) == 0)
                    dealerKind = "";
                helpIds = Player.GetShipArchetype() != 0 ? 0x489 : 0x499;
                break;
            case DealerEquipment:
                if (ResourceStrings.Load(0x48C, ref dealerKind, 64) == 0)
                    dealerKind = "";
                helpIds = 0x47D;
                break;
        }
        TextControl? helpText = CreateText("WelcomeHelp", "Normal", new Vector(0.657f, helpY, 0.0f), null, 0.35f, 0.06f,
            helpIds, 0, 0, false);
        WelcomeHelp = helpText;
        helpText!.Block!.SetWrap(true);
        uint baseName = LocationController.Instance.GetBaseName();
        if (baseName != 0)
        {
            if (Mode != DealerShips)
            {
                string baseNameText = "";
                string pattern = "";
                if (ResourceStrings.Load(baseName, ref baseNameText, 64) == 0)
                    baseNameText = "";
                ResourceStrings.Load(0x477, ref pattern, 63);
                string text = ResourceFormat.FormatWide(pattern, baseNameText, dealerKind);
                text = text.ToUpperInvariant();
                WelcomeText!.ReplaceText(text);
            }
            else
                WelcomeText!.ReplaceText(dealerKind);
        }

        BuyText = CreateText("BuyText", "ButtonText", new Vector(0.683f, -0.081f, 0.0f), null, 0.164f, 0.06f, 0xBC8, 1,
            0, false);
        BuyArrow = CreateStatic("BuyArrow", "Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db", new Vector(0.563f, -0.074f, 0.0f),
            null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        SellText = CreateText("SellText", "ButtonText", new Vector(0.601f, -0.081f, 0.0f), null, 0.164f, 0.06f, 0xBC9,
            1, 0, false);
        SellArrow = CreateStatic("SellArrow", "Interface\\NeuroNet\\Inventory\\INV_sellarrow.3db",
            new Vector(0.726f, -0.073f, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        TradeButton = CreateButton("BuySellTradeButton", "ui_item_select", new Vector(0.645f, -0.073f, 0.0f),
            new Vector(0.134f, 0.026f, 0.0f), false, 0xBC8, 0, 0);

        TransferRow[0] = CreateWireStatic("TransferItemButton", new Vector(transferX + 0.067f, transferY - 0.131f, 0.0f),
            new Vector(0.035f, 0.0335f, 0.0f), false, 0, 0);
        TransferRow[1] = CreateWireStatic("TransferItemView", new Vector(0.683f, transferY - 0.131f, 0.0f),
            new Vector(0.138f, 0.034f, 0.0f), false, 0, 0);
        TransferRow[2] = CreateStatic("TransferItemMesh", "equipment\\models\\weapons\\li_rad_launcher.cmp",
            new Vector(transferX + 0.067f, transferY - 0.131f, 0.0f), null, new Vector(0.036f, 0.041f, 0.0f), false, false, false,
            true, true, true, 0x50);
        TransferRow[3] = CreateText("TransferItemName", "ItemName", new Vector(transferX + 0.256f, transferY - 0.118f, 0.0f),
            null, 0.27f, 0.04f, 0, 0, 0, false);
        TransferQuantity = CreateText("TransferItemQuantity", "ItemName",
            new Vector(transferX + 0.174f, transferY - 0.148f, 0.0f), null, 0.1f, 0.04f, 0, 0, 0xBCF, false);
        TransferRow[4] = CreateCargobar("TransferItemDamage", "", new Vector(transferX + 0.067f, transferY - 0.158f, 0.001f),
            null, new Vector(0.03f, 0.003f, 0.0f), 0x43C, InterfaceColors.Green);
        ((CargoBarControl)TransferRow[4]!).Frame = false;
        TransferRow[5] = CreateText("TransferItemPrice", "ItemName",
            new Vector(priceOffsetX + (transferX + 0.293f), transferY - 0.152f, 0.0f), null, 0.12f, 0.04f, 0xBD4, 2, 0xBD4,
            false);
        TransferRow[6] = CreateStatic("TransferItemGoodDeal", "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
            new Vector(transferX + 0.365f, transferY - 0.148f, 0.001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
            true, false, false, 0);
        TransferRow[6]!.PickOrder = 100;

        float promptY = -0.26f;
        float totalY = -0.461f;
        float textY = -0.359f;
        float sliderY = -0.28f;
        float priceY = -0.41f;
        if (Mode == DealerShips)
        {
            totalY = -0.424f;
            promptY = -0.247f;
            textY = -0.337f;
            sliderY = -0.263f;
            priceY = -0.382f;
        }
        QuantityPrompt = CreateText("QuantityPrompt", "Normal", new Vector(0.648f, promptY, 0.0f), null, 0.384f, 0.06f,
            0x479, 1, 0, false);
        UIScroll? slider = CreateScroll("QuantitySlider", new Vector(0.494f, sliderY, 0.0f), 0.314f, 0.019f, 0, RowsPerPage, 1, true);
        QuantitySlider = slider;
        slider!.Discrete = true;
        slider.Page = 1.0f;
        QuantityText = CreateText("QuantityText", "Normal", new Vector(0.706f, textY, 0.0f), null, 0.384f, 0.06f, 0x47A, 0, 0, false);
        QuantityPrice = CreateText("QuantityPrice", "Normal", new Vector(0.706f, priceY, 0.0f), null, 0.384f, 0.06f, 0x47B, 0, 0, false);
        QuantityTotal = CreateText("QuantityTotal", "Normal", new Vector(0.706f, totalY, 0.0f), null, 0.384f, 0.06f, 0x47C, 0, 0, false);
        TransferPrice = CreateText("TransferPriceText", "Normal", new Vector(0.864f, priceY, 0.0f), null, 0.384f, 0.06f,
            0, 0, 0, false);
        QuantityTotalText = CreateText("QuantityTotalText", "Normal", new Vector(0.864f, totalY, 0.0f), null, 0.384f, 0.06f,
            0, 0, 0, false);
        TextControl? error = CreateText("ErrorHelp", "Normal", new Vector(0.645f, -0.072f, 0.0f), null, 0.352f, 0.06f, 0, 0, 0, false);
        MessageText = error;
        error!.Block!.SetWrap(true);
        Rgba white = new(0xFF, 0xFF, 0xFF, 0xFF);
        MessageText!.SetCustomColor(white, true);
        PlusMinus = CreateText("PlusMinus", "Normal", new Vector(0.677f, totalY, 0.0f), null, 0.05f, 0.06f, 0x481, 0,
            0, false);
        QuantityEdit = CreateEdit("QuantityEdit", "Normal", new Vector(0.864f, textY, 0.0f), null, 0.384f, 0.06f, 0, 0,
            0);
        QuantityEdit!.StartEditing(8);
        QuantityEdit.SetDigitsOnly();

        ContinueButton = null;
        ContinueText = null;
        ShipBuyProblem = null;
        BackButton = null;
        if (Mode == DealerShips)
        {
            TradeInPending = true;
            ContinueButton = CreateButton("ContinueButton", "ui_item_select", new Vector(0.645f, -0.473f, 0.0f),
                new Vector(0.134f, 0.026f, 0.0f), false, 0x32C, 0, 0);
            ContinueText = CreateText("ContinueText", "ButtonText", new Vector(0.643f, -0.4816f, 0.0f), null, 0.265f, 0.06f,
                0x48E, 1, 0, false);
            if (Player.GetShipArchetype() != 0)
            {
                BackButton = CreateButtonControl("BackToShipDealer", "Interface\\neuronet\\inventory\\INV_goback.3db",
                    null, "ui_select_item", null, new Vector(1.21f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
                    false, false, 0x39F, 0, 0);
                ShipPrice = CreateText("ShipDealerShipPrice", "SubHeader", new Vector(1.051f, -0.072f, 0.0f), null, 0.403f,
                    0.03f, 0x3C9, 1, 0, false);
                TextControl? problem = CreateText("ShipBuyProblem", "SubHeader", new Vector(0.474f, -0.431f, 0.0f), null,
                    0.36f, 0.06f, 0, 0, 0, true);
                ShipBuyProblem = problem;
                problem!.Block!.SetWrap(true);
                ShipBuyProblem!.SetCustomColor(white, true);
            }
        }
    }

    public void ResetTradeIn()
    {
        TradeInPending = false;
        if (Inventory == null)
            return;

        ContinueText!.ReplaceTextIds(0x461);
        ContinueButton!.SetToolTip(0x330);
        BuyText!.ReplaceTextIds(0x48A);
        SellText!.ReplaceTextIds(0x48A);
        TradeInValue = InventoryItems.GetShipValue(Inventory.Items.ShipArchetypeId);
        Inventory.Items.ShipArchetypeId = Items.ShipArchetypeId;
        Inventory.Items.SetShip(Items.Equipment, true);
        Inventory.Items.ShipView!.ListHardpoints();
        Inventory.TransferEquipment();
    }

    public void UpdateFreeHardpoint()
    {
        Inventory!.FreeHardpoint.Clear();
        uint good = GetChosenGood();
        if (good != 0 && (ShownCategory == CategoryWeapons || ShownCategory == CategoryEquipment))
        {
            string? hardpoint = Inventory.Items.ShipView!.FindFreeHardpoint(good, false);
            if (hardpoint != null)
                Inventory.FreeHardpoint = (CacheString)hardpoint;
        }
    }

    public void ChooseRow(int row)
    {
        SelectRow(row);
        Quantity = 1;
        QuantitySlider!.SetScrollPosition(1);
        ScratchText = $"{Quantity}";
        QuantityEdit!.ReplaceText(ScratchText);
        EquipmentItem? item = GetSelectedItem();
        Items.Show(item);
        if (Inventory != null && Mode == DealerCommodities && Inventory.ShownCategory != CategoryCommodities)
            Inventory.SelectCategory(CategoryCommodities, false);
        if (Inventory != null)
        {
            UpdateFreeHardpoint();
            Inventory.Deselect();
        }
    }

    public override void OnEditChanged(string? text)
    {
        if (text == null)
        {
            QuantitySlider!.SetScrollPosition(1);
            return;
        }
        int typedCount = 1;
        ScanInteger(text, ref typedCount);
        if (typedCount >= 1 && typedCount <= ChosenCount)
            Quantity = typedCount;
        else if (typedCount < 1)
            Quantity = 1;
        else
            Quantity = ChosenCount;
        ScratchText = $"{Quantity}";
        if (!string.Equals(text, ScratchText, StringComparison.OrdinalIgnoreCase))
            QuantityEdit!.ReplaceText(ScratchText);
        QuantitySlider!.SetScrollPosition(Quantity);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
                return base.HandleMessage(message, sender, value);

            case ControlNotification.ScrollChanged:
                if (sender == ScrollBar)
                {
                    FirstShownRow = (uint)value;
                    return false;
                }
                if (sender != QuantitySlider)
                    return false;
                Quantity = value;
                if (Quantity < 0)
                    Quantity = 0;
                ScratchText = $"{Quantity}";
                QuantityEdit!.ReplaceText(ScratchText);
                return false;

            case ControlNotification.StaticClicked:
            case ControlNotification.Clicked:
            {
                WindowControl? control = sender;
                if (control == CloseButton)
                {
                    NeuroNet.CloseWindow();
                    return true;
                }
                if (control == BackButton)
                {
                    NeuroNet.CloseWindow();
                    NavBar.SelectEntryOfKind(HotspotBehavior.StartShipDealer);
                    return true;
                }
                if (control == ContinueButton && Inventory != null)
                {
                    if (Player.GetShipArchetype() == 0)
                    {
                        NeuroNet.CloseWindow();
                        return true;
                    }
                    if (!TradeInPending)
                        BuyShip();
                    return true;
                }
                if (control == TradeButton)
                {
                    if (Mode == DealerShips)
                    {
                        if (SelectedRow != -1)
                            Inventory!.TakeDealerItem();
                        else
                        {
                            EquipmentItem? item = Inventory!.GetSelectedItem();
                            if (item != null && Inventory.Dealer != null && Inventory.Dealer.Quantity != 0)
                            {
                                NeuroNetDealer dealer = Inventory.Dealer;
                                int count = dealer.Quantity;
                                item.SetEquipped(false);
                                if (dealer.Items.Add(item, count, true))
                                    Inventory.Items.Remove(item, count);
                                Inventory.Deselect();
                                Inventory.SelectedItem = null;
                                dealer.SelectedItem = null;
                            }
                        }
                    }
                    else if (SelectedRow != -1)
                    {
                        Inventory!.Buy((uint)Quantity);
                        Inventory.FreeHardpoint.Clear();
                    }
                    else
                        Inventory!.Sell((uint)Quantity);
                    Quantity = 1;
                    QuantitySlider!.SetScrollPosition(1);
                    ScratchText = $"{Quantity}";
                    QuantityEdit!.ReplaceText(ScratchText);
                    return true;
                }

                for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
                {
                    if (control == RowButtons[rowIndex] || control == RowViews[rowIndex] || control == RowDeals[rowIndex])
                    {
                        ChooseRow(rowIndex);
                        ShowShip = false;
                        if (Inventory != null)
                            Inventory.Deselect();
                    }
                }
                int category = -1;
                if (control == Tabs[1])
                    category = CategoryInternal;
                else if (control == Tabs[0])
                    category = CategoryWeapons;
                else if (control == Tabs[2])
                    category = CategoryEquipment;
                else if (control == Tabs[3])
                    category = CategoryCommodities;
                else if (control == Tabs[4])
                    category = CategoryAmmo;
                else if (control == Items.InformationButton)
                {
                    ChooseRow(-1);
                    ShowShip = true;
                }
                if (category != -1)
                {
                    SelectCategory(category, true);
                    if (Inventory != null)
                        Inventory.SelectCategory(ShownCategory, true);
                }
                return false;
            }
        }
        return false;
    }

    public void ListGoods()
    {
        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        int category = GoodInfo.Commodity;
        if (Mode == DealerCommodities)
            ShownCategory = CategoryCommodities;
        else if (Mode == DealerEquipment)
            category = GoodInfo.Equipment;

        uint rowCount = 0;
        LocationMarketGood? firstListed = null;
        List<LocationMarketGood> goods = [];
        market!.FindGoods(goods, category);
        if (Mode == DealerEquipment)
            SortEquipment(goods);
        else
            SortCommodities(goods);
        foreach (LocationMarketGood? good in goods)
        {
            if (good!.Count <= 0)
                continue;
            int rowCategory = CategoryCommodities;
            uint archetypeId = GoodList.GetArchetypeId(good.Entry.GoodId);
            if (Mode == DealerEquipment)
                rowCategory = GetCategory(archetypeId);
            else if (LocationController.Instance.CurrentBase != 0)
            {
                LocationMarket? baseMarket = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
                if (baseMarket != null && baseMarket.GetPrice(GoodList.GetGoodId(archetypeId)) == 0.0f)
                    rowCategory = CategoryNotTraded;
            }
            bool added = AddRow(ref rowCount, archetypeId, rowCategory, good.Count, GetPriceWithAmmo(good.Entry.GoodId), 0, false,
                false, false, (byte)(good.Buyable ? 1 : 0), 0, false);
            if (firstListed == null && added)
                firstListed = good;
        }
        if (firstListed != null)
            ShowInformation(GoodList.GetArchetypeId(firstListed.Entry.GoodId), 0);
        UpdateRows(rowCount);
        if (rowCount != ListedRowCount)
        {
            if (ScrollBar != null)
                ScrollBar.SetScrollRange(0, (int)(rowCount - 1));
            if (FirstShownRow != 0 && FirstShownRow + RowsPerPage > rowCount)
            {
                FirstShownRow = rowCount > (uint)RowsPerPage ? rowCount - RowsPerPage : 0;
                if (ScrollBar != null)
                    ScrollBar.SetScrollPosition((int)FirstShownRow);
            }
            ListedRowCount = rowCount;
            ListGoods();
        }
        if ((uint)SelectedRow >= rowCount)
            SelectedRow = -1;
        if (Mode == DealerEquipment)
        {
            uint good = GetChosenGood();
            if (good != 0 && Inventory != null)
                Inventory.Items.ShipView!.Deselect();
        }
    }

    public bool CanBuy(uint good)
    {
        if (Mode != DealerEquipment)
            return true;

        LocationMarket? market = null;
        if (LocationController.Instance.CurrentBase > 0)
            market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        if (market == null)
            return false;
        float requiredLevel = market.GetRequiredLevel(good);
        int level = (int)Player.GetRankLevel();
        if (market.GetRequiredReputation(good) > Reputation)
            return false;
        if (level >= 0 && level < 999 && level < requiredLevel && GameMode.IsSinglePlayer())
            return false;
        if (Inventory!.ShownCategory == CategoryWeapons || Inventory.ShownCategory == CategoryEquipment)
        {
            if (Inventory.Items.ShipView!.FindFreeHardpoint(good, true) == null)
                return false;
        }
        if (Inventory.ShownCategory == CategoryAmmo)
            return HasLauncherFor(Inventory.Items.Equipment, GoodList.GetArchetypeId(good));
        return true;
    }

    public void SortCommodities(List<LocationMarketGood> goods)
    {
        List<(LocationMarketGood Good, string Name)> named = [];
        foreach (LocationMarketGood? good in goods)
        {
            good!.Buyable = CanBuy(good.Entry.GoodId);
            string name = "";
            Archetype.Equipment? archetype = Archetype.GetEquipment(GoodList.GetArchetypeId(good.Entry.GoodId));
            if (archetype != null)
                ResourceStrings.Load(archetype.IdsName, ref name, 64);
            named.Add((good, name));
        }
        goods.Clear();
        foreach ((LocationMarketGood good, string _) in named.OrderByDescending(entry => entry.Good.Buyable)
            .ThenBy(entry => entry.Name, AsciiLowerCaseComparer.Instance))
            goods.Add(good!);
    }

    public void SortEquipment(List<LocationMarketGood> goods)
    {
        List<SortedEquipment> sorted = [];
        foreach (LocationMarketGood? good in goods)
        {
            SortedEquipment entry = new();
            entry.Good = good;
            entry.EquipmentClass = 0;
            entry.SortedLast = false;
            entry.Price = (float)GetPriceWithAmmo(good!.Entry.GoodId);
            good.Buyable = CanBuy(good.Entry.GoodId);
            Archetype.Equipment? archetype = Archetype.GetEquipment(GoodList.GetArchetypeId(good.Entry.GoodId));
            if (archetype != null)
            {
                entry.EquipmentClass = (int)archetype.GetClassType();
                if (entry.EquipmentClass == (int)Archetype.ClassType.Gun)
                {
                    Archetype.Gun gun = (Archetype.Gun)archetype;
                    if (gun.AutoTurret)
                        entry.SortedLast = true;
                    else if (!gun.ProjectileArchetype.IsEmpty())
                    {
                        Archetype.Equipment? ammo = Archetype.GetEquipmentByName(gun.ProjectileArchetype);
                        if (ammo != null && ammo.GetClassType() == Archetype.ClassType.Munition &&
                            ((Archetype.Munition)ammo).Seeker != Archetype.Munition.SeekerType.None)
                            entry.SortedLast = true;
                    }
                }
                else if (entry.EquipmentClass == (int)Archetype.ClassType.Munition)
                {
                    HardpointType hardpointType = ((Archetype.Munition)archetype).HardpointType;
                    if (hardpointType == HardpointType.Torpedo || hardpointType == HardpointType.TorpedoSpecial2)
                        entry.SortedLast = true;
                }
            }
            sorted.Add(entry);
        }
        goods.Clear();
        foreach (SortedEquipment entry in sorted.OrderByDescending(entry => entry.Good!.Buyable).ThenBy(entry => entry.EquipmentClass)
            .ThenBy(entry => entry.SortedLast).ThenBy(entry => entry.Price))
            goods.Add(entry.Good!);
    }

    public uint GetChosenGood()
    {
        if (SelectedRow == -1 || (Mode != DealerCommodities && Mode != DealerEquipment) || LocationController.Instance.CurrentRoom == 0)
            return 0;

        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        List<LocationMarketGood> goods = [];
        market!.FindGoods(goods, Mode == DealerEquipment ? GoodInfo.Equipment : GoodInfo.Commodity);
        if (Mode == DealerEquipment)
            SortEquipment(goods);
        else
            SortCommodities(goods);
        int row = 0;
        foreach (LocationMarketGood? good in goods)
        {
            if (good!.Count <= 0)
                continue;
            uint archetypeId = GoodList.GetArchetypeId(good.Entry.GoodId);
            if (Mode == DealerEquipment && ShownCategory != GetCategory(archetypeId))
                continue;
            if (Mode == DealerCommodities && LocationController.Instance.CurrentBase != 0 && market.GetPrice(GoodList.GetGoodId(archetypeId)) == 0.0f)
                continue;
            if (row == SelectedRow)
                return good.Entry.GoodId;
            row++;
        }
        return 0;
    }

    public int GetBuyCount(uint good, ref int reason)
    {
        reason = (int)BuyLimit.BuyAllowed;
        if (Player.GetShipArchetype() == 0)
        {
            reason = (int)BuyLimit.BuyNoShip;
            return 0;
        }
        if (good == 0)
            return 0;

        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        LocationMarketGood? stock = market!.FindGood(good);
        if (stock == null || stock.Count <= 0)
            return 0;
        uint price = (uint)GetPriceWithAmmo(stock.Entry.GoodId);
        int buyCount = price != 0 ? (int)((uint)Player.GetCash() / price) : stock.Count;
        if (buyCount <= 0)
        {
            reason = (int)BuyLimit.BuyNoMoney;
            return 0;
        }
        if (Inventory != null)
        {
            if (Inventory.FreeHardpoint.Value.Length == 0)
                UpdateFreeHardpoint();
            if (Inventory.FreeHardpoint.Value.Length != 0)
            {
                int limit = stock.Count > 1 ? 1 : stock.Count;
                return buyCount < limit ? buyCount : limit;
            }
        }

        uint archetypeId = GoodList.GetArchetypeId(stock.Entry.GoodId);
        float volume = archetypeId != 0 ? GetArchetypeVolume(archetypeId) : 0.0f;
        float fit;
        if (volume != 0.0f)
            fit = (Player.GetCargoCapacity() - Player.GetCargoSpaceOccupied()) / volume;
        else
            fit = (float)stock.Count;
        int room = FloatToInt(fit);
        if (buyCount >= room)
            buyCount = room;
        if (buyCount >= stock.Count)
            buyCount = stock.Count;
        if (buyCount < 0)
            buyCount = 0;

        bool shipLimited = archetypeId == RepairItems.NanobotsId || archetypeId == RepairItems.BatteriesId;
        if (Inventory!.ShownCategory == CategoryWeapons || Inventory.ShownCategory == CategoryEquipment || Inventory.ShownCategory == CategoryInternal)
        {
            if (Inventory.ShownCategory != CategoryInternal || !shipLimited)
            {
                if (buyCount > 1)
                    buyCount = 1;
            }
            else
            {
                Archetype.Ship? ship = Archetype.GetShip(Player.GetShipArchetype());
                if (ship != null)
                {
                    if (archetypeId == RepairItems.NanobotsId)
                    {
                        buyCount = LimitToShip(buyCount, ship.NanobotLimit, Inventory.Items.Equipment, RepairItems.NanobotsId);
                        if (buyCount <= 0)
                        {
                            reason = (int)BuyLimit.BuyNanobotLimit;
                            buyCount = 0;
                        }
                    }
                    else
                    {
                        buyCount = LimitToShip(buyCount, ship.ShieldBatteryLimit, Inventory.Items.Equipment, RepairItems.BatteriesId);
                        if (buyCount <= 0)
                        {
                            reason = (int)BuyLimit.BuyBatteryLimit;
                            buyCount = 0;
                        }
                    }
                }
            }
        }
        if (Inventory.ShownCategory == CategoryAmmo && reason == (int)BuyLimit.BuyAllowed)
        {
            int ammoRoom = GameConstants.MaxPlayerAmmo;
            EquipmentItem? held = Inventory.Items.Equipment.FindMatchingCargo(archetypeId, 0, 1.0f);
            if (held != null)
                ammoRoom -= held.Count;
            if (buyCount > ammoRoom)
                buyCount = ammoRoom;
            if (buyCount <= 0)
            {
                reason = (int)BuyLimit.BuyAmmoLimit;
                return 0;
            }
        }
        if (reason == (int)BuyLimit.BuyAllowed && room <= 0)
        {
            reason = (int)BuyLimit.BuyNoRoom;
            return 0;
        }
        return buyCount;
    }

    public void BuyShip()
    {
        int leftItemsValue = InventoryItems.GetItemsValue(Items.Equipment, Items.OwnerMark,
            Inventory!.OpeningEquipment);
        int takenItemsValue = InventoryItems.GetItemsValue(Inventory.Items.Equipment,
            Inventory.Items.OwnerMark, Inventory.OpeningEquipment);
        int cost = HullPrice - TradeInValue - leftItemsValue + takenItemsValue;
        if (Player.GetCash() < cost)
        {
            Messaging.Say(VoiceLine("not_enough_money"));
            return;
        }

        EquipmentItemList equipment = Inventory.Items.Equipment.Clone();
        uint ship = Items.ShipArchetypeId;
        List<CollisionGroupState> groups = [.. Player.GetCollisionGroups()!];
        foreach (ref CollisionGroupState group in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
            group.Health = 1.0f;
        Player.RequestCollisionGroups(groups);
        Items.Reset();
        Inventory.Items.Reset();
        Player.RequestSetCash(Player.GetCash() - cost);
        Player.RequestEquipment(equipment);
        Player.RequestShipArchetype(ship);
        Player.RequestHullStatus(1.0f);
        NavBar.SetRepairDisabled(true);
        WeaponGroups.Instance.Clear();
        KeyMap.SendEvent(UserCommand.InventoryClose, false);
        Messaging.Say(VoiceLine("ship_purchase_complete"));
    }

    public void ShowPackage(uint good)
    {
        if (Mode != DealerShips)
            return;

        Items.ShipArchetypeId = 0;
        ShownCategory = Inventory!.ShownCategory;
        GoodInfo? package = GoodList.FindById(good);
        if (package == null)
            return;
        GoodInfo? hull = GoodList.FindById(package.HullGoodId);
        Items.ShipArchetypeId = hull!.ShipArchetypeId;
        Items.SetShip(package.Loadout, false);
        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        if (market != null)
            HullPrice = FloatToInt(market.GetPrice(hull.GoodId));
    }

    public enum BuyLimit
    {
        BuyAllowed = 0,
        BuyNoRoom = 1,
        BuyNoMoney = 2,
        BuyNoShip = 3,
        BuyHoldFull = 4,
        BuyLowRank = 5,
        BuyLowReputation = 6,
        BuyNoHardpoint = 7,
        BuyNoFreeHardpoint = 8,
        BuyNanobotLimit = 9,
        BuyBatteryLimit = 10,
        BuyAmmoLimit = 11,
    }

    internal static int LimitToShip(int count, int limit, EquipmentItemList equipment, uint archetypeId)
    {
        EquipmentItem? held = equipment.FindMatchingCargo(archetypeId, 0, 1.0f);
        int heldCount = held != null ? held.Count : 0;
        if (count > limit - heldCount && limit >= 0)
            count = limit - heldCount;
        return count;
    }

    public class SortedEquipment
    {
        public LocationMarketGood? Good;
        public int EquipmentClass;
        public bool SortedLast;
        public float Price;
    }
}
