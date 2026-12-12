using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class EquipManager
{
    public EquipManager()
    {
        Owner = null;
        DecayingCargo = 0;
    }

    public int Size()
    {
        return PassiveEquipment.Count + MainEquipment.Count;
    }

    public bool HasDecayingCargo()
    {
        return DecayingCargo > 0;
    }

    public EquippedObject? Owner;
    public LinkedList<Equip?> MainEquipment = [];
    public LinkedList<Equip?> PassiveEquipment = [];
    public int DecayingCargo;

    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public void Initialize(EquippedObject? owner)
    {
        if (Owner == null)
        {
            Owner = owner;
        }
    }

    public void AddNewEquipment(Equip? equipment)
    {
        if ((equipment!.GetType() & EquipType.Passive) != 0)
        {
            PassiveEquipment.AddLast(equipment);
        }
        else
        {
            MainEquipment.AddLast(equipment);
        }
        if (IsDecayingCargo(equipment))
        {
            DecayingCargo++;
        }
    }

    public void Clear()
    {
        Clear(PassiveEquipment);
        Clear(MainEquipment);
        DecayingCargo = 0;
    }

    private static void Clear(LinkedList<Equip?> list)
    {
        for (LinkedListNode<Equip?>? node = list.First; node != null; node = node.Next)
        {
            Equip? equipment = node.Value;
            node.Value = null;
            equipment?.Delete();
        }
        list.Clear();
    }

    public void CleanUp()
    {
        CleanUp(PassiveEquipment);
        CleanUp(MainEquipment);
    }

    private void CleanUp(LinkedList<Equip?> list)
    {
        LinkedListNode<Equip?>? node = list.First;
        while (node != null)
        {
            LinkedListNode<Equip?>? next = node.Next;
            Equip equipment = node.Value!;
            if (equipment.CanDelete())
            {
                if (IsDecayingCargo(equipment))
                {
                    DecayingCargo--;
                }
                list.Remove(node);
                equipment.Delete();
            }
            node = next;
        }
    }

    public ushort InstanceToSubObjectId(int instance)
    {
        if (instance == -1)
        {
            return SubObjectIds.None;
        }
        EquipTraverser traverser = new(EquipType.Attached);
        AttachedEquip? equipment;
        while ((equipment = (AttachedEquip?)Traverse(traverser)) != null)
        {
            if (equipment.IsInstanceOnEquipment(instance))
            {
                return equipment.GetId();
            }
        }
        return SubObjectIds.None;
    }

    public Equip? Traverse(EquipTraverser traverser)
    {
        if (MainEquipment.Count == 0 && PassiveEquipment.Count == 0)
        {
            return null;
        }

        while (true)
        {
            switch (traverser.State)
            {
            case 0:
                if (MainEquipment.Count != 0 && (traverser.TypeMask & ~EquipType.Passive) != 0)
                {
                    traverser.State = 1;
                    traverser.Current = MainEquipment.First;
                    break;
                }
                traverser.State = 2;
                continue;
            case 1:
                traverser.Current = traverser.Current!.Next;
                if (traverser.Current == null)
                {
                    traverser.State = 2;
                    continue;
                }
                break;
            case 2:
                if (PassiveEquipment.Count != 0 && (traverser.TypeMask & EquipType.Passive) != 0)
                {
                    traverser.State = 3;
                    traverser.Current = PassiveEquipment.First;
                    break;
                }
                traverser.State = 0;
                return null;
            case 3:
                traverser.Current = traverser.Current!.Next;
                if (traverser.Current == null)
                {
                    traverser.State = 0;
                    return null;
                }
                break;
            default:
                return null;
            }

            Equip? equipment = traverser.Current!.Value;
            if (Visits(traverser, equipment))
            {
                return equipment;
            }
        }
    }

    public Equip? ReverseTraverse(EquipTraverser traverser)
    {
        if (MainEquipment.Count == 0 && PassiveEquipment.Count == 0)
        {
            return null;
        }

        while (true)
        {
            switch (traverser.State)
            {
            case 0:
                if (PassiveEquipment.Count != 0 && (traverser.TypeMask & EquipType.Passive) != 0)
                {
                    traverser.State = 3;
                    traverser.Current = PassiveEquipment.Last;
                    break;
                }
                traverser.State = 2;
                continue;
            case 3:
                if (traverser.Current == PassiveEquipment.First)
                {
                    traverser.State = 2;
                    continue;
                }
                traverser.Current = traverser.Current!.Previous;
                break;
            case 2:
                if (MainEquipment.Count != 0 && (traverser.TypeMask & ~EquipType.Passive) != 0)
                {
                    traverser.State = 1;
                    traverser.Current = MainEquipment.Last;
                    break;
                }
                traverser.State = 0;
                return null;
            case 1:
                if (traverser.Current == MainEquipment.First)
                {
                    traverser.State = 0;
                    return null;
                }
                traverser.Current = traverser.Current!.Previous;
                break;
            default:
                return null;
            }

            Equip? equipment = traverser.Current!.Value;
            if (Visits(traverser, equipment))
            {
                return equipment;
            }
        }
    }

    public ExternalEquip? FindByHardpoint(in CacheString hardpoint)
    {
        EquipTraverser traverser = new(EquipType.External);
        while (true)
        {
            ExternalEquip? equipment = (ExternalEquip?)Traverse(traverser);
            if (equipment == null)
            {
                return null;
            }
            if (string.Equals(equipment.GetParentHardpointName().GetString(), hardpoint.GetString(), StringComparison.OrdinalIgnoreCase))
            {
                return equipment;
            }
        }
    }

    public Equip? FindById(ushort id)
    {
        foreach (var equipment in MainEquipment)
        {
            if (equipment!.GetId() == id)
            {
                return equipment;
            }
        }
        foreach (var equipment in PassiveEquipment)
        {
            if (equipment!.GetId() == id)
            {
                return equipment;
            }
        }
        return null;
    }

    public Equip? FindFirst(EquipType types)
    {
        EquipTraverser traverser = new(types);
        return Traverse(traverser);
    }

    internal static bool IsDecayingCargo(Equip? equipment)
    {
        return equipment!.GetType() == EquipType.Cargo && ((CargoEquip)equipment).GetDecayDamagePerSecond() != 0.0f;
    }

    internal static bool Visits(EquipTraverser traverser, Equip? equipment)
    {
        return equipment != null && (traverser.TypeMask & equipment.GetType()) != 0 &&
            (traverser.IncludeDestroyed || !equipment.IsDestroyed());
    }
}
