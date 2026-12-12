namespace Liberty.Game.Common;

public class TradeLaneEquip : InternalEquip
{
    public TradeLaneEquip(EquippedObject? owner, ushort id, Archetype.TradeLaneEquip? archetype, bool temporary) : base(EquipType.TradeLaneEquip, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public new static TradeLaneEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.TradeLaneEquip)
        {
            return (TradeLaneEquip)equip;
        }
        return null;
    }
}
