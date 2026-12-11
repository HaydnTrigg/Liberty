using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class EquipDescVector
{
    public EquipDescVector()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public List<EquipDesc> equip = [];

    public void CopyFrom(EquipDescVector other)
    {
        CopyItems(other.equip);
    }

    public void CopyItems(List<EquipDesc> items)
    {
        if (items != equip)
        {
            equip.Clear();
            foreach (EquipDesc item in items)
            {
                equip.Add(item.Clone());
            }
        }
    }
}
