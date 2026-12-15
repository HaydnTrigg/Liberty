using System.Collections.Generic;

namespace Liberty.Game.Common;

public class EquipmentItemVector
{
    public EquipmentItemVector()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public List<EquipmentItem> Equip = [];

    public void CopyFrom(EquipmentItemVector other)
    {
        CopyItems(other.Equip);
    }

    public void CopyItems(List<EquipmentItem> items)
    {
        if (items != Equip)
        {
            Equip.Clear();
            foreach (EquipmentItem item in items)
            {
                Equip.Add(item.Clone());
            }
        }
    }

    public EquipmentItemVector(EquipmentItemList list)
    {
        CopyItems(list.Equip);
    }

    public void Append(EquipmentItemVector other)
    {
        foreach (EquipmentItem item in other.Equip)
        {
            Equip.Add(item.Clone());
        }
    }

    public bool AddEquipmentItem(EquipmentItem item, bool combine)
    {
        return EquipmentItem.AddToList(Equip, item, combine);
    }

    public EquipmentItem? NextOfArchetype(ArchetypeId archetypeId, EquipmentItem? previous)
    {
        return EquipmentItem.NextOfArchetype(Equip, archetypeId, previous);
    }
}
