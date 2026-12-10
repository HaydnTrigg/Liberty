
namespace Liberty.Game.Common;

public partial class CEquipmentObj : CObject
{
    public new static CEquipmentObj? cast(CObject? @object)
    {
        return @object != null && ((int)@object.objectClass & (int)CObject.Class.CEQUIPMENT_OBJECT) == (int)CObject.Class.CEQUIPMENT_OBJECT ? (CEquipmentObj)@object : null;
    }

    public new static CEquipmentObj? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }
}
