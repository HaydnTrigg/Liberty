using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class EquipmentItem
{
    public ArchetypeId GetArchetypeId()
    {
        return ArchetypeId;
    }

    public int GetCount()
    {
        return Count;
    }

    public ref readonly CacheString GetHardpoint()
    {
        return ref Hardpoint;
    }

    public ushort GetId()
    {
        return Id;
    }

    public int GetOwner()
    {
        return Owner;
    }

    public float GetStatus()
    {
        return Status;
    }

    public bool GetTemporary()
    {
        return Temporary;
    }

    public bool IsEquipped()
    {
        return Equipped;
    }

    public void SetTemporary(bool isTemporary)
    {
        Temporary = isTemporary;
    }

    public static readonly CacheString CargoBayHardpointName = new("BAY");
    public bool Selected;
    public ushort Id;
    public ArchetypeId ArchetypeId;
    public CacheString Hardpoint = new();
    public bool Equipped;
    public float Status;
    public int Count;
    public bool Temporary;
    public int Owner;

    public EquipmentItem Clone()
    {
        EquipmentItem copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EquipmentItem other)
    {
        Selected = other.Selected;
        Id = other.Id;
        ArchetypeId = other.ArchetypeId;
        Hardpoint = other.Hardpoint;
        Equipped = other.Equipped;
        Status = other.Status;
        Count = other.Count;
        Temporary = other.Temporary;
        Owner = other.Owner;
    }

    public EquipmentItem()
    {
        Selected = false;
        Id = SubObjectIds.None;
        ArchetypeId = ArchetypeId.None;
        Hardpoint = CargoBayHardpointName;
        Equipped = false;
        Status = 1.0f;
        Count = 1;
        Temporary = false;
        Owner = 0;
    }

    public void SetId(ushort newId)
    {
        Id = newId;
    }

    public void SetArchetypeId(ArchetypeId newArchetypeId)
    {
        ArchetypeId = newArchetypeId;
    }

    public void SetHardpoint(in CacheString newHardpoint)
    {
        Hardpoint.Value = newHardpoint.Value;
    }

    public void SetEquipped(bool isEquipped)
    {
        Equipped = isEquipped;
    }

    public void SetStatus(float newStatus)
    {
        Status = newStatus;
    }

    public void SetCount(int newCount)
    {
        Count = newCount;
    }

    public void SetOwner(int newOwner)
    {
        Owner = newOwner;
    }

    public bool IsInternal()
    {
        return Hardpoint.Value == CargoBayHardpointName.Value;
    }

    public void MakeInternal()
    {
        Hardpoint.Value = CargoBayHardpointName.Value;
    }

    public float GetCargoSpaceOccupied()
    {
        float space = 0.0f;
        if (IsInternal() && ArchetypeId != ArchetypeId.None)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(ArchetypeId);
            if (archetype != null)
            {
                space = Count * archetype.Volume;
            }
        }
        return space;
    }

    internal static EquipmentItem? NextOfArchetype(List<EquipmentItem> items, ArchetypeId archetypeId, EquipmentItem? previous)
    {
        foreach (EquipmentItem item in items)
        {
            if (item.GetArchetypeId() == archetypeId)
            {
                if (previous == null)
                {
                    return item;
                }
                if (previous == item)
                {
                    previous = null;
                }
            }
        }
        return null;
    }

    internal static bool AddToList(List<EquipmentItem> equipment, EquipmentItem item, bool combine)
    {
        if (combine)
        {
            EquipmentItem? existing = null;
            while ((existing = EquipmentItem.NextOfArchetype(equipment, item.GetArchetypeId(), existing)) != null)
            {
                if (existing.GetTemporary() == item.GetTemporary() && existing.GetOwner() == item.GetOwner() &&
                    string.Equals(existing.GetHardpoint().GetString(), item.GetHardpoint().GetString(), StringComparison.OrdinalIgnoreCase))
                {
                    if (existing.GetStatus() < 1.0f)
                    {
                        if (item.GetStatus() < 1.0f)
                        {
                            float status = existing.GetStatus() + item.GetStatus();
                            int count = existing.GetCount() + item.GetCount();
                            if (status < 1.0f)
                            {
                                existing.SetCount(count - 1);
                                existing.SetStatus(status);
                            }
                            else
                            {
                                existing.SetCount(count);
                                existing.SetStatus(status - 1.0f);
                            }
                        }
                        else
                        {
                            existing.SetCount(existing.GetCount() + item.GetCount());
                        }
                    }
                    else
                    {
                        existing.SetCount(existing.GetCount() + item.GetCount());
                        existing.SetStatus(item.GetStatus());
                    }
                    return true;
                }
            }
        }
        equipment.Add(item.Clone());
        return false;
    }
}
