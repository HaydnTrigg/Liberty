
namespace Liberty.Game.Common;

public partial class GoodAddonList : StdList<EquipDesc>
{
}

public partial class GoodInfo : CommReferrable
{
    public const int COMMODITY = 0;
    public const int EQUIPMENT = 1;
    public const int SHIP_HULL = 2;
    public const int SHIP = 3;

    public uint goodID;
    public int type;
    public uint archID;
    public uint shipGoodID;
    public float price;
    public float goodBuyPrice;
    public float badBuyPrice;
    public float goodSellPrice;
    public float badSellPrice;
    public int jumpDist;
    public bool multiCount;
    public UniqueCacheString shopArchetype = new();
    public UniqueCacheString itemIcon = new();
    public UniqueCacheString materialLibrary = new();
    public CacheString hpChild = new();
    public UniqueCacheString attachmentArchetype = new();
    public int idsName;
    public int idsInfo;
    public uint hullGoodID;
    public EquipDescList loadout = new();
    public GoodAddonList addonsMid = new();
    public GoodAddonList addonsHigh = new();
    public uint freeAmmoArchetype;
    public int freeAmmoCount;

    public CommReferrable_State CommReferrable_state { get; } = new();
}
