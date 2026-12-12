using System.Globalization;
using System.Text;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetTrade : WindowControl, Event.IHandler
{
    public TradeEquipmentList? OtherOfferList;
    public TradeEquipmentList? PlayerOfferList;
    public TradeEquipmentList? PlayerInventoryList;
    public TradeEquipmentListLine? QuantityItemLine;
    public ButtonControl? CloseButton;
    public TextControl? QuantityTitle;
    public ScrollControl? QuantitySlider;
    public StaticControl? QuantityFrame;
    public ButtonControl? QuantityAccept;
    public ButtonControl? QuantityReject;
    public TextControl? QuantityText;
    public bool DigitTyped;
    public int Quantity;
    public StaticControl? PlayerInfocardFrame;
    public ButtonControl? PlayerInfocardClose;
    public ShipViewControl? PlayerInfocardModel;
    public TextControl? PlayerInfocardTitle;
    public RichTextWindow? PlayerInfocardText;
    public StaticControl? OtherInfocardFrame;
    public ButtonControl? OtherInfocardClose;
    public ShipViewControl? OtherInfocardModel;
    public TextControl? OtherInfocardTitle;
    public RichTextWindow? OtherInfocardText;
    public int MiddleMode;
    public TextControl? PlayerNameText;
    public TextControl? OtherNameText;
    public StaticControl? TitleFrame;
    public StaticControl? TitleArrow;
    public TextControl? TitleText;
    public StaticControl? PlayerCargoBar;
    public double PlayerCargo;
    public StaticControl? OtherCargoBar;
    public double OtherCargo;
    public double OtherHoldSize;
    public int OtherNanobots;
    public int OtherNanobotLimit;
    public int OtherBatteries;
    public int OtherBatteryLimit;
    public int NanobotsOffered;
    public int BatteriesOffered;
    public TextControl? PlayerAcceptText;
    public TextControl? OtherAcceptText;
    public ButtonControl? AcceptTradeButton;
    public TextControl? AcceptTradeText;
    public TradeEquipmentListLine? PickedLine;
    public EquipmentItem? PickedItem;
    public int OtherShipId;
    public bool HudTargetWasOpen;
    public bool HudStatusWasOpen;
    public Ship? OwnShip;
    public Ship? OtherShip;

    public static NeuroNetTrade? OpenWindow;
    public const int ModeNone = 1;
    public const int ModeOffers = 2;
    public const int ModeQuantity = 3;
    public const int ModeQuantityTyped = 4;

    public NeuroNetTrade()
    {
        OtherShipId = -1;
        OpenWindow = this;
    }

    protected override void Destruct()
    {
        QuantityItemLine?.Delete();
        QuantityItemLine = null;
        OtherOfferList?.Delete();
        OtherOfferList = null;
        PlayerOfferList?.Delete();
        PlayerOfferList = null;
        PlayerInventoryList?.Delete();
        PlayerInventoryList = null;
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
        BlinkCursor(QuantityText);
        base.Draw();
        if (PlayerCargoBar != null)
            DrawCargoFill(PlayerCargoBar, PlayerCargo > 0.00001 ? PlayerCargo / Player.GetCargoCapacity() : 0.0);
        if (OtherCargoBar != null)
            DrawCargoFill(OtherCargoBar, OtherCargo > 0.00001 ? OtherCargo / OtherHoldSize : 0.0);
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        if (!base.Setup(parent, argument))
            return false;
        Ship? ship = Ship.Cast(Space.GetPlayer());
        OwnShip = ship;
        PlayerCargo = Player.GetCargoSpaceOccupied();
        Offset = new Vector(0.0f, -0.257f, 0.0f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        SetModel("interface\\multiplayer\\trade\\TRADE_background.cmp", null);
        Size.Set(Object);

        TitleFrame = CreateStatic(new ControlName("TitleFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_tradetitlebox.3db",
            zero, "hp_title_frame", zero, true, true, true, false, false, false, 0);
        TitleFrame!.Hide();
        TitleArrow = CreateStatic(new ControlName("TitleArrow").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_transactiondirection.3db", zero, "hp_title_arrow", zero, true, true,
            false, true, false, false, 0);
        TitleText = CreateText(new ControlName("TitleText").ToString(), "PageHeader", zero, "hp_title_text", 0.172f, 0.051f, (int)IdsTradeTitle, 1, 0, false);
        PlayerNameText = CreateText(new ControlName("PlayerName").ToString(), "TradePlayerName", zero, "hp_player_name", 0.415f, 0.039f,
            0, 1, 0, false);
        OtherNameText = CreateText(new ControlName("TargetName").ToString(), "TradePlayerName", zero, "hp_target_name", 0.415f, 0.039f,
            0, 1, 0, false);
        PlayerNameText!.ReplaceText(Player.Name);
        OtherNameText!.ReplaceText("Target Name");
        PlayerAcceptText = CreateText(new ControlName("PlayerAcceptedText").ToString(), "SubHeader", zero, "hp_player_accepted", 0.415f,
            0.029f, 0, 1, 0, false);
        OtherAcceptText = CreateText(new ControlName("TargetAcceptedText").ToString(), "SubHeader", zero, "hp_target_accepted", 0.415f,
            0.029f, 0, 1, 0, false);
        ShowOwnAcceptance(false);
        ShowOtherAcceptance(false);

        PlayerCargoBar = CreateStatic(new ControlName("PlayerCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_player_cargo_capacity", zero, true, true,
            false, true, false, false, 0);
        PlayerCargoBar!.Size.Set(PlayerCargoBar.Object);
        PlayerCargoBar.MeshColor = new Rgba(255, 0, 0, 192);
        PlayerCargoBar.WireColor = new Rgba(255, 0, 0, 192);
        CreateText(new ControlName("PlayerCargoText").ToString(), "SubHeader", zero, "hp_player_cargo_text",
            PlayerCargoBar.Size.X * 2.0f, 0.051f, (int)IdsCargo, 1, 0, false);
        CreateStatic(new ControlName("PlayerCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_player_cargo_capacity", zero, true, true,
            false, true, false, false, 0);
        PlayerCargoBar.Hide();
        OtherCargoBar = CreateStatic(new ControlName("TargetCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_target_cargo_capacity", zero, true, true,
            false, true, false, false, 0);
        OtherCargoBar!.Size.Set(OtherCargoBar.Object);
        OtherCargoBar.MeshColor = new Rgba(255, 0, 0, 192);
        OtherCargoBar.WireColor = new Rgba(255, 0, 0, 192);
        OtherCargoBar.Hide();
        CreateText(new ControlName("TargetCargoText").ToString(), "SubHeader", zero, "hp_traget_cargo_text",
            OtherCargoBar.Size.X * 2.0f, 0.051f, (int)IdsCargo, 1, 0, false);
        CreateStatic(new ControlName("TargetCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_target_cargo_capacity", zero, true, true,
            false, true, false, false, 0);

        Transform centerListTransform = Transform.Identity;
        GetHardpointTransform("hp_center_inventory_list", ref centerListTransform);
        QuantityItemLine = new TradeEquipmentListLine(null, this, centerListTransform.Translation + new Vector(0.015f, -0.032f, 0.0f));
        QuantityTitle = CreateText(new ControlName("QuantTitTxt").ToString(), "ItemName", zero, "hp_quantity_title", 0.415f, 0.051f,
            0, 1, 0, false);
        QuantityFrame = CreateStatic(new ControlName("QuantFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_quantitybox.3db",
            zero, "hp_quantity_number_frame", zero, true, true, true, false, false, false, 0);
        QuantityFrame!.Size.Set(QuantityFrame.Object);
        QuantityText = CreateText(new ControlName("QuantText").ToString(), "ItemName", new Vector(0.0f, 0.01f, 0.0f),
            "hp_quantity_number_frame", QuantityFrame.Size.X * 2.0f, QuantityFrame.Size.Y, 0, 1, 0, false);
        SetQuantity(0);
        QuantityAccept = CreateButtonControl(new ControlName("QuantAccept").ToString(),
            "interface\\multiplayer\\trade\\TRADE_executetransaction.3db",
            "interface\\multiplayer\\trade\\TRADE_executetransaction.3db", null, null, zero, "hp_center_add_accept",
            zero, false, false, 0, 0, 0);
        QuantityAccept!.Size.Set(QuantityAccept.Object);
        QuantityReject = CreateButtonControl(new ControlName("QuantReject").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_center_add_cancel",
            zero, false, false, 0, 0, 0);
        QuantityReject!.Size.Set(QuantityReject.Object);
        QuantitySlider = CreateScrollControl(new ControlName("QuantScrollBar").ToString(),
            "interface\\multiplayer\\trade\\TRADE_quantityscrollbar.3db", zero, "hp_center_quantity_bar", zero, true,
            "interface\\multiplayer\\trade\\TRADE_rightarrow.3db", zero, "hp_center_quantity_right", zero, false,
            "interface\\multiplayer\\trade\\TRADE_leftarrow.3db", zero, "hp_center_quantity_left", zero, false,
            "interface\\multiplayer\\trade\\TRADE_quantityscrollhandle.3db", zero, zero, "hp_center_quantity_thumb_left",
            "hp_center_quantity_thumb_right", zero, false, 0, 100, 1, false);
        QuantitySlider!.BackMouse.Set(QuantitySlider.BackMesh);
        QuantitySlider.NextButtonMouse.Set(QuantitySlider.NextButtonMesh);
        QuantitySlider.PreviousButtonMouse.Set(QuantitySlider.PreviousButtonMesh);
        QuantitySlider.ThumbMouse.Set(QuantitySlider.ThumbMesh);
        AcceptTradeButton = CreateButtonControl(new ControlName("AcceptTradeFrame").ToString(),
            "interface\\multiplayer\\trade\\TRADE_accepttradebox.3db",
            "interface\\multiplayer\\trade\\TRADE_accepttradebox.3db", null, null, zero, "hp_center_trade_accept",
            zero, true, false, 0, 0, 0);
        AcceptTradeButton!.Size.Set(AcceptTradeButton.Object);
        AcceptTradeText = CreateText(new ControlName("AcceptTradeText").ToString(), "ButtonText", zero, "hp_center_trade_accept",
            AcceptTradeButton.Size.X * 2.0f, AcceptTradeButton.Size.Y * 2.0f, (int)IdsAcceptTrade, 1, 0, false);

        PlayerInfocardFrame = CreateStatic(new ControlName("PICFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
            new Vector(0.002f, -0.007f, 0.0f), "hp_player_infocard_center", zero, false, true, true, false, false, false, 0);
        PlayerInfocardFrame!.Hide();
        PlayerInfocardClose = CreateButtonControl(new ControlName("PICClose").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_player_infocard_close",
            zero, false, false, 0, 0, 0);
        PlayerInfocardClose!.Size.Set(PlayerInfocardClose.Object);
        PlayerInfocardClose.Hide();
        PlayerInfocardModel = CreateShipView(new ControlName("PICModel").ToString(), new Vector(0.0f, 0.0f, 30.0f), zero,
            new Vector(0.0f, 270.0f, 0.0f), new Vector(0.13f, -0.047f, 0.0f), "hp_player_infocard_model", new Rgba(0, 0, 0, 0), new Rgba(0, 0, 0, 0));
        PlayerInfocardModel!.Hide();
        PlayerInfocardTitle = CreateText(new ControlName("PICTitle").ToString(), "SubHeader", new Vector(0.095f, 0.0125f, 0.0f),
            "hp_player_infocard_itemname", 0.255f, 0.01f, 0, 0, 0, false);
        PlayerInfocardTitle!.Hide();
        PlayerInfocardText = (RichTextWindow?)WindowManager.CreateWindow(new ControlName("PICInfo").ToString(), "RichTextWin",
            PlayerInfocardFrame, null);
        PlayerInfocardText!.SetSize(0.23f, 0.205f);
        PlayerInfocardText.SetPosition(new Vector(-0.124f, 0.0325f, 0.0f));
        PlayerInfocardText.Hide();

        OtherInfocardFrame = CreateStatic(new ControlName("TICFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
            new Vector(0.01f, -0.007f, 0.0f), "hp_target_infocard_center", zero, false, true, true, false, false, false, 0);
        OtherInfocardFrame!.Hide();
        OtherInfocardClose = CreateButtonControl(new ControlName("TICClose").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, new Vector(0.01f, 0.0f, 0.0f),
            "hp_target_infocard_close", zero, false, false, 0, 0, 0);
        OtherInfocardClose!.Size.Set(OtherInfocardClose.Object);
        OtherInfocardClose.Hide();
        OtherInfocardModel = CreateShipView(new ControlName("TICModel").ToString(), new Vector(0.0f, 0.0f, 30.0f), new Vector(0.01f, 0.0f, 0.0f),
            new Vector(0.0f, 270.0f, 0.0f), new Vector(0.13f, -0.047f, 0.0f), "hp_target_infocard_model", new Rgba(0, 0, 0, 0), new Rgba(0, 0, 0, 0));
        OtherInfocardModel!.Hide();
        OtherInfocardTitle = CreateText(new ControlName("TICTitle").ToString(), "SubHeader", new Vector(0.105f, 0.0125f, 0.0f),
            "hp_target_infocard_itemname", 0.255f, 0.01f, 0, 0, 0, false);
        OtherInfocardTitle!.Hide();
        OtherInfocardText = (RichTextWindow?)WindowManager.CreateWindow(new ControlName("TICInfo").ToString(), "RichTextWin",
            OtherInfocardFrame, null);
        OtherInfocardText!.SetSize(0.23f, 0.205f);
        OtherInfocardText.SetPosition(new Vector(-0.117f, 0.0325f, 0.0f));
        OtherInfocardText.Hide();

        CloseButton = CreateButtonControl(new ControlName("TradeClose").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_tradecancel", zero,
            false, false, 0, 0, 0);
        CloseButton!.Size.Set(CloseButton.Object);
        OtherOfferList = new TradeEquipmentList(this, "hp_target_inventory_list", "hp_target_scroll_bar", "hp_target_scroll_up",
            "hp_target_scroll_down", "hp_target_thumb_top", "hp_target_thumb_bottom", true, false);
        PlayerInventoryList = new TradeEquipmentList(this, "hp_player_inventory_list", "hp_player_scroll_bar", "hp_player_scroll_up",
            "hp_player_scroll_down", "hp_player_scroll_thumb_top", "hp_player_scroll_thumb_bottom", true, true);
        PlayerInventoryList.FillFromPlayer();
        PlayerOfferList = new TradeEquipmentList(this, "hp_center_inventory_list", "hp_center_scroll_bar", "hp_center_scroll_up",
            "hp_center_scroll_down", "hp_center_thumb_top", "hp_center_thumb_down", false, true);
        SetMode(ModeNone);
        SetMode(ModeOffers);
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
        Chat.SetMessageWindowLayout(1);
        return true;
    }

    public void SetQuantity(int quantity)
    {
        if (QuantitySlider != null)
        {
            if (quantity > QuantitySlider.MaxRange)
                quantity = QuantitySlider.MaxRange;
            else if (quantity < QuantitySlider.MinRange)
                quantity = QuantitySlider.MinRange;
        }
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
        QuantityText!.ReplaceText(text.ToString());
        Quantity = quantity;
    }

    public void SetMode(int mode)
    {
        bool typed = mode == ModeQuantityTyped;
        if (typed)
            mode = ModeQuantity;
        MiddleMode = mode;
        switch (mode)
        {
            case ModeNone:
                TitleFrame!.Hide();
                TitleArrow!.Hide();
                TitleText!.Hide();
                QuantityItemLine!.Hide();
                QuantityTitle!.Hide();
                QuantityFrame!.Hide();
                QuantityAccept!.Hide();
                QuantityReject!.Hide();
                QuantityText!.Hide();
                QuantitySlider!.Hide();
                PlayerOfferList!.Hide();
                AcceptTradeButton!.Hide();
                AcceptTradeText!.Hide();
                break;

            case ModeOffers:
                TitleFrame!.Hide();
                TitleArrow!.Show();
                TitleText!.Show();
                QuantityItemLine!.Hide();
                QuantityTitle!.Hide();
                QuantityFrame!.Hide();
                QuantityAccept!.Hide();
                QuantityReject!.Hide();
                QuantityText!.Hide();
                QuantitySlider!.Hide();
                PlayerOfferList!.Show();
                PlayerOfferList.Refresh();
                AcceptTradeButton!.Show();
                AcceptTradeText!.Show();
                break;

            case ModeQuantity:
            {
                PlayerOfferList!.Hide();
                AcceptTradeButton!.Hide();
                AcceptTradeText!.Hide();
                TitleFrame!.Hide();
                TitleArrow!.Show();
                TitleText!.Show();
                QuantityItemLine!.SetItem(PickedItem);
                QuantityItemLine.Show();
                QuantityTitle!.Show();
                QuantityFrame!.Show();
                QuantityAccept!.Show();
                QuantityReject!.Show();
                QuantityText!.Show();
                QuantitySlider!.Show();
                bool fromPlayer = PickedLine!.Owner == PlayerInventoryList;
                int movableCount;
                if (fromPlayer)
                {
                    EquipmentItem item = PickedItem!.Clone();
                    item.SetCount(1);
                    double unitVolume = item.GetCargoSpaceOccupied();
                    double room = OtherHoldSize != 0.0 ? OtherHoldSize - OtherCargo : 1000.0;
                    uint archetypeId = item.GetArchetypeId();
                    if (archetypeId == RepairItems.BatteriesId)
                        movableCount = OtherBatteryLimit - OtherBatteries - BatteriesOffered;
                    else if (archetypeId == RepairItems.NanobotsId)
                        movableCount = OtherNanobotLimit - OtherNanobots - NanobotsOffered;
                    else if (OwnShip != null && OwnShip.GetAmmoCapacityRemaining(archetypeId) > -1)
                    {
                        int offeredCount = 0;
                        EquipmentItem? alreadyOffered = PlayerOfferList.Items.FindMatchingCargo(archetypeId, 1, 1.0f);
                        if (alreadyOffered != null)
                            offeredCount = alreadyOffered.GetCount();
                        movableCount = OtherShip != null ? OtherShip.GetAmmoCapacityRemaining(archetypeId) - offeredCount :
                            PickedItem.GetCount();
                    }
                    else
                        movableCount = unitVolume != 0.0 ? DoubleToInt(room / unitVolume) : PickedItem.GetCount();
                    if (movableCount < 0)
                        movableCount = 0;
                }
                else
                    movableCount = PickedItem!.GetCount();
                QuantitySlider.MinRange = 0;
                QuantitySlider.MaxRange = PickedItem.GetCount() < movableCount ? PickedItem.GetCount() : movableCount;
                if (fromPlayer && PickedItem.GetCount() == 1)
                    QuantitySlider.Hide();
                if (typed)
                {
                    if (QuantitySlider.ScrollPosition > movableCount)
                        Messaging.Say(InsufficientCargoSpaceLine());
                }
                else
                    DigitTyped = false;
                QuantitySlider.SetScrollPosition(movableCount);
                SetQuantity(movableCount);
                QuantityTitle.ReplaceTextIds(fromPlayer ? IdsGive : IdsTake);
                if (movableCount < 1)
                {
                    Messaging.Say(InsufficientCargoSpaceLine());
                    DropPick(PickedItem);
                }
                break;
            }
        }
    }

    private void DropPick(EquipmentItem? item)
    {
        TradeEquipmentList? side = PickedLine!.Owner;
        if (item != null)
            item.Selected = false;
        PickedLine = null;
        PickedItem = null;
        side!.Refresh();
        SetMode(ModeOffers);
    }

    private void UpdateCargo()
    {
        ClientGameObject? @object = ObjectDatabase.FindById((uint)OtherShipId, (int)ObjectKind.Ship);
        if (@object != null)
        {
            Ship? ship = ((ClientShip)@object).GetCommonShip();
            OtherCargo = OtherHoldSize - ship!.GetCargoHoldRemaining() - OtherOfferList!.CargoSpaceOccupied + PlayerOfferList!.CargoSpaceOccupied;
        }
        PlayerCargo = Player.GetCargoSpaceOccupied() - PlayerOfferList!.CargoSpaceOccupied + OtherOfferList!.CargoSpaceOccupied;
    }

    public void AddOtherItem(EquipmentItem item)
    {
        if (OtherOfferList != null)
        {
            OtherOfferList.AddItem(item);
            UpdateCargo();
        }
        if (MiddleMode == ModeQuantity)
            SetMode(ModeQuantityTyped);
    }

    public void RemoveOtherItem(EquipmentItem item)
    {
        if (OtherOfferList != null)
        {
            EquipmentItem? remainingItem = OtherOfferList.RemoveItem(item.GetId(), item.GetCount());
            UpdateCargo();
            if (remainingItem == OtherOfferList.GetInfocardItem())
            {
                ShowInfocard(OtherOfferList, false);
                OtherOfferList.Deselect();
                OtherOfferList.Refresh();
            }
        }
        if (MiddleMode == ModeQuantity)
            SetMode(ModeQuantityTyped);
    }

    public void SetOtherShip(uint target)
    {
        ClientGameObject? @object = ObjectDatabase.FindById(target, (int)ObjectKind.Ship);
        OtherShipId = (int)target;
        if (@object != null)
        {
            Ship? ship = ((ClientShip)@object).GetCommonShip();
            OtherShip = ship;
            OtherHoldSize = ship!.ShipArchetype()!.HoldSize;
            OtherCargo = OtherHoldSize - ship.GetCargoHoldRemaining();
            OtherNameText!.ReplaceText(ship.GetPilotName());
            OtherNanobotLimit = ship.ShipArchetype()!.NanobotLimit;
            if (OtherNanobotLimit == -1)
                OtherNanobotLimit = NoLimit;
            OtherNanobots = ship.ShipArchetype()!.NanobotLimit - ship.GetRepairKitCapacityRemaining();
            OtherBatteryLimit = ship.ShipArchetype()!.ShieldBatteryLimit;
            if (OtherBatteryLimit == -1)
                OtherBatteryLimit = NoLimit;
            OtherBatteries = ship.ShipArchetype()!.ShieldBatteryLimit - ship.GetShieldBatteryCapacityRemaining();
        }
    }

    public void ShowOtherAcceptance(bool accept)
    {
        OtherAcceptText!.ReplaceTextIds(accept ? IdsAccepted : IdsNotAccepted);
        OtherAcceptText.Color = accept ? new Rgba(0, 255, 0, 192) : new Rgba(255, 0, 0, 192);
    }

    public void ShowOwnAcceptance(bool accept)
    {
        PlayerAcceptText!.ReplaceTextIds(accept ? IdsAccepted : IdsNotAccepted);
        PlayerAcceptText.Color = accept ? new Rgba(0, 255, 0, 192) : new Rgba(255, 0, 0, 192);
    }

    public void SetOtherMoney(uint money)
    {
        OtherOfferList!.SetMoney((int)money);
    }

    public void ShowInfocard(TradeEquipmentList? side, bool show)
    {
        CacheString model = new();
        CacheString material = new();
        uint idsName = 0;
        uint idsInfo = 0;
        if (show)
            GetItemArt(side!.GetInfocardItem()!, ref model, ref material, ref idsName, ref idsInfo, true);
        if (side == PlayerInventoryList || side == OtherOfferList)
        {
            bool isPlayerSide = side == PlayerInventoryList;
            StaticControl? frame = isPlayerSide ? PlayerInfocardFrame : OtherInfocardFrame;
            ButtonControl? close = isPlayerSide ? PlayerInfocardClose : OtherInfocardClose;
            ShipViewControl? view = isPlayerSide ? PlayerInfocardModel : OtherInfocardModel;
            TextControl? title = isPlayerSide ? PlayerInfocardTitle : OtherInfocardTitle;
            RichTextWindow? text = isPlayerSide ? PlayerInfocardText : OtherInfocardText;
            side!.IconsOnly = show;
            side.Refresh();
            frame!.SetShown(show);
            close!.SetShown(show);
            view!.SetShown(show);
            title!.SetShown(show);
            if (show)
            {
                view.Load(model, material, false, false);
                title.ReplaceTextIds(idsName);
                RenderDisplayList infocard = new();
                infocard.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.System)));
                RichText.ReadInfocard(idsInfo, infocard);
                text!.Clear();
                text.Append(infocard);
                text.Show();
                text.ShowScrollBar(true);
                infocard.Delete();
            }
            else
            {
                text!.Hide();
                text.ShowScrollBar(false);
            }
        }
        if (PickedLine != null && PickedLine.Owner == side)
            PickedItem!.Selected = show;
    }

    public override bool OnKey(int key, in WindowKey state)
    {
        bool handled = false;
        if (MiddleMode == ModeQuantity && (state.Released || state.Down))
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
                    if (amount >= QuantitySlider!.MinRange && amount <= QuantitySlider.MaxRange)
                        Quantity = amount;
                }
            }
            DigitTyped = true;
            if (handled)
            {
                QuantitySlider!.SetScrollPosition(Quantity);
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
        Chat.SetMessageWindowLayout(0);
        WindowManager.SetParent(this, null);
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
            {
                WindowControl? control = sender;
                if (control == CloseButton)
                {
                    ClientMain.Server!.TerminateTrade(Player.ClientId, TradeResult.Stopped);
                    CloseButton!.Active = false;
                }
                else if (control == PlayerInfocardClose)
                {
                    ShowInfocard(PlayerInventoryList, false);
                    PlayerInventoryList!.Deselect();
                    PlayerInventoryList.Refresh();
                }
                else if (control == OtherInfocardClose)
                {
                    ShowInfocard(OtherOfferList, false);
                    OtherOfferList!.Deselect();
                    OtherOfferList.Refresh();
                }
                else if (control == QuantityAccept)
                {
                    EquipmentItem? item = PickedItem;
                    int amount = QuantitySlider!.ScrollPosition;
                    if (item!.ArchetypeId == 0)
                    {
                        if (PickedLine!.Owner == PlayerOfferList)
                        {
                            if (amount < item.Count)
                            {
                                int returnedAmount = item.Count - amount;
                                if (PlayerOfferList!.AddMoney(-returnedAmount) == 0)
                                    item = null;
                                PlayerInventoryList!.AddMoney(returnedAmount);
                                ClientMain.Server!.SetTradeMoney(Player.ClientId, (uint)PlayerOfferList.Money.Count);
                            }
                        }
                        else if (amount != 0)
                        {
                            ClientMain.Server!.SetTradeMoney(Player.ClientId, (uint)(PlayerOfferList!.Money.Count + amount));
                            PlayerOfferList.AddMoney(amount);
                            if (PlayerInventoryList!.AddMoney(-amount) == 0)
                                item = null;
                        }
                    }
                    else if (PickedLine!.Owner == PlayerOfferList)
                    {
                        if (amount < item.Count)
                        {
                            EquipmentItem returnedItem = PickedItem!.Clone();
                            int returnedCount = returnedItem.Count - amount;
                            if (returnedItem.ArchetypeId == RepairItems.BatteriesId)
                                BatteriesOffered = amount;
                            else if (returnedItem.ArchetypeId == RepairItems.NanobotsId)
                                NanobotsOffered = amount;
                            if (returnedCount > 0)
                            {
                                returnedItem.SetCount(returnedCount);
                                ClientMain.Server!.RemoveTradeEquipment(Player.ClientId, returnedItem);
                                item = PlayerOfferList!.RemoveItem(returnedItem.Id, returnedItem.Count);
                                PlayerInventoryList!.AddItem(returnedItem);
                                UpdateCargo();
                            }
                        }
                    }
                    else if (amount != 0)
                    {
                        EquipmentItem offeredItem = PickedItem!.Clone();
                        offeredItem.SetCount(amount);
                        ClientMain.Server!.AddTradeEquipment(Player.ClientId, offeredItem);
                        if (offeredItem.ArchetypeId == RepairItems.BatteriesId)
                            BatteriesOffered += amount;
                        else if (offeredItem.ArchetypeId == RepairItems.NanobotsId)
                            NanobotsOffered += amount;
                        PlayerOfferList!.AddItem(offeredItem);
                        item = PlayerInventoryList!.RemoveItem(offeredItem.Id, offeredItem.Count);
                        UpdateCargo();
                    }
                    DropPick(item);
                }
                else if (control == QuantityReject)
                    DropPick(PickedItem);
                else if (control == AcceptTradeButton)
                {
                    ShowOwnAcceptance(true);
                    ClientMain.Server!.AcceptTrade(Player.ClientId, true);
                }
                else
                {
                    TradeEquipmentListLine? line = (TradeEquipmentListLine?)control!.UserObject;
                    if (line != null && line.Shown)
                    {
                        TradeEquipmentList? side = line.Owner;
                        if (control == line.InfocardButton || (side != null && side.IconsOnly))
                        {
                            EquipmentItem? lineItem = line.Item;
                            side!.Deselect();
                            if (lineItem != null)
                            {
                                side.InfocardItem = lineItem;
                                lineItem.Selected = true;
                            }
                            ShowInfocard(side, true);
                            side.Refresh();
                        }
                        else if (side != null && side != OtherOfferList && line.Item != PickedItem)
                        {
                            if (PickedItem != null)
                                PickedItem.Selected = false;
                            PickedLine = line;
                            PickedItem = line.Item;
                            PickedItem!.Selected = true;
                            side.Refresh();
                            SetMode(ModeQuantity);
                        }
                    }
                }
                break;
            }

            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
            {
                WindowControl? control = sender;
                TradeEquipmentListLine? line = (TradeEquipmentListLine?)control!.UserObject;
                if (line != null && control != line.InfocardButton)
                {
                    bool enter = message == ControlNotification.MouseEnter;
                    bool inside = ((ButtonControl)control).Inside;
                    line.IconFrame!.Inside = inside;
                    line.InfoFrame!.Inside = inside;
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
                if (sender == QuantitySlider)
                {
                    if (Quantity != value)
                        SetQuantity(value);
                }
                else
                {
                    TradeEquipmentList? side = (TradeEquipmentList?)sender!.UserObject;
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

    public virtual bool Handle(int @event)
    {
        return true;
    }

    internal static uint s_insufficientCargoSpaceLine;
    internal static bool s_insufficientCargoSpaceLineInitialized;
    internal const int NoLimit = 50000000;
    internal const uint IdsTradeTitle = 0x754;
    internal const uint IdsCargo = 0x755;
    internal const uint IdsAcceptTrade = 0x756;
    internal const uint IdsGive = 0x757;
    internal const uint IdsTake = 0x758;
    internal const uint IdsAccepted = 0x759;
    internal const uint IdsNotAccepted = 0x75A;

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

    internal static void GetItemArt(EquipmentItem item, ref CacheString model, ref CacheString material, ref uint idsName, ref uint idsInfo, bool shop)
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
            idsName = (uint)good.IdsName;
            idsInfo = (uint)good.IdsInfo;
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

    internal static void BlinkCursor(TextControl? text)
    {
        s_secondsSinceCursorBlink += (float)FrameTiming.GetDelta();
        if (s_secondsSinceCursorBlink > 0.5f)
        {
            s_secondsSinceCursorBlink = 0.0f;
            s_cursorShown = !s_cursorShown;
        }
        string? content = text!.GetText();
        int lastIndex = content!.Length - 1;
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

    internal static void DrawCargoFill(StaticControl? bar, double fill)
    {
        if (fill > 1.0)
            fill = 1.0;
        bar!.CustomColors = true;
        ref readonly WindowSize size = ref bar.Size;
        float fillEdgeX = (float)(size.X * fill * 2.0 - size.X);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        Liberty.Engine.Mathematics.Transform barTransform = EngineHost.Engine.GetTransform(bar.Object.Instance);
        OpenGl.WorldTransform(null, barTransform);
        OpenGl.Disable(OpenGl.Texture2D);
        OpenGl.Enable(OpenGl.Blend);
        OpenGl.BlendFunction(OpenGl.One, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        OpenGl.Color4ub(0, 0, 0, 10);
        OpenGl.Begin(OpenGl.Quads);
        OpenGl.Vertex3f(size.X, size.Y, 0.0f);
        OpenGl.Vertex3f(size.X, -size.Y, 0.0f);
        OpenGl.Vertex3f(fillEdgeX, -size.Y, 0.0f);
        OpenGl.Vertex3f(fillEdgeX, size.Y, 0.0f);
        OpenGl.End();
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        RenderHost.Renderer.RenderInstance(WindowManager.Camera, bar.Object.Instance, 1.0f, 0, null, null);
        OpenGl.Disable(OpenGl.Blend);
    }
}
