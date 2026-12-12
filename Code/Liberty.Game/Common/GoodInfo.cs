using System.Collections.Generic;

namespace Liberty.Game.Common;

public class GoodInfo : ICommReferrable
{
    public const int Commodity = 0;
    public const int Equipment = 1;
    public const int ShipHull = 2;
    public const int Ship = 3;

    public uint GoodId;
    public int Type;
    public uint ArchetypeId;
    public uint ShipArchetypeId;
    public float Price;
    public float GoodBuyPrice;
    public float BadBuyPrice;
    public float GoodSellPrice;
    public float BadSellPrice;
    public bool MultiCount;
    public UniqueCacheString ShopArchetype = new();
    public UniqueCacheString ItemIcon = new();
    public UniqueCacheString MaterialLibrary = new();
    public CacheString ChildHardpoint = new();
    public UniqueCacheString AttachmentArchetype = new();
    public int IdsName;
    public int IdsInfo;
    public uint HullGoodId;
    public EquipmentItemList Loadout = new();
    public List<EquipmentItem> AddonsMid = [];
    public List<EquipmentItem> AddonsHigh = [];
    public uint FreeAmmoArchetype;
    public int FreeAmmoCount;

    public CommReferrableState CommReferrableState { get; } = new();

    public GoodInfo()
    {
        GoodId = 0;
        Type = -1;
        ArchetypeId = 0;
        ShipArchetypeId = 0;
        Price = 0.0f;
        GoodBuyPrice = 0.0f;
        BadBuyPrice = 0.0f;
        GoodSellPrice = 0.0f;
        BadSellPrice = 0.0f;
        MultiCount = false;
        IdsName = 0;
        IdsInfo = 0;
        HullGoodId = 0;
        FreeAmmoArchetype = 0;
        FreeAmmoCount = 0;
    }

    protected virtual void Destruct()
    {
        Loadout.Delete();
    }

    public void Delete() => Destruct();

    public bool HasVisualAttachment()
    {
        return AttachmentArchetype.Value.Length != 0;
    }
}
