namespace Liberty.Game.Common;

public class ArmorEquip : InternalEquip
{
    public ArmorEquip(EquippedObject? owner, ushort id, Archetype.Armor? archetype, bool temporary) : base(EquipType.Armor, owner, id, archetype, temporary)
    {
        base.Activate(true);
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.Armor? ArmorArchetype()
    {
        return (Archetype.Armor?)archetype;
    }
}
