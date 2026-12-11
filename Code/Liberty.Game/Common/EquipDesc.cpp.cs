using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.EquipDesc_cpp;

public partial class EquipDesc
{
    public EquipDesc()
    {
        selected = false;
        id = SUBOBJ_ID_NONE;
        archID = 0;
        hardpoint = CARGO_BAY_HP_NAME;
        equipped = false;
        status = 1.0f;
        count = 1;
        temporary = false;
        owner = 0;
    }

    public void set_id(ushort newID)
    {
        id = newID;
    }

    public void set_arch_id(uint newArchID)
    {
        archID = newArchID;
    }

    public void set_hardpoint(in CacheString newHardpoint)
    {
        hardpoint.value = newHardpoint.value;
    }

    public void set_equipped(bool isEquipped)
    {
        equipped = isEquipped;
    }

    public void set_status(float newStatus)
    {
        status = newStatus;
    }

    public void set_count(int newCount)
    {
        count = newCount;
    }

    public void set_owner(int newOwner)
    {
        owner = newOwner;
    }

    public bool is_internal()
    {
        return hardpoint.value == CARGO_BAY_HP_NAME.value;
    }

    public void make_internal()
    {
        hardpoint.value = CARGO_BAY_HP_NAME.value;
    }

    public float get_cargo_space_occupied()
    {
        float space = 0.0f;
        if (is_internal() && archID != 0)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(archID);
            if (archetype != null)
            {
                space = count * archetype.volume;
            }
        }
        return space;
    }
}

public partial class EquipDescVector
{
    public EquipDescVector(EquipDescList list)
    {
        CopyItems(list.equip);
    }

    public void append(EquipDescVector other)
    {
        foreach (EquipDesc item in other.equip)
        {
            equip.Add(item.Clone());
        }
    }

    public int add_equipment_item(EquipDesc item, bool combine)
    {
        return AddEquipmentItem(equip, item, combine);
    }

    public EquipDesc? traverse_equipment_type(uint archID, EquipDesc? prev)
    {
        return TraverseEquipmentType(equip, archID, prev);
    }
}

public partial class EquipDescList
{
    public EquipDescList(EquipDescVector vector)
    {
        CopyItems(vector.equip);
    }

    public int add_equipment_item(EquipDesc item, bool combine)
    {
        return AddEquipmentItem(equip, item, combine);
    }

    public int remove_equipment_item(ushort id, int count)
    {
        int index = equip.FindIndex(item => item.get_id() == id);
        if (index == -1)
        {
            return -1;
        }

        EquipDesc item = equip[index];
        if (count == -1)
        {
            item.set_count(0);
        }
        else
        {
            item.set_count(item.get_count() - count);
            item.set_status(1.0f);
        }

        if (item.get_count() == 0)
        {
            equip.RemoveAt(index);
            return 0;
        }
        return 1;
    }

    public EquipDesc? find_equipment_item(in CacheString hardpoint)
    {
        foreach (EquipDesc item in equip)
        {
            if (item.hardpoint.value == hardpoint.value)
            {
                return item;
            }
        }
        return null;
    }

    public EquipDesc? find_equipment_item(ushort id)
    {
        foreach (EquipDesc item in equip)
        {
            if (item.get_id() == id)
            {
                return item;
            }
        }
        return null;
    }

    public EquipDesc? traverse_equipment_type(uint archID, EquipDesc? prev)
    {
        return TraverseEquipmentType(equip, archID, prev);
    }

    public EquipDesc? find_matching_cargo(uint archID, int count, float status)
    {
        EquipDesc? match = null;
        EquipDesc? desc = null;
        if (arch_is_combinable(archID))
        {
            while ((desc = traverse_equipment_type(archID, desc)) != null)
            {
                if (!desc.get_temporary() && desc.get_count() >= count)
                {
                    return desc;
                }
            }
        }
        else
        {
            float best = 2.0f;
            while ((desc = traverse_equipment_type(archID, desc)) != null)
            {
                if (!desc.get_temporary() && !desc.is_equipped())
                {
                    float difference = status - desc.get_status();
                    if (difference < best)
                    {
                        best = difference;
                        match = desc;
                    }
                }
            }
        }
        return match;
    }

    public float get_cargo_space_occupied()
    {
        float space = 0.0f;
        foreach (EquipDesc item in equip)
        {
            space += item.get_cargo_space_occupied();
        }
        return space;
    }
}

internal static partial class EquipDesc_cpp
{
    internal static EquipDesc? TraverseEquipmentType(List<EquipDesc> items, uint archID, EquipDesc? prev)
    {
        foreach (EquipDesc item in items)
        {
            if (item.get_arch_id() == archID)
            {
                if (prev == null)
                {
                    return item;
                }
                if (prev == item)
                {
                    prev = null;
                }
            }
        }
        return null;
    }

    internal static int AddEquipmentItem(List<EquipDesc> equipment, EquipDesc item, bool combine)
    {
        if (combine)
        {
            EquipDesc? desc = null;
            while ((desc = TraverseEquipmentType(equipment, item.get_arch_id(), desc)) != null)
            {
                if (desc.get_temporary() == item.get_temporary() && desc.get_owner() == item.get_owner() &&
                    string.Equals(desc.get_hardpoint().get_string(), item.get_hardpoint().get_string(), StringComparison.OrdinalIgnoreCase))
                {
                    if (desc.get_status() < 1.0f)
                    {
                        if (item.get_status() < 1.0f)
                        {
                            float status = desc.get_status() + item.get_status();
                            int count = desc.get_count() + item.get_count();
                            if (status < 1.0f)
                            {
                                desc.set_count(count - 1);
                                desc.set_status(status);
                            }
                            else
                            {
                                desc.set_count(count);
                                desc.set_status(status - 1.0f);
                            }
                        }
                        else
                        {
                            desc.set_count(desc.get_count() + item.get_count());
                        }
                    }
                    else
                    {
                        desc.set_count(desc.get_count() + item.get_count());
                        desc.set_status(item.get_status());
                    }
                    return 1;
                }
            }
        }
        equipment.Add(item.Clone());
        return 0;
    }
}
