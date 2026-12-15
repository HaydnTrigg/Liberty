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
    public NeuroNetInventory RequiredInventory => Inventory ?? throw new InvalidOperationException("The dealer has no inventory window.");
    public DealerKind Mode;
    public int Quantity;
    public bool TradeInPending;
    public float Reputation;
    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The dealer window has no controls."); set; }
    public bool NoneChosen;
    public int HullPrice;
    public int TradeInValue;

    public NeuroNetDealer()
    {
        Inventory = null;
        Mode = DealerKind.Commodities;
        Quantity = 1;
        TradeInPending = false;
        NoneChosen = true;
        HullPrice = 0;
        TradeInValue = 0;
        IsDealer = true;
        Reputation = GetBaseFeeling();
        if (GameMode.IsSinglePlayer())
            Player.RequestRankLevel();
        else
            ClientMain.Server.RequestPlayerStats(Player.ClientId);
    }

    public void SelectQuantity(int quantity)
    {
        if (quantity > 1)
            Controls.QuantitySlider.SetScrollRange(1, quantity);
        Quantity = quantity;
        Controls.QuantitySlider.SetScrollPosition(quantity);
        ScratchText = $"{Quantity}";
        Controls.QuantityEdit.ReplaceText(ScratchText);
    }

    public void ShowMessage(StringId ids, int value)
    {
        Controls.MessageText.Show();
        Controls.BuyText.Hide();
        Controls.BuyArrow.Hide();
        Controls.SellText.Hide();
        Controls.SellArrow.Hide();
        Controls.TradeButton.Hide();
        Controls.QuantityPrompt.Hide();
        Controls.QuantitySlider.Hide();
        Controls.QuantityText.Hide();
        Controls.QuantityPrice.Hide();
        Controls.QuantityTotal.Hide();
        Controls.TransferPrice.Hide();
        Controls.QuantityTotalText.Hide();
        Controls.QuantityEdit.Hide();
        Controls.PlusMinus.Hide();
        if (value == 0)
            Controls.MessageText.ReplaceTextIds(ids);
        else
        {
            string pattern = "";
            ResourceStrings.Load(ids, ref pattern, NeuroNet.BufferSize);
            string text = ResourceFormat.FormatWide(pattern, value);
            Controls.MessageText.ReplaceText(text);
        }
    }

    public override void Update()
    {
        if (Inventory != null)
        {
            Visible = Inventory.Visible;
            if (Inventory.Panes == null)
                Inventory.Panes = Panes;
        }
        UpdateOwn();
        if (!Active)
            return;

        switch (Mode)
        {
            case DealerKind.Commodities:
            case DealerKind.Equipment:
                ListGoods();
                break;
            case DealerKind.Ships:
            {
                FillList(Items.Equipment, false);
                EquipmentItem? item = GetSelectedItem();
                if (item != null)
                    ShowInformation(item.GetArchetypeId(), StringId.None);
                break;
            }
        }
        Controls.MessageText.Hide();

        bool dealerGoodChosen = SelectedRow != -1;
        bool playerItemChosen = RequiredInventory.GetSelectedItem() != null;
        bool anyChosen = dealerGoodChosen || playerItemChosen;
        if (TradeInPending)
        {
            anyChosen = false;
            playerItemChosen = false;
        }
        Controls.WelcomeText.SetShown(!anyChosen);
        Controls.WelcomeLine.SetShown(!anyChosen);
        Controls.WelcomeHelp.SetShown(!anyChosen);
        Controls.BuyText.SetShown(dealerGoodChosen);
        Controls.BuyArrow.SetShown(dealerGoodChosen);
        Controls.SellText.SetShown(playerItemChosen);
        Controls.SellArrow.SetShown(playerItemChosen);
        Controls.TradeButton.SetShown(anyChosen);
        Controls.TransferRow[TransferButtonSlot].SetShown(anyChosen);
        Controls.TransferRow[TransferViewSlot].SetShown(anyChosen);
        Controls.TransferRow[TransferMeshSlot].SetShown(anyChosen);
        Controls.TransferRow[TransferNameSlot].SetShown(anyChosen);
        Controls.TransferQuantity.SetShown(anyChosen);
        Controls.TransferRow[TransferHealthSlot].SetShown(playerItemChosen);
        Controls.TransferRow[TransferPriceSlot].SetShown(anyChosen);
        if (Mode != DealerKind.Commodities)
            Controls.TransferRow[TransferDealSlot].Hide();
        else
        {
            Controls.TransferRow[TransferDealSlot].SetShown(anyChosen);
            ((WireButtonControl)Controls.TradeButton).InterfaceSoundId =
                dealerGoodChosen ? InterfaceSoundId.BuyCommodity : InterfaceSoundId.SelectItem;
        }
        Controls.QuantityPrompt.SetShown(anyChosen);
        Controls.QuantitySlider.SetShown(anyChosen);
        Controls.QuantityText.SetShown(anyChosen);
        Controls.QuantityPrice.SetShown(anyChosen);
        Controls.QuantityTotal.SetShown(anyChosen);
        Controls.TransferPrice.SetShown(anyChosen);
        Controls.QuantityTotalText.SetShown(anyChosen);
        Controls.QuantityEdit.SetShown(anyChosen);
        Controls.PlusMinus.SetShown(anyChosen);
        if (Mode == DealerKind.Ships)
            Controls.TradeButton.SetToolTip(IdsTransferTip);
        else if (dealerGoodChosen)
            Controls.TradeButton.SetToolTip(IdsPurchaseTip);
        else
            Controls.TradeButton.SetToolTip(IdsSellTip);
        Controls.PlusMinus.ReplaceTextIds(dealerGoodChosen ? IdsMinus : IdsPlus);

        if (NoneChosen != !anyChosen)
        {
            NoneChosen = !anyChosen;
            Quantity = 1;
            EquipmentItem? item = RequiredInventory.GetSelectedItem();
            if (item != null)
                Quantity = item.Count;
            Controls.QuantitySlider.SetScrollPosition(Quantity);
            ScratchText = $"{Quantity}";
            Controls.QuantityEdit.ReplaceText(ScratchText);
        }

        int buyableCount = 0;
        if (anyChosen)
        {
            string formatted = ScratchText;
            FormatNumber(ref formatted, ChosenPrice, NeuroNetInventory.IdsCurrencySymbol);
            ScratchText = formatted;
            Controls.TransferPrice.ReplaceText(ScratchText);
            if (Quantity == 0)
            {
                Quantity = 1;
                ScratchText = "1";
                Controls.QuantityEdit.ReplaceText(ScratchText);
            }
            if (SelectedRow != -1)
            {
                float requiredLevel = 0.0f;
                buyableCount = ChosenCount;
                BuyLimit reason = BuyLimit.BuyAllowed;
                if (Mode != DealerKind.Ships)
                {
                    GoodId good = GetChosenGood();
                    buyableCount = GetBuyCount(good, ref reason);
                    if ((reason == BuyLimit.BuyAllowed || reason == BuyLimit.BuyNoMoney) && LocationController.Instance.CurrentBase != BaseId.None)
                    {
                        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
                        if (market != null)
                        {
                            requiredLevel = market.GetRequiredLevel(good);
                            int level = (int)Player.GetRankLevel();
                            float requiredReputation = market.GetRequiredReputation(good);
                            if (GameMode.IsSinglePlayer() && level >= 0 && level < 999 && level < requiredLevel)
                            {
                                reason = BuyLimit.BuyLowRank;
                                buyableCount = 0;
                            }
                            else if (Reputation < requiredReputation)
                            {
                                reason = BuyLimit.BuyLowReputation;
                                buyableCount = 0;
                            }
                            if (RequiredInventory.ShownCategory == InventoryCategory.Weapons || RequiredInventory.ShownCategory == InventoryCategory.Equipment)
                            {
                                if (RequiredInventory.Items.RequiredShipView.FindFreeHardpoint(good, true) == null)
                                {
                                    reason = BuyLimit.BuyNoHardpoint;
                                    buyableCount = 0;
                                }
                                else if (buyableCount > 0 && RequiredInventory.Items.RequiredShipView.FindFreeHardpoint(good, false) == null)
                                {
                                    reason = BuyLimit.BuyNoFreeHardpoint;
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
                        if (item.GetArchetypeId() != ArchetypeId.None)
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
                                    reason = BuyLimit.BuyHoldFull;
                            }
                        }
                        ArchetypeId archetypeId = item.GetArchetypeId();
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
                                        reason = BuyLimit.BuyNanobotLimit;
                                    }
                                }
                                else
                                {
                                    buyableCount = LimitToShip(buyableCount, ship.ShieldBatteryLimit, Inventory.Items.Equipment,
                                        RepairItems.BatteriesId);
                                    if (buyableCount <= 0)
                                    {
                                        buyableCount = 0;
                                        reason = BuyLimit.BuyBatteryLimit;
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
                        case BuyLimit.BuyHoldFull:
                            ShowMessage(IdsNoCargoSpaceToMove, 0);
                            break;
                        case BuyLimit.BuyNoRoom:
                            ShowMessage(IdsNoCargoSpaceToBuy, 0);
                            break;
                        case BuyLimit.BuyNoMoney:
                            ShowMessage(IdsNotEnoughCredits, 0);
                            break;
                        case BuyLimit.BuyNoShip:
                            ShowMessage(IdsNoShipToBuyFor, 0);
                            break;
                        case BuyLimit.BuyLowReputation:
                            ShowMessage(NeuroNetShipTrader.IdsRankTooLow, 0);
                            break;
                        case BuyLimit.BuyLowRank:
                            ShowMessage(NeuroNetShipTrader.IdsLevelNeeded, FloatToInt(requiredLevel));
                            break;
                        case BuyLimit.BuyNoHardpoint:
                            ShowMessage(IdsNoHardpoint, 0);
                            break;
                        case BuyLimit.BuyNoFreeHardpoint:
                            ShowMessage(IdsNoFreeHardpoint, 0);
                            break;
                        case BuyLimit.BuyNanobotLimit:
                            ShowMessage(IdsNanobotsFull, 0);
                            break;
                        case BuyLimit.BuyBatteryLimit:
                            ShowMessage(IdsBatteriesFull, 0);
                            break;
                        case BuyLimit.BuyAmmoLimit:
                            ShowMessage(IdsAmmoFull, 0);
                            break;
                    }
                }
                else
                {
                    Controls.QuantitySlider.SetScrollRange(1, buyableCount);
                    if (Quantity > buyableCount)
                    {
                        Quantity = buyableCount;
                        Controls.QuantitySlider.SetScrollPosition(buyableCount);
                        ScratchText = $"{Quantity}";
                        Controls.QuantityEdit.ReplaceText(ScratchText);
                    }
                }
                ScratchText = $"{buyableCount}";
                Controls.TransferQuantity.ReplaceText(ScratchText);
                if (buyableCount > 1)
                {
                    Controls.QuantityEdit.StartEditing(8);
                    Controls.QuantityPrompt.Show();
                }
                else
                {
                    Controls.QuantityEdit.StopEditing();
                    Controls.QuantityPrompt.Hide();
                }
                Archetype.Equipment? archetype = Archetype.GetEquipment(ChosenArchetypeId);
                if (archetype != null && archetype.GetClassType() == Archetype.ClassType.Engine && Mode == DealerKind.Ships)
                    ShowMessage(IdsCannotTransferEngines, 0);
            }
            else
            {
                Controls.QuantitySlider.SetScrollRange(1, ChosenCount);
                if ((Mode == DealerKind.Commodities || Mode == DealerKind.Equipment) && Inventory != null)
                {
                    EquipmentItem? item = Inventory.GetSelectedItem();
                    if (item != null && item.GetTemporary())
                        ShowMessage(IdsCannotSellMissionCargo, 0);
                }
                Archetype.Equipment? archetype = Archetype.GetEquipment(ChosenArchetypeId);
                if (archetype != null && archetype.GetClassType() == Archetype.ClassType.Engine)
                    ShowMessage(Mode != DealerKind.Ships ? IdsCannotSellEngine : IdsCannotTransferEngines, 0);
                ScratchText = $"{ChosenCount}";
                Controls.TransferQuantity.ReplaceText(ScratchText);
                if (ChosenCount > 1)
                    Controls.QuantityEdit.StartEditing(8);
                else
                    Controls.QuantityEdit.StopEditing();
            }
            string total = ScratchText;
            FormatNumber(ref total, Quantity * ChosenPrice, NeuroNetInventory.IdsCurrencySymbol);
            ScratchText = total;
            Controls.QuantityTotalText.ReplaceText(ScratchText);
        }

        if (Mode == DealerKind.Ships)
        {
            if (SelectedRow == -1 && RequiredInventory.SelectedRow == -1)
                Controls.WelcomeHelp.Show();
            else
                Controls.WelcomeHelp.Hide();
            int leftItemsValue = InventoryItems.GetItemsValue(Items.Equipment, Items.OwnerMark,
                RequiredInventory.OpeningEquipment);
            int takenItemsValue = InventoryItems.GetItemsValue(RequiredInventory.Items.Equipment,
                RequiredInventory.Items.OwnerMark, RequiredInventory.OpeningEquipment);
            int cost = HullPrice - leftItemsValue + takenItemsValue;
            if (cost < 0)
                cost = 0;
            string costText = ScratchText;
            FormatNumber(ref costText, cost, IdsShipPrice);
            ScratchText = costText;
            if (Controls.ShipPrice != null)
                Controls.ShipPrice.ReplaceText(ScratchText);
            int price = HullPrice - TradeInValue - leftItemsValue + takenItemsValue;
            if (Controls.ShipBuyProblem != null && price > Player.GetCash())
            {
                Controls.RequiredContinueButton.Hide();
                Controls.RequiredContinueText.Hide();
                price -= Player.GetCash();
                FormatNumber(ref ScratchText, price, NeuroNetInventory.IdsCurrencySymbol);
                string pattern = "";
                ResourceStrings.Load(IdsNeedMoreCredits, ref pattern, NeuroNet.BufferSize);
                string text = ResourceFormat.FormatWide(pattern, ScratchText);
                Controls.ShipBuyProblem.ReplaceText(text);
            }
            else
            {
                Controls.RequiredContinueButton.Show();
                Controls.RequiredContinueText.Show();
                Controls.ShipBuyProblem?.ReplaceTextIds(StringId.None);
            }
        }

        if (RequiredInventory.Traded)
        {
            Controls.TradeButton.Hide();
            Controls.BuyText.Hide();
            Controls.BuyArrow.Hide();
            Controls.SellText.Hide();
            Controls.SellArrow.Hide();
        }
        if (RequiredInventory.BoughtCargo || RequiredInventory.BoughtMountable)
            Controls.MessageText.ReplaceTextIds(StringId.None);
        if (RequiredInventory.BoughtCargoListed)
        {
            RequiredInventory.BoughtCargoListed = false;
            if (SelectedRow != -1 && Mode != DealerKind.Ships)
            {
                GoodId good = GetChosenGood();
                if (buyableCount == 0 && good == RequiredInventory.LastBoughtGoodId)
                {
                    Deselect();
                    Controls.MessageText.ReplaceTextIds(StringId.None);
                }
            }
        }
    }

    public override void CreateControls()
    {
        Controls = new ControlSet(this);
    }

    public void ResetTradeIn()
    {
        TradeInPending = false;
        if (Inventory == null)
            return;

        Controls.RequiredContinueText.ReplaceTextIds(IdsBuyShip);
        Controls.RequiredContinueButton.SetToolTip(IdsCompletePurchaseTip);
        Controls.BuyText.ReplaceTextIds(IdsTransfer);
        Controls.SellText.ReplaceTextIds(IdsTransfer);
        TradeInValue = InventoryItems.GetShipValue(Inventory.Items.ShipArchetypeId);
        Inventory.Items.ShipArchetypeId = Items.ShipArchetypeId;
        Inventory.Items.SetShip(Items.Equipment, true);
        Inventory.Items.RequiredShipView.ListHardpoints();
        Inventory.TransferEquipment();
    }

    public void UpdateFreeHardpoint()
    {
        RequiredInventory.FreeHardpoint.Clear();
        GoodId good = GetChosenGood();
        if (good != GoodId.None && (ShownCategory == InventoryCategory.Weapons || ShownCategory == InventoryCategory.Equipment))
        {
            string? hardpoint = RequiredInventory.Items.RequiredShipView.FindFreeHardpoint(good, false);
            if (hardpoint != null)
                RequiredInventory.FreeHardpoint = (CacheString)hardpoint;
        }
    }

    public void ChooseRow(int row)
    {
        SelectRow(row);
        Quantity = 1;
        Controls.QuantitySlider.SetScrollPosition(1);
        ScratchText = $"{Quantity}";
        Controls.QuantityEdit.ReplaceText(ScratchText);
        EquipmentItem? item = GetSelectedItem();
        Items.Show(item);
        if (Inventory != null && Mode == DealerKind.Commodities && Inventory.ShownCategory != InventoryCategory.Commodities)
            Inventory.SelectCategory(InventoryCategory.Commodities, false);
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
            Controls.QuantitySlider.SetScrollPosition(1);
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
            Controls.QuantityEdit.ReplaceText(ScratchText);
        Controls.QuantitySlider.SetScrollPosition(Quantity);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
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
                if (sender != Controls.QuantitySlider)
                    return false;
                Quantity = value;
                if (Quantity < 0)
                    Quantity = 0;
                ScratchText = $"{Quantity}";
                Controls.QuantityEdit.ReplaceText(ScratchText);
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
                if (control == Controls.BackButton)
                {
                    NeuroNet.CloseWindow();
                    NavBar.SelectEntryOfBehavior(HotspotBehavior.StartShipDealer);
                    return true;
                }
                if (control == Controls.ContinueButton && Inventory != null)
                {
                    if (Player.GetShipArchetype() == ArchetypeId.None)
                    {
                        NeuroNet.CloseWindow();
                        return true;
                    }
                    if (!TradeInPending)
                        BuyShip();
                    return true;
                }
                if (control == Controls.TradeButton)
                {
                    if (Mode == DealerKind.Ships)
                    {
                        if (SelectedRow != -1)
                            RequiredInventory.TakeDealerItem();
                        else
                        {
                            EquipmentItem? item = RequiredInventory.GetSelectedItem();
                            if (item != null && RequiredInventory.Dealer != null && RequiredInventory.Dealer.Quantity != 0)
                            {
                                NeuroNetDealer dealer = RequiredInventory.Dealer;
                                int count = dealer.Quantity;
                                item.SetEquipped(false);
                                if (dealer.Items.Add(item, count, true))
                                    RequiredInventory.Items.Remove(item, count);
                                RequiredInventory.Deselect();
                                RequiredInventory.SelectedItem = null;
                                dealer.SelectedItem = null;
                            }
                        }
                    }
                    else if (SelectedRow != -1)
                    {
                        RequiredInventory.Buy((uint)Quantity);
                        RequiredInventory.FreeHardpoint.Clear();
                    }
                    else
                        RequiredInventory.Sell((uint)Quantity);
                    Quantity = 1;
                    Controls.QuantitySlider.SetScrollPosition(1);
                    ScratchText = $"{Quantity}";
                    Controls.QuantityEdit.ReplaceText(ScratchText);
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
                InventoryCategory category = InventoryCategory.All;
                if (control == Tabs[CargoBayTab])
                    category = InventoryCategory.Internal;
                else if (control == Tabs[WeaponsTab])
                    category = InventoryCategory.Weapons;
                else if (control == Tabs[EquipmentTab])
                    category = InventoryCategory.Equipment;
                else if (control == Tabs[CommodityTab])
                    category = InventoryCategory.Commodities;
                else if (control == Tabs[AmmoTab])
                    category = InventoryCategory.Ammo;
                else if (control == Items.InformationButton)
                {
                    ChooseRow(-1);
                    ShowShip = true;
                }
                if (category != InventoryCategory.All)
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
        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        GoodType category = GoodType.Commodity;
        if (Mode == DealerKind.Commodities)
            ShownCategory = InventoryCategory.Commodities;
        else if (Mode == DealerKind.Equipment)
            category = GoodType.Equipment;

        uint rowCount = 0;
        LocationMarketGood? firstListed = null;
        List<LocationMarketGood> goods = [];
        market.FindGoods(goods, category);
        if (Mode == DealerKind.Equipment)
            SortEquipment(goods);
        else
            SortCommodities(goods);
        foreach (LocationMarketGood good in goods)
        {
            if (good.Count <= 0)
                continue;
            InventoryCategory rowCategory = InventoryCategory.Commodities;
            ArchetypeId archetypeId = GoodList.GetArchetypeId(good.Entry.GoodId);
            if (Mode == DealerKind.Equipment)
                rowCategory = GetCategory(archetypeId);
            else if (LocationController.Instance.CurrentBase != BaseId.None)
            {
                LocationMarket? baseMarket = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
                if (baseMarket != null && baseMarket.GetPrice(GoodList.GetGoodId(archetypeId)) == 0.0f)
                    rowCategory = InventoryCategory.NotTraded;
            }
            bool added = AddRow(ref rowCount, archetypeId, rowCategory, good.Count, GetPriceWithAmmo(good.Entry.GoodId), 0, false,
                false, false, (byte)(good.Buyable ? 1 : 0), StringId.None, false);
            if (firstListed == null && added)
                firstListed = good;
        }
        if (firstListed != null)
            ShowInformation(GoodList.GetArchetypeId(firstListed.Entry.GoodId), StringId.None);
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
        if (Mode == DealerKind.Equipment)
        {
            GoodId good = GetChosenGood();
            if (good != GoodId.None && Inventory != null)
                Inventory.Items.RequiredShipView.Deselect();
        }
    }

    public bool CanBuy(GoodId good)
    {
        if (Mode != DealerKind.Equipment)
            return true;

        LocationMarket? market = null;
        if (LocationController.Instance.CurrentBase != BaseId.None)
            market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        if (market == null)
            return false;
        float requiredLevel = market.GetRequiredLevel(good);
        int level = (int)Player.GetRankLevel();
        if (market.GetRequiredReputation(good) > Reputation)
            return false;
        if (level >= 0 && level < 999 && level < requiredLevel && GameMode.IsSinglePlayer())
            return false;
        if (RequiredInventory.ShownCategory == InventoryCategory.Weapons || RequiredInventory.ShownCategory == InventoryCategory.Equipment)
        {
            if (RequiredInventory.Items.RequiredShipView.FindFreeHardpoint(good, true) == null)
                return false;
        }
        if (RequiredInventory.ShownCategory == InventoryCategory.Ammo)
            return HasLauncherFor(RequiredInventory.Items.Equipment, GoodList.GetArchetypeId(good));
        return true;
    }

    public void SortCommodities(List<LocationMarketGood> goods)
    {
        List<(LocationMarketGood Good, string Name)> named = [];
        foreach (LocationMarketGood good in goods)
        {
            good.Buyable = CanBuy(good.Entry.GoodId);
            string name = "";
            Archetype.Equipment? archetype = Archetype.GetEquipment(GoodList.GetArchetypeId(good.Entry.GoodId));
            if (archetype != null)
                ResourceStrings.Load(archetype.IdsName, ref name, 64);
            named.Add((good, name));
        }
        goods.Clear();
        foreach ((LocationMarketGood good, string _) in named.OrderByDescending(entry => entry.Good.Buyable)
            .ThenBy(entry => entry.Name, AsciiLowerCaseComparer.Instance))
            goods.Add(good);
    }

    public void SortEquipment(List<LocationMarketGood> goods)
    {
        List<SortedEquipment> sorted = [];
        foreach (LocationMarketGood good in goods)
        {
            SortedEquipment entry = new() { Good = good };
            entry.EquipmentClass = Archetype.ClassType.Root;
            entry.SortedLast = false;
            entry.Price = (float)GetPriceWithAmmo(good.Entry.GoodId);
            good.Buyable = CanBuy(good.Entry.GoodId);
            Archetype.Equipment? archetype = Archetype.GetEquipment(GoodList.GetArchetypeId(good.Entry.GoodId));
            if (archetype != null)
            {
                entry.EquipmentClass = archetype.GetClassType();
                if (entry.EquipmentClass == Archetype.ClassType.Gun)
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
                else if (entry.EquipmentClass == Archetype.ClassType.Munition)
                {
                    HardpointType hardpointType = ((Archetype.Munition)archetype).HardpointType;
                    if (hardpointType == HardpointType.Torpedo || hardpointType == HardpointType.TorpedoSpecial2)
                        entry.SortedLast = true;
                }
            }
            sorted.Add(entry);
        }
        goods.Clear();
        foreach (SortedEquipment entry in sorted.OrderByDescending(entry => entry.Good.Buyable).ThenBy(entry => entry.EquipmentClass)
            .ThenBy(entry => entry.SortedLast).ThenBy(entry => entry.Price))
            goods.Add(entry.Good);
    }

    public GoodId GetChosenGood()
    {
        if (SelectedRow == -1 || (Mode != DealerKind.Commodities && Mode != DealerKind.Equipment) || LocationController.Instance.CurrentRoom == RoomId.None)
            return GoodId.None;

        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        List<LocationMarketGood> goods = [];
        market.FindGoods(goods, Mode == DealerKind.Equipment ? GoodType.Equipment : GoodType.Commodity);
        if (Mode == DealerKind.Equipment)
            SortEquipment(goods);
        else
            SortCommodities(goods);
        int row = 0;
        foreach (LocationMarketGood good in goods)
        {
            if (good.Count <= 0)
                continue;
            ArchetypeId archetypeId = GoodList.GetArchetypeId(good.Entry.GoodId);
            if (Mode == DealerKind.Equipment && ShownCategory != GetCategory(archetypeId))
                continue;
            if (Mode == DealerKind.Commodities && LocationController.Instance.CurrentBase != BaseId.None && market.GetPrice(GoodList.GetGoodId(archetypeId)) == 0.0f)
                continue;
            if (row == SelectedRow)
                return good.Entry.GoodId;
            row++;
        }
        return GoodId.None;
    }

    public int GetBuyCount(GoodId good, ref BuyLimit reason)
    {
        reason = BuyLimit.BuyAllowed;
        if (Player.GetShipArchetype() == ArchetypeId.None)
        {
            reason = BuyLimit.BuyNoShip;
            return 0;
        }
        if (good == GoodId.None)
            return 0;

        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        LocationMarketGood? stock = market.FindGood(good);
        if (stock == null || stock.Count <= 0)
            return 0;
        uint price = (uint)GetPriceWithAmmo(stock.Entry.GoodId);
        int buyCount = price != 0 ? (int)((uint)Player.GetCash() / price) : stock.Count;
        if (buyCount <= 0)
        {
            reason = BuyLimit.BuyNoMoney;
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

        ArchetypeId archetypeId = GoodList.GetArchetypeId(stock.Entry.GoodId);
        float volume = archetypeId != ArchetypeId.None ? GetArchetypeVolume(archetypeId) : 0.0f;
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
        if (RequiredInventory.ShownCategory == InventoryCategory.Weapons || RequiredInventory.ShownCategory == InventoryCategory.Equipment || RequiredInventory.ShownCategory == InventoryCategory.Internal)
        {
            if (RequiredInventory.ShownCategory != InventoryCategory.Internal || !shipLimited)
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
                        buyCount = LimitToShip(buyCount, ship.NanobotLimit, RequiredInventory.Items.Equipment, RepairItems.NanobotsId);
                        if (buyCount <= 0)
                        {
                            reason = BuyLimit.BuyNanobotLimit;
                            buyCount = 0;
                        }
                    }
                    else
                    {
                        buyCount = LimitToShip(buyCount, ship.ShieldBatteryLimit, RequiredInventory.Items.Equipment, RepairItems.BatteriesId);
                        if (buyCount <= 0)
                        {
                            reason = BuyLimit.BuyBatteryLimit;
                            buyCount = 0;
                        }
                    }
                }
            }
        }
        if (RequiredInventory.ShownCategory == InventoryCategory.Ammo && reason == BuyLimit.BuyAllowed)
        {
            int ammoRoom = GameConstants.MaxPlayerAmmo;
            EquipmentItem? held = RequiredInventory.Items.Equipment.FindMatchingCargo(archetypeId, 0, 1.0f);
            if (held != null)
                ammoRoom -= held.Count;
            if (buyCount > ammoRoom)
                buyCount = ammoRoom;
            if (buyCount <= 0)
            {
                reason = BuyLimit.BuyAmmoLimit;
                return 0;
            }
        }
        if (reason == BuyLimit.BuyAllowed && room <= 0)
        {
            reason = BuyLimit.BuyNoRoom;
            return 0;
        }
        return buyCount;
    }

    public void BuyShip()
    {
        int leftItemsValue = InventoryItems.GetItemsValue(Items.Equipment, Items.OwnerMark,
            RequiredInventory.OpeningEquipment);
        int takenItemsValue = InventoryItems.GetItemsValue(RequiredInventory.Items.Equipment,
            RequiredInventory.Items.OwnerMark, RequiredInventory.OpeningEquipment);
        int cost = HullPrice - TradeInValue - leftItemsValue + takenItemsValue;
        if (Player.GetCash() < cost)
        {
            Messaging.Say(VoiceLine("not_enough_money"));
            return;
        }

        EquipmentItemList equipment = RequiredInventory.Items.Equipment.Clone();
        ArchetypeId ship = Items.ShipArchetypeId;
        List<CollisionGroupState> groups = [.. Player.GetCollisionGroups()];
        foreach (ref CollisionGroupState group in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
            group.Health = 1.0f;
        Player.RequestCollisionGroups(groups);
        Items.Reset();
        RequiredInventory.Items.Reset();
        Player.RequestSetCash(Player.GetCash() - cost);
        Player.RequestEquipment(equipment);
        Player.RequestShipArchetype(ship);
        Player.RequestHullStatus(1.0f);
        NavBar.SetRepairDisabled(true);
        WeaponGroups.Instance.Clear();
        KeyMap.SendEvent(UserCommand.InventoryClose, false);
        Messaging.Say(VoiceLine("ship_purchase_complete"));
    }

    public void ShowPackage(GoodId good)
    {
        if (Mode != DealerKind.Ships)
            return;

        Items.ShipArchetypeId = ArchetypeId.None;
        ShownCategory = RequiredInventory.ShownCategory;
        GoodInfo? package = GoodList.FindById(good);
        if (package == null)
            return;
        GoodInfo hull = GoodList.Require(package.HullGoodId);
        Items.ShipArchetypeId = hull.ShipArchetypeId;
        Items.SetShip(package.Loadout, false);
        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        if (market != null)
            HullPrice = FloatToInt(market.GetPrice(hull.GoodId));
    }

    public enum BuyLimit
    {
        BuyAllowed,
        BuyNoRoom,
        BuyNoMoney,
        BuyNoShip,
        BuyHoldFull,
        BuyLowRank,
        BuyLowReputation,
        BuyNoHardpoint,
        BuyNoFreeHardpoint,
        BuyNanobotLimit,
        BuyBatteryLimit,
        BuyAmmoLimit,
    }

    internal static int LimitToShip(int count, int limit, EquipmentItemList equipment, ArchetypeId archetypeId)
    {
        EquipmentItem? held = equipment.FindMatchingCargo(archetypeId, 0, 1.0f);
        int heldCount = held != null ? held.Count : 0;
        if (count > limit - heldCount && limit >= 0)
            count = limit - heldCount;
        return count;
    }

    private sealed class ControlSet
    {
        public readonly WindowControl WelcomeText;
        public readonly WindowControl WelcomeLine;
        public readonly WindowControl WelcomeHelp;
        public readonly WindowControl BuyText;
        public readonly WindowControl BuyArrow;
        public readonly WindowControl SellText;
        public readonly WindowControl SellArrow;
        public readonly WindowControl TradeButton;
        public readonly WindowControl[] TransferRow;
        public readonly WindowControl TransferQuantity;
        public readonly WindowControl TransferPrice;
        public readonly WindowControl QuantityPrompt;
        public readonly WindowControl QuantitySlider;
        public readonly WindowControl QuantityText;
        public readonly WindowControl QuantityPrice;
        public readonly WindowControl QuantityTotal;
        public readonly WindowControl QuantityTotalText;
        public readonly EditControl QuantityEdit;
        public readonly WindowControl MessageText;
        public readonly WindowControl PlusMinus;
        public readonly WindowControl? ContinueButton;
        public readonly WindowControl? ContinueText;
        public readonly WindowControl? ShipBuyProblem;
        public readonly WindowControl? BackButton;
        public readonly WindowControl? ShipPrice;

        public WindowControl RequiredContinueButton =>
            ContinueButton ?? throw new InvalidOperationException("The dealer has no continue button.");
        public WindowControl RequiredContinueText =>
            ContinueText ?? throw new InvalidOperationException("The dealer has no continue text.");

        public ControlSet(NeuroNetDealer window)
        {
            string name;
            string dealerKind;
            float priceOffsetX = 0.025f;
            float originX = 0.836f;
            float transferX = 0.435f;
            float transferY = -0.04f;
            if (window.Mode == DealerKind.Commodities)
                priceOffsetX = 0.0f;

            window.CreateText("PlayerTitle", "PageHeader", new Vector(originX + 0.219f, -0.039f, 0.0f), null, 0.394f, 0.03f, IdsDealerTitle, TextAlignment.Center, StringId.None, false);
            for (int rowIndex = 0; rowIndex < RowsPerPage; rowIndex++)
            {
                int row = rowIndex + 1;
                float rowOffset = rowIndex * -0.068f;
                name = $"ItemButton{row}";
                window.CreateButton(name, "ui_item_select", new Vector(originX + 0.067f, rowOffset - 0.131f, 0.0f), new Vector(0.035f, 0.0335f, 0.0f),
                    false, StringId.None, UserCommand.None);
                name = $"ItemView0{row}";
                window.CreateButton(name, "ui_item_select", new Vector(originX + 0.248f, rowOffset - 0.131f, 0.0f), new Vector(0.138f, 0.034f, 0.0f),
                    false, StringId.None, UserCommand.None);
                name = $"ItemMesh{row}";
                window.CreateStatic(name, "equipment\\models\\weapons\\li_rad_launcher.cmp", new Vector(originX + 0.067f, rowOffset - 0.131f, 0.0f),
                    null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, 0x50);
                name = $"ItemName0{row}";
                window.CreateText(name, "ItemName", new Vector(originX + 0.256f, rowOffset - 0.118f, 0.0f), null, 0.27f, 0.04f, StringId.None, TextAlignment.Near, StringId.None,
                    false);
                name = $"ItemQuantity0{row}";
                window.CreateText(name, "ItemName", new Vector(originX + 0.174f, rowOffset - 0.148f, 0.0f), null, 0.1f, 0.04f, StringId.None, TextAlignment.Near, IdsQuantityTip,
                    false);
                name = $"ItemPrice0{row}";
                window.CreateText(name, "ItemName", new Vector(priceOffsetX + (originX + 0.293f), rowOffset - 0.152f, 0.0f), null, 0.12f, 0.04f, IdsUnitSellPrice, TextAlignment.Far, IdsUnitSellPrice, false);
                if (window.Mode == DealerKind.Commodities)
                {
                    name = $"ItemGoodDeal0{row}";
                    window.CreateStatic(name, "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
                        new Vector(originX + 0.365f, rowOffset - 0.148f, 0.0001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
                        true, false, false, 0);
                }
            }

            window.CreateRichText("InfoCard_Info", 1.09f, 0.255f, new Vector(0.09f, -0.537f, 0.0f), true);
            RichTextWindow facts = window.CreateRichText("InfoCard_Facts", 0.5f, 0.265f, new Vector(0.09f, -0.537f, 0.0f), true);
            facts.Hide();
            RichTextWindow statisticNames = window.CreateRichText("InfoCard_Stats", 0.29f, 0.265f, new Vector(0.69f, -0.537f, 0.0f), true);
            statisticNames.Hide();
            RichTextWindow statisticValues = window.CreateRichText("InfoCard_Values", 0.17f, 0.265f, new Vector(0.99f, -0.537f, 0.0f), true);
            statisticValues.Hide();
            window.Panes = new InformationPanes(facts, statisticNames, statisticValues);
            window.CreateScroll("Inventory_Scroll", new Vector(originX + 0.3989f, -0.099f, 0.0f), 0.019f, 0.335f, 0, RowsPerPage, RowsPerPage, false);
            window.CloseButton = window.CreateButtonControl("Inventory_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(1.251f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false,
                ResourceStrings.IdsClose, StringId.None, UserCommand.None);

            TextControl welcome = window.CreateText("WelcomeText", "SubHeader", new Vector(0.645f, -0.05f, 0.0f), null, 0.37f, 0.06f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            WelcomeText = welcome;
            welcome.Block.SetWrap(true);
            float lineY = -0.143f;
            float helpY = -0.2f;
            if (window.Mode == DealerKind.Ships)
            {
                helpY = -0.131f;
                lineY = -0.072f;
            }
            WelcomeLine = window.CreateStatic("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
                new Vector(0.643f, lineY, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);

            StringId helpIds = StringId.None;
            dealerKind = "";
            switch (window.Mode)
            {
                case DealerKind.Commodities:
                    if (ResourceStrings.Load(IdsCommodityTrader, ref dealerKind, 64) == 0)
                        dealerKind = "";
                    helpIds = IdsCommodityHelp;
                    break;
                case DealerKind.Ships:
                    if (ResourceStrings.Load(IdsCargoTransfer, ref dealerKind, 64) == 0)
                        dealerKind = "";
                    helpIds = Player.GetShipArchetype() != ArchetypeId.None ? IdsTransferHelp : IdsNoCreditsForShipHelp;
                    break;
                case DealerKind.Equipment:
                    if (ResourceStrings.Load(IdsEquipmentDealer, ref dealerKind, 64) == 0)
                        dealerKind = "";
                    helpIds = IdsEquipmentHelp;
                    break;
            }
            TextControl helpText = window.CreateText("WelcomeHelp", "Normal", new Vector(0.657f, helpY, 0.0f), null, 0.35f, 0.06f,
                helpIds, TextAlignment.Near, StringId.None, false);
            WelcomeHelp = helpText;
            helpText.Block.SetWrap(true);
            StringId baseName = LocationController.Instance.GetBaseName();
            if (baseName != StringId.None)
            {
                if (window.Mode != DealerKind.Ships)
                {
                    string baseNameText = "";
                    string pattern = "";
                    if (ResourceStrings.Load(baseName, ref baseNameText, 64) == 0)
                        baseNameText = "";
                    ResourceStrings.Load(NeuroNetShipTrader.IdsWelcome, ref pattern, 63);
                    string text = ResourceFormat.FormatWide(pattern, baseNameText, dealerKind);
                    text = text.ToUpperInvariant();
                    WelcomeText.ReplaceText(text);
                }
                else
                    WelcomeText.ReplaceText(dealerKind);
            }

            BuyText = window.CreateText("BuyText", "ButtonText", new Vector(0.683f, -0.081f, 0.0f), null, 0.164f, 0.06f, IdsBuy, TextAlignment.Center,
                StringId.None, false);
            BuyArrow = window.CreateStatic("BuyArrow", "Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db", new Vector(0.563f, -0.074f, 0.0f),
                null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            SellText = window.CreateText("SellText", "ButtonText", new Vector(0.601f, -0.081f, 0.0f), null, 0.164f, 0.06f, IdsSell,
                TextAlignment.Center, StringId.None, false);
            SellArrow = window.CreateStatic("SellArrow", "Interface\\NeuroNet\\Inventory\\INV_sellarrow.3db",
                new Vector(0.726f, -0.073f, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            TradeButton = window.CreateButton("BuySellTradeButton", "ui_item_select", new Vector(0.645f, -0.073f, 0.0f),
                new Vector(0.134f, 0.026f, 0.0f), false, IdsBuy, UserCommand.None);

            WindowControl[] transferRow = new WindowControl[TransferSlotCount];
            transferRow[TransferButtonSlot] = window.CreateWireStatic("TransferItemButton", new Vector(transferX + 0.067f, transferY - 0.131f, 0.0f),
                new Vector(0.035f, 0.0335f, 0.0f), false, StringId.None);
            transferRow[TransferViewSlot] = window.CreateWireStatic("TransferItemView", new Vector(0.683f, transferY - 0.131f, 0.0f),
                new Vector(0.138f, 0.034f, 0.0f), false, StringId.None);
            transferRow[TransferMeshSlot] = window.CreateStatic("TransferItemMesh", "equipment\\models\\weapons\\li_rad_launcher.cmp",
                new Vector(transferX + 0.067f, transferY - 0.131f, 0.0f), null, new Vector(0.036f, 0.041f, 0.0f), false, false, false,
                true, true, true, 0x50);
            transferRow[TransferNameSlot] = window.CreateText("TransferItemName", "ItemName", new Vector(transferX + 0.256f, transferY - 0.118f, 0.0f),
                null, 0.27f, 0.04f, StringId.None, TextAlignment.Near, StringId.None, false);
            TransferQuantity = window.CreateText("TransferItemQuantity", "ItemName",
                new Vector(transferX + 0.174f, transferY - 0.148f, 0.0f), null, 0.1f, 0.04f, StringId.None, TextAlignment.Near, IdsQuantityTip, false);
            transferRow[TransferHealthSlot] = window.CreateCargobar("TransferItemDamage", "", new Vector(transferX + 0.067f, transferY - 0.158f, 0.001f),
                null, new Vector(0.03f, 0.003f, 0.0f), NeuroNetRepair.IdsHealthTip, InterfaceColors.Green);
            ((CargoBarControl)transferRow[TransferHealthSlot]).Frame = false;
            transferRow[TransferPriceSlot] = window.CreateText("TransferItemPrice", "ItemName",
                new Vector(priceOffsetX + (transferX + 0.293f), transferY - 0.152f, 0.0f), null, 0.12f, 0.04f, IdsUnitSellPrice, TextAlignment.Far, IdsUnitSellPrice,
                false);
            transferRow[TransferDealSlot] = window.CreateStatic("TransferItemGoodDeal", "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
                new Vector(transferX + 0.365f, transferY - 0.148f, 0.001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
                true, false, false, 0);
            transferRow[TransferDealSlot].PickOrder = 100;
            TransferRow = transferRow;
            window.TransferRow = transferRow;

            float promptY = -0.26f;
            float totalY = -0.461f;
            float textY = -0.359f;
            float sliderY = -0.28f;
            float priceY = -0.41f;
            if (window.Mode == DealerKind.Ships)
            {
                totalY = -0.424f;
                promptY = -0.247f;
                textY = -0.337f;
                sliderY = -0.263f;
                priceY = -0.382f;
            }
            QuantityPrompt = window.CreateText("QuantityPrompt", "Normal", new Vector(0.648f, promptY, 0.0f), null, 0.384f, 0.06f,
                IdsSelectQuantity, TextAlignment.Center, StringId.None, false);
            UIScroll slider = window.CreateScroll("QuantitySlider", new Vector(0.494f, sliderY, 0.0f), 0.314f, 0.019f, 0, RowsPerPage, 1, true);
            QuantitySlider = slider;
            slider.Discrete = true;
            slider.Page = 1.0f;
            QuantityText = window.CreateText("QuantityText", "Normal", new Vector(0.706f, textY, 0.0f), null, 0.384f, 0.06f, IdsQuantityLabel, TextAlignment.Near, StringId.None, false);
            QuantityPrice = window.CreateText("QuantityPrice", "Normal", new Vector(0.706f, priceY, 0.0f), null, 0.384f, 0.06f, IdsPriceLabel, TextAlignment.Near, StringId.None, false);
            QuantityTotal = window.CreateText("QuantityTotal", "Normal", new Vector(0.706f, totalY, 0.0f), null, 0.384f, 0.06f, IdsTotalLabel, TextAlignment.Near, StringId.None, false);
            TransferPrice = window.CreateText("TransferPriceText", "Normal", new Vector(0.864f, priceY, 0.0f), null, 0.384f, 0.06f,
                StringId.None, TextAlignment.Near, StringId.None, false);
            QuantityTotalText = window.CreateText("QuantityTotalText", "Normal", new Vector(0.864f, totalY, 0.0f), null, 0.384f, 0.06f,
                StringId.None, TextAlignment.Near, StringId.None, false);
            TextControl error = window.CreateText("ErrorHelp", "Normal", new Vector(0.645f, -0.072f, 0.0f), null, 0.352f, 0.06f, StringId.None, TextAlignment.Near, StringId.None, false);
            MessageText = error;
            error.Block.SetWrap(true);
            Rgba white = new(0xFF, 0xFF, 0xFF, 0xFF);
            MessageText.SetCustomColor(white, true);
            PlusMinus = window.CreateText("PlusMinus", "Normal", new Vector(0.677f, totalY, 0.0f), null, 0.05f, 0.06f, IdsPlus, TextAlignment.Near,
                StringId.None, false);
            QuantityEdit = window.CreateEdit("QuantityEdit", "Normal", new Vector(0.864f, textY, 0.0f), null, 0.384f, 0.06f, StringId.None, TextAlignment.Near,
                StringId.None);
            QuantityEdit.StartEditing(8);
            QuantityEdit.SetDigitsOnly();

            if (window.Mode == DealerKind.Ships)
            {
                window.TradeInPending = true;
                ContinueButton = window.CreateButton("ContinueButton", "ui_item_select", new Vector(0.645f, -0.473f, 0.0f),
                    new Vector(0.134f, 0.026f, 0.0f), false, IdsProceedToTransferTip, UserCommand.None);
                ContinueText = window.CreateText("ContinueText", "ButtonText", new Vector(0.643f, -0.4816f, 0.0f), null, 0.265f, 0.06f,
                    IdsContinue, TextAlignment.Center, StringId.None, false);
                if (Player.GetShipArchetype() != ArchetypeId.None)
                {
                    BackButton = window.CreateButtonControl("BackToShipDealer", "Interface\\neuronet\\inventory\\INV_goback.3db",
                        null, "ui_select_item", null, new Vector(1.21f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
                        false, false, IdsBackToShipsTip, StringId.None, UserCommand.None);
                    ShipPrice = window.CreateText("ShipDealerShipPrice", "SubHeader", new Vector(1.051f, -0.072f, 0.0f), null, 0.403f,
                        0.03f, IdsShipPrice, TextAlignment.Center, StringId.None, false);
                    TextControl problem = window.CreateText("ShipBuyProblem", "SubHeader", new Vector(0.474f, -0.431f, 0.0f), null,
                        0.36f, 0.06f, StringId.None, TextAlignment.Near, StringId.None, true);
                    ShipBuyProblem = problem;
                    problem.Block.SetWrap(true);
                    ShipBuyProblem.SetCustomColor(white, true);
                }
            }
        }
    }

    public class SortedEquipment
    {
        public required LocationMarketGood Good;
        public Archetype.ClassType EquipmentClass;
        public bool SortedLast;
        public float Price;
    }

    internal const StringId IdsPlus = (StringId)0x481;
    internal const StringId IdsMinus = (StringId)0x482;

    internal const StringId IdsCannotSellEngine = (StringId)0x52C;
    internal const StringId IdsCannotTransferEngines = (StringId)0x52D;

    internal const StringId IdsTransferTip = (StringId)0x32D;
    internal const StringId IdsPurchaseTip = (StringId)0x32E;
    internal const StringId IdsSellTip = (StringId)0x32F;
    internal const StringId IdsCompletePurchaseTip = (StringId)0x330;
    internal const StringId IdsProceedToTransferTip = (StringId)0x32C;
    internal const StringId IdsBackToShipsTip = (StringId)0x39F;
    internal const StringId IdsNoCargoSpaceToMove = (StringId)0x490;
    internal const StringId IdsNoCargoSpaceToBuy = (StringId)0x47E;
    internal const StringId IdsNotEnoughCredits = (StringId)0x47F;
    internal const StringId IdsNoShipToBuyFor = (StringId)0x480;
    internal const StringId IdsNoHardpoint = (StringId)0x637;
    internal const StringId IdsNoFreeHardpoint = (StringId)0x63F;
    internal const StringId IdsNanobotsFull = (StringId)0x3A4;
    internal const StringId IdsBatteriesFull = (StringId)0x3A5;
    internal const StringId IdsAmmoFull = (StringId)0x3CF;
    internal const StringId IdsCannotSellMissionCargo = (StringId)0x575;
    internal const StringId IdsNeedMoreCredits = (StringId)0x630;
    internal const StringId IdsDealerTitle = (StringId)0x2143;
    internal const StringId IdsCommodityTrader = (StringId)0x48B;
    internal const StringId IdsCargoTransfer = (StringId)0x486;
    internal const StringId IdsEquipmentDealer = (StringId)0x48C;
    internal const StringId IdsCommodityHelp = (StringId)0x478;
    internal const StringId IdsEquipmentHelp = (StringId)0x47D;
    internal const StringId IdsTransferHelp = (StringId)0x489;
    internal const StringId IdsNoCreditsForShipHelp = (StringId)0x499;
    internal const StringId IdsBuy = (StringId)0xBC8;
    internal const StringId IdsSell = (StringId)0xBC9;
    internal const StringId IdsSelectQuantity = (StringId)0x479;
    internal const StringId IdsPriceLabel = (StringId)0x47B;
    internal const StringId IdsTotalLabel = (StringId)0x47C;
    internal const StringId IdsContinue = (StringId)0x48E;
    internal const StringId IdsShipPrice = (StringId)0x3C9;
    internal const StringId IdsBuyShip = (StringId)0x461;
    internal const StringId IdsTransfer = (StringId)0x48A;
}
