using System.Collections.Generic;

namespace Liberty.Game.Common;

public class GoodInfo : ICommReferrable
{
    public GoodId GoodId;
    public GoodType Type;
    public ArchetypeId ArchetypeId;
    public ArchetypeId ShipArchetypeId;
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
    public StringId IdsName;
    public StringId IdsInfo;
    public GoodId HullGoodId;
    public EquipmentItemList Loadout = new();
    public List<EquipmentItem> AddonsMid = [];
    public List<EquipmentItem> AddonsHigh = [];
    public ArchetypeId FreeAmmoArchetype;
    public int FreeAmmoCount;

    public CommReferrableState CommReferrableState { get; } = new();

    public GoodInfo()
    {
        Type = GoodType.None;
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
