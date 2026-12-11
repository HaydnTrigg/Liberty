using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class EquipDescList
{
    public EquipDescList()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public List<EquipDesc> equip = [];

    public EquipDescList Clone()
    {
        EquipDescList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EquipDescList other)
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
