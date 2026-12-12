namespace Liberty.Game.Common;

public class InternalEquip : Equip
{
    public InternalEquip(EquipType type, EquippedObject? owner, ushort id, Archetype.Equipment? archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override bool GetEquipmentItem(EquipmentItem item)
    {
        bool result = base.GetEquipmentItem(item);
        item.MakeInternal();
        return result;
    }
}
