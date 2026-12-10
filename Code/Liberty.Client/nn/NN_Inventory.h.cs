global using static Liberty.Client.NN_Inventory_h;

namespace Liberty.Client;

public partial class NN_Inventory : WinControl
{
    public int tab;
    public InventoryItems items = new();
    public bool isDealer;
    public NN_Dealer? dealer;
    public WinControl?[] transfer = new WinControl?[7];
    public WinControl? transferPrice;
    public TextControl? title;
    public int chosenPrice;
    public int chosenCount;
    public uint chosenArch;
    public CacheString freeHardpoint = new();
    public RichTextWin? facts;
    public RichTextWin? stats;
    public RichTextWin? values;
    public int selected;
    public EquipDescList openingEquipment = new();
    public WinControl? cash;
    public bool traded;
    public bool boughtMountable;
    public uint lastBought;
    public bool boughtCargo;
    public bool boughtCargoListed;
    public uint first;
    public uint count;
    public int hoverRow;
    public WinControl? scrollBar;
    public WinControl?[] tabs = new WinControl?[5];
    public WinControl?[] rowNames = new WinControl?[5];
    public WinControl?[] rowViews = new WinControl?[5];
    public WinControl?[] rowPrices = new WinControl?[5];
    public WinControl?[] rowCounts = new WinControl?[5];
    public WinControl?[] rowButtons = new WinControl?[5];
    public WinControl?[] rowMeshes = new WinControl?[5];
    public WinControl?[] rowDeals = new WinControl?[5];
    public WinControl?[] rowDamage = new WinControl?[5];
    public WinControl?[] rowMountToggles = new WinControl?[5];
    public WinControl?[] rowMissionTexts = new WinControl?[5];
    public WinControl? jettisonButton;
    public RichTextWin? info;
    public WinControl? emptyCargoBar;
    public WinControl? fullCargoBar;
    public WinControl? selectedCargoBar;
    public WinControl? closeButton;
    public WinControl? cargoLabel;
    public bool showShip;
    public bool refresh;
    public uint shownArch;
    public int shownIds;
    public EquipDesc? selectedItem;
    public string buffer { get; set => field = Text.Fit(value, 254); } = "";
    public string format { get; set => field = Text.Fit(value, 254); } = "";
    public int equipmentVersion;
    public int collisionGroupsVersion;
    public int pendingVolume;
    public float jettisonTimer;
    public WinControl?[] jettisonDialog = new WinControl?[8];
    public int jettisonCount;
    public int jettisonMax;
    public WinControl? infoTitle;
    public ushort chooseID;
    public EquipDesc ammoItem = new();
    public WinControl? tradeRouteText;
    public WinControl? tradeRouteButton;
}

public static partial class NN_Inventory_h
{
    public const int INVENTORY_WEAPONS = 0;
    public const int INVENTORY_AMMO = 1;
    public const int INVENTORY_EQUIPMENT = 2;
    public const int INVENTORY_INTERNAL = 3;
    public const int INVENTORY_COMMODITIES = 4;
    public const int INVENTORY_NOT_TRADED = 5;
    public const int DEALER_NONE = 0;
    public const int DEALER_COMMODITIES = 1;
    public const int DEALER_SHIPS = 2;
    public const int DEALER_EQUIPMENT = 3;
}
