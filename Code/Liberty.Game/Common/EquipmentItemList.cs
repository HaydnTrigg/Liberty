using System.Collections.Generic;

namespace Liberty.Game.Common;

public class EquipmentItemList
{
    public EquipmentItemList()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public List<EquipmentItem> Equip = [];

    public EquipmentItemList Clone()
    {
        EquipmentItemList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EquipmentItemList other)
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

    public EquipmentItemList(EquipmentItemVector source)
    {
        CopyItems(source.Equip);
    }

    public bool AddEquipmentItem(EquipmentItem item, bool combine)
    {
        return EquipmentItem.AddToList(Equip, item, combine);
    }

    public ItemRemoval RemoveEquipmentItem(ushort id, int count)
    {
        int index = Equip.FindIndex(item => item.GetId() == id);
        if (index == -1)
        {
            return ItemRemoval.NotFound;
        }

        EquipmentItem item = Equip[index];
        if (count == -1)
        {
            item.SetCount(0);
        }
        else
        {
            item.SetCount(item.GetCount() - count);
            item.SetStatus(1.0f);
        }

        if (item.GetCount() == 0)
        {
            Equip.RemoveAt(index);
            return ItemRemoval.Removed;
        }
        return ItemRemoval.Reduced;
    }

    public EquipmentItem? FindEquipmentItem(in CacheString hardpoint)
    {
        foreach (EquipmentItem item in Equip)
        {
            if (item.Hardpoint.Value == hardpoint.Value)
            {
                return item;
            }
        }
        return null;
    }

    public EquipmentItem? FindEquipmentItem(ushort id)
    {
        foreach (EquipmentItem item in Equip)
        {
            if (item.GetId() == id)
            {
                return item;
            }
        }
        return null;
    }

    public EquipmentItem? NextOfArchetype(ArchetypeId archetypeId, EquipmentItem? previous)
    {
        return EquipmentItem.NextOfArchetype(Equip, archetypeId, previous);
    }

    public EquipmentItem? FindMatchingCargo(ArchetypeId archetypeId, int count, float status)
    {
        EquipmentItem? match = null;
        EquipmentItem? item = null;
        if (GoodList.IsCombinable(archetypeId))
        {
            while ((item = NextOfArchetype(archetypeId, item)) != null)
            {
                if (!item.GetTemporary() && item.GetCount() >= count)
                {
                    return item;
                }
            }
        }
        else
        {
            float best = 2.0f;
            while ((item = NextOfArchetype(archetypeId, item)) != null)
            {
                if (!item.GetTemporary() && !item.IsEquipped())
                {
                    float difference = status - item.GetStatus();
                    if (difference < best)
                    {
                        best = difference;
                        match = item;
                    }
                }
            }
        }
        return match;
    }

    public float GetCargoSpaceOccupied()
    {
        float space = 0.0f;
        foreach (EquipmentItem item in Equip)
        {
            space += item.GetCargoSpaceOccupied();
        }
        return space;
    }
}
