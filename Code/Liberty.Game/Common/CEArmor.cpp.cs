
namespace Liberty.Game.Common;

public partial class CEArmor
{
    public CEArmor(CEqObj? owner, ushort id, Archetype.Armor? archetype, bool temporary) : base(EquipType.ARMOR, owner, id, archetype, temporary)
    {
        base.Activate(true);
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.Armor? ArmorArch()
    {
        return (Archetype.Armor?)archetype;
    }
}

