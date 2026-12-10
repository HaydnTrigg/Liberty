
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEArmor_cpp;

public partial class CEArmor
{
    public CEArmor(CEqObj? owner, ushort id, Archetype.Armor? archetype, bool temporary) : base(ARMOR_TYPE, owner, id, archetype, temporary)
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

    public new static CEArmor? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == ARMOR_TYPE)
        {
            return (CEArmor)equip;
        }
        return null;
    }
}

public partial class CEPower
{
    public new static CEPower? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == POWER_TYPE)
        {
            return (CEPower)equip;
        }
        return null;
    }
}

internal static partial class CEArmor_cpp
{
}
