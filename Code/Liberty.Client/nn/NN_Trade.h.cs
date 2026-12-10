global using static Liberty.Client.NN_Trade_h;

namespace Liberty.Client;

public partial class NN_Trade : WinControl, Event.Handler
{
    public CTradeEquipList? otherSide;
    public CTradeEquipList? middle;
    public CTradeEquipList? playerSide;
    public CTradeEquipListLine? middleLine;
    public ButtonControl? closeButton;
    public TextControl? quantityTitle;
    public ScrollControl? quantitySlider;
    public StaticControl? quantityFrame;
    public ButtonControl? quantityAccept;
    public ButtonControl? quantityReject;
    public TextControl? quantityText;
    public bool digitTyped;
    public int quantity;
    public StaticControl? playerInfoFrame;
    public ButtonControl? playerInfoClose;
    public ShipViewControl? playerInfoModel;
    public TextControl? playerInfoTitle;
    public RichTextWin? playerInfoText;
    public StaticControl? otherInfoFrame;
    public ButtonControl? otherInfoClose;
    public ShipViewControl? otherInfoModel;
    public TextControl? otherInfoTitle;
    public RichTextWin? otherInfoText;
    public int middleMode;
    public TextControl? playerNameText;
    public TextControl? otherNameText;
    public StaticControl? titleFrame;
    public StaticControl? titleArrow;
    public TextControl? titleText;
    public TextControl? playerCargoText;
    public StaticControl? playerCargoFull;
    public StaticControl? playerCargoEmpty;
    public double playerCargo;
    public int playerNanobots;
    public int playerNanobotLimit;
    public int playerBatteries;
    public int playerBatteryLimit;
    public TextControl? otherCargoText;
    public StaticControl? otherCargoFull;
    public StaticControl? otherCargoEmpty;
    public double otherCargo;
    public double otherHoldSize;
    public int otherNanobots;
    public int otherNanobotLimit;
    public int otherBatteries;
    public int otherBatteryLimit;
    public int nanobotsOffered;
    public int batteriesOffered;
    public TextControl? playerAcceptText;
    public TextControl? otherAcceptText;
    public ButtonControl? acceptTradeButton;
    public TextControl? acceptTradeText;
    public CTradeEquipListLine? pickedLine;
    public EquipDesc? pickedItem;
    public int otherShipID;
    public uint otherOwner;
    public bool targetWasOpen;
    public bool statusWasOpen;
    public CShip? ownShip;
    public CShip? otherShip;
}

public static partial class Globals
{
    public static NN_Trade? tradeWindow;
    public static int tradeRequests = 0;
}

public static partial class NN_Trade_h
{
    public const int TRADE_MODE_NONE = 1;
    public const int TRADE_MODE_OFFERS = 2;
    public const int TRADE_MODE_QUANTITY = 3;
    public const int TRADE_MODE_QUANTITY_TYPED = 4;
}
