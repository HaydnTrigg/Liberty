using System;
using System.Globalization;
using System.Text;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Game.Common;

namespace Liberty.Client.Screens;

public class NeuroNetTrade : WindowControl, Event.IHandler
{
    public bool DigitTyped;
    public int Quantity;
    public TradeMode MiddleMode;
    public double PlayerCargo;
    public double OtherCargo;
    public double OtherHoldSize;
    public int OtherNanobots;
    public int OtherNanobotLimit;
    public int OtherBatteries;
    public int OtherBatteryLimit;
    public int NanobotsOffered;
    public int BatteriesOffered;
    public TradeEquipmentListLine? PickedLine;
    public EquipmentItem? PickedItem;
    private TradeEquipmentListLine RequiredPickedLine =>
        PickedLine ?? throw new InvalidOperationException("No line of the trade window is picked.");
    private EquipmentItem RequiredPickedItem =>
        PickedItem ?? throw new InvalidOperationException("No item of the trade window is picked.");
    public ObjectId OtherShipId;
    public bool HudTargetWasOpen;
    public bool HudStatusWasOpen;
    public Ship? OwnShip;
    public Ship? OtherShip;

    public static NeuroNetTrade? OpenWindow;

    private ControlSet? _controls;
    private ControlSet Controls => _controls ?? throw new InvalidOperationException("The trade window has no controls.");

    public NeuroNetTrade()
    {
        OtherShipId = ObjectId.None;
        OpenWindow = this;
    }

    protected override void Destruct()
    {
        if (_controls != null)
        {
            _controls.QuantityItemLine.Delete();
            _controls.OtherOfferList.Delete();
            _controls.PlayerOfferList.Delete();
            _controls.PlayerInventoryList.Delete();
            _controls = null;
        }
        OpenWindow = null;
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool GetHardpointTransform(string? hardpoint, ref Transform hardpointTransform)
    {
        if (Object.IsValid())
        {
            int archetype = EngineHost.Engine.GetInstanceArchetype(Object.Instance);
            EngineHost.Engine.ReleaseArchetype(archetype);
            if (EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.FromName(hardpoint), out global::Liberty.Engine.Scene.HardpointInfo hardpointInfo))
            {
                hardpointTransform = new Transform(hardpointInfo.Orientation, hardpointInfo.Point);
                hardpointTransform.Translation += Offset;
                hardpointTransform.Translation.Z = 0.0f;
                return true;
            }
        }
        hardpointTransform = Transform.Identity;
        return false;
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        BlinkCursor(Controls.QuantityText);
        base.Draw();
        DrawCargoFill(Controls.PlayerCargoBar, PlayerCargo > 0.00001 ? PlayerCargo / Player.GetCargoCapacity() : 0.0);
        DrawCargoFill(Controls.OtherCargoBar, OtherCargo > 0.00001 ? OtherCargo / OtherHoldSize : 0.0);
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        if (!base.Setup(parent, setup))
            return false;
        Ship? ship = Ship.Cast(Space.GetPlayer());
        OwnShip = ship;
        PlayerCargo = Player.GetCargoSpaceOccupied();
        Offset = new Vector(0.0f, -0.257f, 0.0f);
        SetModel("interface\\multiplayer\\trade\\TRADE_background.cmp", null);
        Size.Set(Object);

        _controls = new ControlSet(this);
        ShowOwnAcceptance(false);
        ShowOtherAcceptance(false);
        SetQuantity(0);
        SetMode(TradeMode.None);
        SetMode(TradeMode.Offers);
        ZOrder = 1;
        if (HudStatus.Instance != null)
        {
            HudStatusWasOpen = HudStatus.Instance.IsOpen;
            if (HudStatusWasOpen)
                HudStatus.Instance.Toggle();
        }
        if (HudTarget.Current != null)
        {
            HudTargetWasOpen = HudTarget.Current.IsOpen;
            if (HudTargetWasOpen)
                HudTarget.Current.Toggle();
        }
        Chat.SetMessageWindowLayout(trading: true);
        return true;
    }

    public void SetQuantity(int quantity)
    {
        if (quantity > Controls.QuantitySlider.MaxRange)
            quantity = Controls.QuantitySlider.MaxRange;
        else if (quantity < Controls.QuantitySlider.MinRange)
            quantity = Controls.QuantitySlider.MinRange;
        string digits = quantity.ToString(CultureInfo.InvariantCulture);
        StringBuilder text = new();
        for (int digitIndex = digits.Length - 1, count = 0; digitIndex >= 0; digitIndex--)
        {
            text.Insert(0, digits[digitIndex]);
            if (++count == 3 && digitIndex != 0)
            {
                text.Insert(0, ',');
                count = 0;
            }
        }
        Controls.QuantityText.ReplaceText(text.ToString());
        Quantity = quantity;
    }

    public void SetMode(TradeMode mode)
    {
        bool typed = mode == TradeMode.QuantityTyped;
        if (typed)
            mode = TradeMode.Quantity;
        MiddleMode = mode;
        switch (mode)
        {
            case TradeMode.None:
                Controls.TitleFrame.Hide();
                Controls.TitleArrow.Hide();
                Controls.TitleText.Hide();
                Controls.QuantityItemLine.Hide();
                Controls.QuantityTitle.Hide();
                Controls.QuantityFrame.Hide();
                Controls.QuantityAccept.Hide();
                Controls.QuantityReject.Hide();
                Controls.QuantityText.Hide();
                Controls.QuantitySlider.Hide();
                Controls.PlayerOfferList.Hide();
                Controls.AcceptTradeButton.Hide();
                Controls.AcceptTradeText.Hide();
                break;

            case TradeMode.Offers:
                Controls.TitleFrame.Hide();
                Controls.TitleArrow.Show();
                Controls.TitleText.Show();
                Controls.QuantityItemLine.Hide();
                Controls.QuantityTitle.Hide();
                Controls.QuantityFrame.Hide();
                Controls.QuantityAccept.Hide();
                Controls.QuantityReject.Hide();
                Controls.QuantityText.Hide();
                Controls.QuantitySlider.Hide();
                Controls.PlayerOfferList.Show();
                Controls.PlayerOfferList.Refresh();
                Controls.AcceptTradeButton.Show();
                Controls.AcceptTradeText.Show();
                break;

            case TradeMode.Quantity:
            {
                Controls.PlayerOfferList.Hide();
                Controls.AcceptTradeButton.Hide();
                Controls.AcceptTradeText.Hide();
                Controls.TitleFrame.Hide();
                Controls.TitleArrow.Show();
                Controls.TitleText.Show();
                Controls.QuantityItemLine.SetItem(RequiredPickedItem);
                Controls.QuantityItemLine.Show();
                Controls.QuantityTitle.Show();
                Controls.QuantityFrame.Show();
                Controls.QuantityAccept.Show();
                Controls.QuantityReject.Show();
                Controls.QuantityText.Show();
                Controls.QuantitySlider.Show();
                bool fromPlayer = RequiredPickedLine.Owner == Controls.PlayerInventoryList;
                int movableCount;
                if (fromPlayer)
                {
                    EquipmentItem item = RequiredPickedItem.Clone();
                    item.SetCount(1);
                    double unitVolume = item.GetCargoSpaceOccupied();
                    double room = OtherHoldSize != 0.0 ? OtherHoldSize - OtherCargo : 1000.0;
                    ArchetypeId archetypeId = item.GetArchetypeId();
                    if (archetypeId == RepairItems.BatteriesId)
                        movableCount = OtherBatteryLimit - OtherBatteries - BatteriesOffered;
                    else if (archetypeId == RepairItems.NanobotsId)
                        movableCount = OtherNanobotLimit - OtherNanobots - NanobotsOffered;
                    else if (OwnShip != null && OwnShip.GetAmmoCapacityRemaining(archetypeId) > -1)
                    {
                        int offeredCount = 0;
                        EquipmentItem? alreadyOffered = Controls.PlayerOfferList.Items.FindMatchingCargo(archetypeId, 1, 1.0f);
                        if (alreadyOffered != null)
                            offeredCount = alreadyOffered.GetCount();
                        movableCount = OtherShip != null ? OtherShip.GetAmmoCapacityRemaining(archetypeId) - offeredCount :
                            RequiredPickedItem.GetCount();
                    }
                    else
                        movableCount = unitVolume != 0.0 ? DoubleToInt(room / unitVolume) : RequiredPickedItem.GetCount();
                    if (movableCount < 0)
                        movableCount = 0;
                }
                else
                    movableCount = RequiredPickedItem.GetCount();
                Controls.QuantitySlider.MinRange = 0;
                EquipmentItem picked = RequiredPickedItem;
                Controls.QuantitySlider.MaxRange = picked.GetCount() < movableCount ? picked.GetCount() : movableCount;
                if (fromPlayer && picked.GetCount() == 1)
                    Controls.QuantitySlider.Hide();
                if (typed)
                {
                    if (Controls.QuantitySlider.ScrollPosition > movableCount)
                        Messaging.Say(InsufficientCargoSpaceLine());
                }
                else
                    DigitTyped = false;
                Controls.QuantitySlider.SetScrollPosition(movableCount);
                SetQuantity(movableCount);
                Controls.QuantityTitle.ReplaceTextIds(fromPlayer ? IdsGive : IdsTake);
                if (movableCount < 1)
                {
                    Messaging.Say(InsufficientCargoSpaceLine());
                    DropPick(picked);
                }
                break;
            }
        }
    }

    private void DropPick(EquipmentItem? item)
    {
        TradeEquipmentList side = Require(RequiredPickedLine.Owner);
        if (item != null)
            item.Selected = false;
        PickedLine = null;
        PickedItem = null;
        side.Refresh();
        SetMode(TradeMode.Offers);
    }

    private void UpdateCargo()
    {
        ClientGameObject? @object = ObjectDatabase.FindById(OtherShipId, ObjectKind.Ship);
        if (@object != null)
        {
            Ship ship = ((ClientShip)@object).CommonShip();
            OtherCargo = OtherHoldSize - ship.GetCargoHoldRemaining() - Controls.OtherOfferList.CargoSpaceOccupied + Controls.PlayerOfferList.CargoSpaceOccupied;
        }
        PlayerCargo = Player.GetCargoSpaceOccupied() - Controls.PlayerOfferList.CargoSpaceOccupied + Controls.OtherOfferList.CargoSpaceOccupied;
    }

    public void AddOtherItem(EquipmentItem item)
    {
        if (_controls != null)
        {
            Controls.OtherOfferList.AddItem(item);
            UpdateCargo();
        }
        if (MiddleMode == TradeMode.Quantity)
            SetMode(TradeMode.QuantityTyped);
    }

    public void RemoveOtherItem(EquipmentItem item)
    {
        if (_controls != null)
        {
            EquipmentItem? remainingItem = Controls.OtherOfferList.RemoveItem(item.GetId(), item.GetCount());
            UpdateCargo();
            if (remainingItem == Controls.OtherOfferList.GetInfocardItem())
            {
                ShowInfocard(Controls.OtherOfferList, false);
                Controls.OtherOfferList.Deselect();
                Controls.OtherOfferList.Refresh();
            }
        }
        if (MiddleMode == TradeMode.Quantity)
            SetMode(TradeMode.QuantityTyped);
    }

    public void SetOtherShip(ObjectId target)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(target, ObjectKind.Ship);
        OtherShipId = target;
        if (@object != null)
        {
            Ship ship = ((ClientShip)@object).CommonShip();
            OtherShip = ship;
            OtherHoldSize = ship.ShipArchetype().HoldSize;
            OtherCargo = OtherHoldSize - ship.GetCargoHoldRemaining();
            Controls.OtherNameText.ReplaceText(ship.GetPilotName());
            OtherNanobotLimit = ship.ShipArchetype().NanobotLimit;
            if (OtherNanobotLimit == -1)
                OtherNanobotLimit = NoLimit;
            OtherNanobots = ship.ShipArchetype().NanobotLimit - ship.GetRepairKitCapacityRemaining();
            OtherBatteryLimit = ship.ShipArchetype().ShieldBatteryLimit;
            if (OtherBatteryLimit == -1)
                OtherBatteryLimit = NoLimit;
            OtherBatteries = ship.ShipArchetype().ShieldBatteryLimit - ship.GetShieldBatteryCapacityRemaining();
        }
    }

    public void ShowOtherAcceptance(bool accept)
    {
        Controls.OtherAcceptText.ReplaceTextIds(accept ? IdsAccepted : IdsNotAccepted);
        Controls.OtherAcceptText.Color = accept ? new Rgba(0, 255, 0, 192) : new Rgba(255, 0, 0, 192);
    }

    public void ShowOwnAcceptance(bool accept)
    {
        Controls.PlayerAcceptText.ReplaceTextIds(accept ? IdsAccepted : IdsNotAccepted);
        Controls.PlayerAcceptText.Color = accept ? new Rgba(0, 255, 0, 192) : new Rgba(255, 0, 0, 192);
    }

    public void SetOtherMoney(uint money)
    {
        Controls.OtherOfferList.SetMoney((int)money);
    }

    public void ShowInfocard(TradeEquipmentList side, bool show)
    {
        CacheString model = new();
        CacheString material = new();
        StringId idsName = StringId.None;
        StringId idsInfo = StringId.None;
        if (show)
            GetItemArt(Require(side.InfocardItem), ref model, ref material, ref idsName, ref idsInfo, true);
        if (side == Controls.PlayerInventoryList || side == Controls.OtherOfferList)
        {
            bool isPlayerSide = side == Controls.PlayerInventoryList;
            StaticControl frame = isPlayerSide ? Controls.PlayerInfocardFrame : Controls.OtherInfocardFrame;
            ButtonControl close = isPlayerSide ? Controls.PlayerInfocardClose : Controls.OtherInfocardClose;
            ShipViewControl view = isPlayerSide ? Controls.PlayerInfocardModel : Controls.OtherInfocardModel;
            TextControl title = isPlayerSide ? Controls.PlayerInfocardTitle : Controls.OtherInfocardTitle;
            RichTextWindow text = isPlayerSide ? Controls.PlayerInfocardText : Controls.OtherInfocardText;
            side.IconsOnly = show;
            side.Refresh();
            frame.SetShown(show);
            close.SetShown(show);
            view.SetShown(show);
            title.SetShown(show);
            if (show)
            {
                view.Load(model, material, false, false);
                title.ReplaceTextIds(idsName);
                RenderDisplayList infocard = new();
                infocard.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.System)));
                RichText.ReadInfocard(idsInfo, infocard);
                text.Clear();
                text.Append(infocard);
                text.Show();
                text.ShowScrollBar(true);
                infocard.Delete();
            }
            else
            {
                text.Hide();
                text.ShowScrollBar(false);
            }
        }
        if (PickedLine != null && PickedLine.Owner == side)
            RequiredPickedItem.Selected = show;
    }

    public override bool OnKey(int key, in WindowKey state)
    {
        bool handled = false;
        if (MiddleMode == TradeMode.Quantity && (state.Released || state.Down))
        {
            if (key == VirtualKeys.Back)
            {
                if (state.Released)
                    Quantity /= 10;
                handled = true;
            }
            else if (key >= '0' && key <= '9')
            {
                handled = true;
                if (state.Released)
                {
                    if (!DigitTyped)
                        Quantity = 0;
                    int amount = Quantity * 10 + key - '0';
                    if (amount >= Controls.QuantitySlider.MinRange && amount <= Controls.QuantitySlider.MaxRange)
                        Quantity = amount;
                }
            }
            DigitTyped = true;
            if (handled)
            {
                Controls.QuantitySlider.SetScrollPosition(Quantity);
                SetQuantity(Quantity);
            }
        }
        return handled;
    }

    public void CloseTrade()
    {
        if (HudStatusWasOpen && HudStatus.Instance != null && !HudStatus.Instance.IsOpen)
            HudStatus.Instance.Toggle();
        if (HudTargetWasOpen && HudTarget.Current != null && !HudTarget.Current.IsOpen)
            HudTarget.Current.Toggle();
        Chat.SetMessageWindowLayout(trading: false);
        WindowManager.SetParent(this, null);
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
            {
                WindowControl? control = sender;
                if (control == Controls.CloseButton)
                {
                    ClientMain.Server.TerminateTrade(Player.ClientId, TradeResult.Stopped);
                    Controls.CloseButton.Active = false;
                }
                else if (control == Controls.PlayerInfocardClose)
                {
                    ShowInfocard(Controls.PlayerInventoryList, false);
                    Controls.PlayerInventoryList.Deselect();
                    Controls.PlayerInventoryList.Refresh();
                }
                else if (control == Controls.OtherInfocardClose)
                {
                    ShowInfocard(Controls.OtherOfferList, false);
                    Controls.OtherOfferList.Deselect();
                    Controls.OtherOfferList.Refresh();
                }
                else if (control == Controls.QuantityAccept)
                {
                    EquipmentItem? item = RequiredPickedItem;
                    int amount = Controls.QuantitySlider.ScrollPosition;
                    if (item.ArchetypeId == ArchetypeId.None)
                    {
                        if (RequiredPickedLine.Owner == Controls.PlayerOfferList)
                        {
                            if (amount < item.Count)
                            {
                                int returnedAmount = item.Count - amount;
                                if (Controls.PlayerOfferList.AddMoney(-returnedAmount) == 0)
                                    item = null;
                                Controls.PlayerInventoryList.AddMoney(returnedAmount);
                                ClientMain.Server.SetTradeMoney(Player.ClientId, (uint)Controls.PlayerOfferList.Money.Count);
                            }
                        }
                        else if (amount != 0)
                        {
                            ClientMain.Server.SetTradeMoney(Player.ClientId, (uint)(Controls.PlayerOfferList.Money.Count + amount));
                            Controls.PlayerOfferList.AddMoney(amount);
                            if (Controls.PlayerInventoryList.AddMoney(-amount) == 0)
                                item = null;
                        }
                    }
                    else if (RequiredPickedLine.Owner == Controls.PlayerOfferList)
                    {
                        if (amount < item.Count)
                        {
                            EquipmentItem returnedItem = RequiredPickedItem.Clone();
                            int returnedCount = returnedItem.Count - amount;
                            if (returnedItem.ArchetypeId == RepairItems.BatteriesId)
                                BatteriesOffered = amount;
                            else if (returnedItem.ArchetypeId == RepairItems.NanobotsId)
                                NanobotsOffered = amount;
                            if (returnedCount > 0)
                            {
                                returnedItem.SetCount(returnedCount);
                                ClientMain.Server.RemoveTradeEquipment(Player.ClientId, returnedItem);
                                item = Controls.PlayerOfferList.RemoveItem(returnedItem.Id, returnedItem.Count);
                                Controls.PlayerInventoryList.AddItem(returnedItem);
                                UpdateCargo();
                            }
                        }
                    }
                    else if (amount != 0)
                    {
                        EquipmentItem offeredItem = RequiredPickedItem.Clone();
                        offeredItem.SetCount(amount);
                        ClientMain.Server.AddTradeEquipment(Player.ClientId, offeredItem);
                        if (offeredItem.ArchetypeId == RepairItems.BatteriesId)
                            BatteriesOffered += amount;
                        else if (offeredItem.ArchetypeId == RepairItems.NanobotsId)
                            NanobotsOffered += amount;
                        Controls.PlayerOfferList.AddItem(offeredItem);
                        item = Controls.PlayerInventoryList.RemoveItem(offeredItem.Id, offeredItem.Count);
                        UpdateCargo();
                    }
                    DropPick(item);
                }
                else if (control == Controls.QuantityReject)
                    DropPick(PickedItem);
                else if (control == Controls.AcceptTradeButton)
                {
                    ShowOwnAcceptance(true);
                    ClientMain.Server.AcceptTrade(Player.ClientId, true);
                }
                else
                {
                    TradeEquipmentListLine? line = (TradeEquipmentListLine?)Require(control).UserObject;
                    if (line != null && line.Shown)
                    {
                        TradeEquipmentList? side = line.Owner;
                        if (control == line.InfocardButton || (side != null && side.IconsOnly))
                        {
                            EquipmentItem? lineItem = line.Item;
                            side = Require(line.Owner);
                            side.Deselect();
                            if (lineItem != null)
                            {
                                side.InfocardItem = lineItem;
                                lineItem.Selected = true;
                            }
                            ShowInfocard(side, true);
                            side.Refresh();
                        }
                        else if (side != null && side != Controls.OtherOfferList && line.Item != PickedItem)
                        {
                            if (PickedItem != null)
                                PickedItem.Selected = false;
                            PickedLine = line;
                            PickedItem = line.Item;
                            RequiredPickedItem.Selected = true;
                            side.Refresh();
                            SetMode(TradeMode.Quantity);
                        }
                    }
                }
                break;
            }

            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
            {
                WindowControl control = Require(sender);
                TradeEquipmentListLine? line = (TradeEquipmentListLine?)control.UserObject;
                if (line != null && control != line.InfocardButton)
                {
                    bool enter = message == ControlNotification.MouseEnter;
                    bool inside = ((ButtonControl)control).Inside;
                    line.IconFrame.Inside = inside;
                    line.InfoFrame.Inside = inside;
                    line.IconFrame.Hover = enter;
                    line.InfoFrame.Hover = enter;
                    if (line.IconFrame.Selected)
                        line.SetZOrder(2);
                    else
                        line.SetZOrder(enter ? 1u : 0u);
                }
                break;
            }

            case ControlNotification.ScrollChanged:
                if (sender == Controls.QuantitySlider)
                {
                    if (Quantity != value)
                        SetQuantity(value);
                }
                else
                {
                    TradeEquipmentList? side = (TradeEquipmentList?)Require(sender).UserObject;
                    if (side != null && side.FirstShownItem != value)
                    {
                        side.FirstShownItem = value;
                        side.Refresh();
                    }
                }
                break;
        }
        return false;
    }

    public virtual bool Handle(UserCommand @event)
    {
        return true;
    }

    private sealed class ControlSet
    {
        public readonly StaticControl TitleFrame;
        public readonly StaticControl TitleArrow;
        public readonly TextControl TitleText;
        public readonly TextControl PlayerNameText;
        public readonly TextControl OtherNameText;
        public readonly TextControl PlayerAcceptText;
        public readonly TextControl OtherAcceptText;
        public readonly StaticControl PlayerCargoBar;
        public readonly StaticControl OtherCargoBar;
        public readonly TradeEquipmentListLine QuantityItemLine;
        public readonly TextControl QuantityTitle;
        public readonly StaticControl QuantityFrame;
        public readonly TextControl QuantityText;
        public readonly ButtonControl QuantityAccept;
        public readonly ButtonControl QuantityReject;
        public readonly ScrollControl QuantitySlider;
        public readonly ButtonControl AcceptTradeButton;
        public readonly TextControl AcceptTradeText;
        public readonly StaticControl PlayerInfocardFrame;
        public readonly ButtonControl PlayerInfocardClose;
        public readonly ShipViewControl PlayerInfocardModel;
        public readonly TextControl PlayerInfocardTitle;
        public readonly RichTextWindow PlayerInfocardText;
        public readonly StaticControl OtherInfocardFrame;
        public readonly ButtonControl OtherInfocardClose;
        public readonly ShipViewControl OtherInfocardModel;
        public readonly TextControl OtherInfocardTitle;
        public readonly RichTextWindow OtherInfocardText;
        public readonly ButtonControl CloseButton;
        public readonly TradeEquipmentList OtherOfferList;
        public readonly TradeEquipmentList PlayerInventoryList;
        public readonly TradeEquipmentList PlayerOfferList;

        public ControlSet(NeuroNetTrade window)
        {
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);

            TitleFrame = window.CreateStatic(new ControlName("TitleFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_tradetitlebox.3db",
                zero, "hp_title_frame", zero, true, true, true, false, false, false, 0);
            TitleFrame.Hide();
            TitleArrow = window.CreateStatic(new ControlName("TitleArrow").ToString(),
                "Interface\\multiplayer\\trade\\TRADE_transactiondirection.3db", zero, "hp_title_arrow", zero, true, true,
                false, true, false, false, 0);
            TitleText = window.CreateText(new ControlName("TitleText").ToString(), "PageHeader", zero, "hp_title_text", 0.172f, 0.051f, IdsTradeTitle, TextAlignment.Center, StringId.None, false);
            PlayerNameText = window.CreateText(new ControlName("PlayerName").ToString(), "TradePlayerName", zero, "hp_player_name", 0.415f, 0.039f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            OtherNameText = window.CreateText(new ControlName("TargetName").ToString(), "TradePlayerName", zero, "hp_target_name", 0.415f, 0.039f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            PlayerNameText.ReplaceText(Player.Name);
            OtherNameText.ReplaceText("Target Name");
            PlayerAcceptText = window.CreateText(new ControlName("PlayerAcceptedText").ToString(), "SubHeader", zero, "hp_player_accepted", 0.415f,
                0.029f, StringId.None, TextAlignment.Center, StringId.None, false);
            OtherAcceptText = window.CreateText(new ControlName("TargetAcceptedText").ToString(), "SubHeader", zero, "hp_target_accepted", 0.415f,
                0.029f, StringId.None, TextAlignment.Center, StringId.None, false);

            PlayerCargoBar = window.CreateStatic(new ControlName("PlayerCargoBarFull").ToString(),
                "Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_player_cargo_capacity", zero, true, true,
                false, true, false, false, 0);
            PlayerCargoBar.Size.Set(PlayerCargoBar.Object);
            PlayerCargoBar.MeshColor = new Rgba(255, 0, 0, 192);
            PlayerCargoBar.WireColor = new Rgba(255, 0, 0, 192);
            window.CreateText(new ControlName("PlayerCargoText").ToString(), "SubHeader", zero, "hp_player_cargo_text",
                PlayerCargoBar.Size.X * 2.0f, 0.051f, IdsCargo, TextAlignment.Center, StringId.None, false);
            window.CreateStatic(new ControlName("PlayerCargoBarFull").ToString(),
                "Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_player_cargo_capacity", zero, true, true,
                false, true, false, false, 0);
            PlayerCargoBar.Hide();
            OtherCargoBar = window.CreateStatic(new ControlName("TargetCargoBarFull").ToString(),
                "Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_target_cargo_capacity", zero, true, true,
                false, true, false, false, 0);
            OtherCargoBar.Size.Set(OtherCargoBar.Object);
            OtherCargoBar.MeshColor = new Rgba(255, 0, 0, 192);
            OtherCargoBar.WireColor = new Rgba(255, 0, 0, 192);
            OtherCargoBar.Hide();
            window.CreateText(new ControlName("TargetCargoText").ToString(), "SubHeader", zero, "hp_traget_cargo_text",
                OtherCargoBar.Size.X * 2.0f, 0.051f, IdsCargo, TextAlignment.Center, StringId.None, false);
            window.CreateStatic(new ControlName("TargetCargoBarFull").ToString(),
                "Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_target_cargo_capacity", zero, true, true,
                false, true, false, false, 0);

            Transform centerListTransform = Transform.Identity;
            window.GetHardpointTransform("hp_center_inventory_list", ref centerListTransform);
            QuantityItemLine = new TradeEquipmentListLine(null, window, centerListTransform.Translation + new Vector(0.015f, -0.032f, 0.0f));
            QuantityTitle = window.CreateText(new ControlName("QuantTitTxt").ToString(), "ItemName", zero, "hp_quantity_title", 0.415f, 0.051f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            QuantityFrame = window.CreateStatic(new ControlName("QuantFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_quantitybox.3db",
                zero, "hp_quantity_number_frame", zero, true, true, true, false, false, false, 0);
            QuantityFrame.Size.Set(QuantityFrame.Object);
            QuantityText = window.CreateText(new ControlName("QuantText").ToString(), "ItemName", new Vector(0.0f, 0.01f, 0.0f),
                "hp_quantity_number_frame", QuantityFrame.Size.X * 2.0f, QuantityFrame.Size.Y, StringId.None, TextAlignment.Center, StringId.None, false);
            QuantityAccept = window.CreateButtonControl(new ControlName("QuantAccept").ToString(),
                "interface\\multiplayer\\trade\\TRADE_executetransaction.3db",
                "interface\\multiplayer\\trade\\TRADE_executetransaction.3db", null, null, zero, "hp_center_add_accept",
                zero, false, false, StringId.None, StringId.None, UserCommand.None);
            QuantityAccept.Size.Set(QuantityAccept.Object);
            QuantityReject = window.CreateButtonControl(new ControlName("QuantReject").ToString(),
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_center_add_cancel",
                zero, false, false, StringId.None, StringId.None, UserCommand.None);
            QuantityReject.Size.Set(QuantityReject.Object);
            QuantitySlider = window.CreateScrollControl(new ControlName("QuantScrollBar").ToString(),
                "interface\\multiplayer\\trade\\TRADE_quantityscrollbar.3db", zero, "hp_center_quantity_bar", zero, true,
                "interface\\multiplayer\\trade\\TRADE_rightarrow.3db", zero, "hp_center_quantity_right", zero, false,
                "interface\\multiplayer\\trade\\TRADE_leftarrow.3db", zero, "hp_center_quantity_left", zero, false,
                "interface\\multiplayer\\trade\\TRADE_quantityscrollhandle.3db", zero, zero, "hp_center_quantity_thumb_left",
                "hp_center_quantity_thumb_right", zero, false, 0, 100, 1, false);
            QuantitySlider.BackMouse.Set(QuantitySlider.BackMesh);
            QuantitySlider.NextButtonMouse.Set(QuantitySlider.NextButtonMesh);
            QuantitySlider.PreviousButtonMouse.Set(QuantitySlider.PreviousButtonMesh);
            QuantitySlider.ThumbMouse.Set(QuantitySlider.ThumbMesh);
            AcceptTradeButton = window.CreateButtonControl(new ControlName("AcceptTradeFrame").ToString(),
                "interface\\multiplayer\\trade\\TRADE_accepttradebox.3db",
                "interface\\multiplayer\\trade\\TRADE_accepttradebox.3db", null, null, zero, "hp_center_trade_accept",
                zero, true, false, StringId.None, StringId.None, UserCommand.None);
            AcceptTradeButton.Size.Set(AcceptTradeButton.Object);
            AcceptTradeText = window.CreateText(new ControlName("AcceptTradeText").ToString(), "ButtonText", zero, "hp_center_trade_accept",
                AcceptTradeButton.Size.X * 2.0f, AcceptTradeButton.Size.Y * 2.0f, IdsAcceptTrade, TextAlignment.Center, StringId.None, false);

            PlayerInfocardFrame = window.CreateStatic(new ControlName("PICFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
                new Vector(0.002f, -0.007f, 0.0f), "hp_player_infocard_center", zero, false, true, true, false, false, false, 0);
            PlayerInfocardFrame.Hide();
            PlayerInfocardClose = window.CreateButtonControl(new ControlName("PICClose").ToString(),
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_player_infocard_close",
                zero, false, false, StringId.None, StringId.None, UserCommand.None);
            PlayerInfocardClose.Size.Set(PlayerInfocardClose.Object);
            PlayerInfocardClose.Hide();
            PlayerInfocardModel = window.CreateShipView(new ControlName("PICModel").ToString(), new Vector(0.0f, 0.0f, 30.0f), zero,
                new Vector(0.0f, 270.0f, 0.0f), new Vector(0.13f, -0.047f, 0.0f), "hp_player_infocard_model", new Rgba(0, 0, 0, 0), new Rgba(0, 0, 0, 0));
            PlayerInfocardModel.Hide();
            PlayerInfocardTitle = window.CreateText(new ControlName("PICTitle").ToString(), "SubHeader", new Vector(0.095f, 0.0125f, 0.0f),
                "hp_player_infocard_itemname", 0.255f, 0.01f, StringId.None, TextAlignment.Near, StringId.None, false);
            PlayerInfocardTitle.Hide();
            PlayerInfocardText = PlayerInfocardFrame.MakeChild<RichTextWindow>(new ControlName("PICInfo").ToString(), "RichTextWin");
            PlayerInfocardText.SetSize(0.23f, 0.205f);
            PlayerInfocardText.SetPosition(new Vector(-0.124f, 0.0325f, 0.0f));
            PlayerInfocardText.Hide();

            OtherInfocardFrame = window.CreateStatic(new ControlName("TICFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
                new Vector(0.01f, -0.007f, 0.0f), "hp_target_infocard_center", zero, false, true, true, false, false, false, 0);
            OtherInfocardFrame.Hide();
            OtherInfocardClose = window.CreateButtonControl(new ControlName("TICClose").ToString(),
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, new Vector(0.01f, 0.0f, 0.0f),
                "hp_target_infocard_close", zero, false, false, StringId.None, StringId.None, UserCommand.None);
            OtherInfocardClose.Size.Set(OtherInfocardClose.Object);
            OtherInfocardClose.Hide();
            OtherInfocardModel = window.CreateShipView(new ControlName("TICModel").ToString(), new Vector(0.0f, 0.0f, 30.0f), new Vector(0.01f, 0.0f, 0.0f),
                new Vector(0.0f, 270.0f, 0.0f), new Vector(0.13f, -0.047f, 0.0f), "hp_target_infocard_model", new Rgba(0, 0, 0, 0), new Rgba(0, 0, 0, 0));
            OtherInfocardModel.Hide();
            OtherInfocardTitle = window.CreateText(new ControlName("TICTitle").ToString(), "SubHeader", new Vector(0.105f, 0.0125f, 0.0f),
                "hp_target_infocard_itemname", 0.255f, 0.01f, StringId.None, TextAlignment.Near, StringId.None, false);
            OtherInfocardTitle.Hide();
            OtherInfocardText = OtherInfocardFrame.MakeChild<RichTextWindow>(new ControlName("TICInfo").ToString(), "RichTextWin");
            OtherInfocardText.SetSize(0.23f, 0.205f);
            OtherInfocardText.SetPosition(new Vector(-0.117f, 0.0325f, 0.0f));
            OtherInfocardText.Hide();

            CloseButton = window.CreateButtonControl(new ControlName("TradeClose").ToString(),
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
                "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_tradecancel", zero,
                false, false, StringId.None, StringId.None, UserCommand.None);
            CloseButton.Size.Set(CloseButton.Object);
            OtherOfferList = new TradeEquipmentList(window, "hp_target_inventory_list", "hp_target_scroll_bar", "hp_target_scroll_up",
                "hp_target_scroll_down", "hp_target_thumb_top", "hp_target_thumb_bottom", true, false);
            PlayerInventoryList = new TradeEquipmentList(window, "hp_player_inventory_list", "hp_player_scroll_bar", "hp_player_scroll_up",
                "hp_player_scroll_down", "hp_player_scroll_thumb_top", "hp_player_scroll_thumb_bottom", true, true);
            PlayerInventoryList.FillFromPlayer();
            PlayerOfferList = new TradeEquipmentList(window, "hp_center_inventory_list", "hp_center_scroll_bar", "hp_center_scroll_up",
                "hp_center_scroll_down", "hp_center_thumb_top", "hp_center_thumb_down", false, true);
        }
    }

    internal static uint s_insufficientCargoSpaceLine;
    internal static bool s_insufficientCargoSpaceLineInitialized;
    internal const int NoLimit = 50000000;
    internal const StringId IdsTradeTitle = (StringId)0x754;
    internal const StringId IdsCargo = (StringId)0x755;
    internal const StringId IdsAcceptTrade = (StringId)0x756;
    internal const StringId IdsGive = (StringId)0x757;
    internal const StringId IdsTake = (StringId)0x758;
    internal const StringId IdsAccepted = (StringId)0x759;
    internal const StringId IdsNotAccepted = (StringId)0x75A;

    internal static uint InsufficientCargoSpaceLine()
    {
        if (!s_insufficientCargoSpaceLineInitialized)
        {
            s_insufficientCargoSpaceLine = NicknameId.Create("insufficient_cargo_space");
            s_insufficientCargoSpaceLineInitialized = true;
        }
        return s_insufficientCargoSpaceLine;
    }

    internal static bool s_cursorShown = true;
    internal static float s_secondsSinceCursorBlink = 0.0f;
    internal static int s_controlCount = 0;

    public class ControlName
    {
        public ControlName(string? kind)
        {
            Text = $"{kind}-{s_controlCount:D6}";
            s_controlCount++;
        }

        public new string? ToString()
        {
            return Text;
        }

        public string Text = "";
    }

    internal static void GetItemArt(EquipmentItem item, ref CacheString model, ref CacheString material, ref StringId idsName, ref StringId idsInfo, bool shop)
    {
        GoodInfo? good = GoodList.FindByArchetype(item.GetArchetypeId());
        model.Clear();
        material.Clear();
        Archetype.Equipment? equipment = Archetype.GetEquipment(item.GetArchetypeId());
        if (good != null)
        {
            if (good.ItemIcon.Value != null && !shop)
                model = good.ItemIcon;
            else
            {
                model = good.ShopArchetype;
                if (good.MaterialLibrary.Value != null)
                    material = good.MaterialLibrary;
                else if (equipment != null)
                {
                    ArchetypeClient.Root? clientArchetype = (ArchetypeClient.Root?)equipment.ClientObject;
                    if (clientArchetype != null && clientArchetype.MaterialLibraries.Count != 0)
                        material = clientArchetype.MaterialLibraries[0].File;
                }
            }
            idsName = good.IdsName;
            idsInfo = good.IdsInfo;
        }
        else if (equipment != null)
        {
            model = equipment.ArchetypeFile;
            ArchetypeClient.Root? clientArchetype = (ArchetypeClient.Root?)equipment.ClientObject;
            if (clientArchetype != null && clientArchetype.MaterialLibraries.Count != 0)
                material = clientArchetype.MaterialLibraries[0].File;
            idsName = equipment.IdsName;
            idsInfo = equipment.IdsInfo;
        }
    }

    internal static void BlinkCursor(TextControl text)
    {
        s_secondsSinceCursorBlink += (float)FrameTiming.GetDelta();
        if (s_secondsSinceCursorBlink > 0.5f)
        {
            s_secondsSinceCursorBlink = 0.0f;
            s_cursorShown = !s_cursorShown;
        }
        string content = text.Block.Text.RequiredText;
        int lastIndex = content.Length - 1;
        if (lastIndex >= 0 && (content[lastIndex] == '|') != s_cursorShown)
        {
            WString newText = new();
            if (s_cursorShown)
            {
                newText.CopyFrom(content);
                newText.Append("|");
            }
            else
                newText.Assign(content, (uint)lastIndex);
            text.SetText(newText.ToString());
            newText.Delete();
        }
    }

    internal static void DrawCargoFill(StaticControl bar, double fill)
    {
        if (fill > 1.0)
            fill = 1.0;
        bar.CustomColors = true;
        ref readonly WindowSize size = ref bar.Size;
        float fillEdgeX = (float)(size.X * fill * 2.0 - size.X);
        RenderHost.Pipeline.SetZEnable(true);
        RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.Always);
        RenderHost.Pipeline.SetZWriteEnable(true);
        Liberty.Engine.Mathematics.Transform barTransform = EngineHost.Engine.GetTransform(bar.Object.Instance);
        OpenGl.WorldTransform(null, barTransform);
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceColor);
        OpenGl.Color4ub(0, 0, 0, 10);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.Vertex3f(size.X, size.Y, 0.0f);
        OpenGl.Vertex3f(size.X, -size.Y, 0.0f);
        OpenGl.Vertex3f(fillEdgeX, -size.Y, 0.0f);
        OpenGl.Vertex3f(fillEdgeX, size.Y, 0.0f);
        OpenGl.End();
        RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.LessEqual);
        RenderHost.Renderer.RenderInstance(WindowManager.Camera, bar.Object.Instance, 1.0f, default, null, null);
        OpenGl.Disable(GlCapability.Blend);
    }
}
