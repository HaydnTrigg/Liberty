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

    public void AddNewEquipment(Equip equipment)
    {
        if ((equipment.GetType() & EquipType.Passive) != 0)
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
            Equip equipment = RequireEquip(node);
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
            case EquipTraverserState.Start:
                if (MainEquipment.Count != 0 && (traverser.TypeMask & ~EquipType.Passive) != 0)
                {
                    traverser.State = EquipTraverserState.Main;
                    traverser.Current = MainEquipment.First;
                    break;
                }
                traverser.State = EquipTraverserState.NextList;
                continue;
            case EquipTraverserState.Main:
                traverser.Current = traverser.RequiredCurrent.Next;
                if (traverser.Current == null)
                {
                    traverser.State = EquipTraverserState.NextList;
                    continue;
                }
                break;
            case EquipTraverserState.NextList:
                if (PassiveEquipment.Count != 0 && (traverser.TypeMask & EquipType.Passive) != 0)
                {
                    traverser.State = EquipTraverserState.Passive;
                    traverser.Current = PassiveEquipment.First;
                    break;
                }
                traverser.State = EquipTraverserState.Start;
                return null;
            case EquipTraverserState.Passive:
                traverser.Current = traverser.RequiredCurrent.Next;
                if (traverser.Current == null)
                {
                    traverser.State = EquipTraverserState.Start;
                    return null;
                }
                break;
            default:
                return null;
            }

            Equip? equipment = traverser.RequiredCurrent.Value;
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
            case EquipTraverserState.Start:
                if (PassiveEquipment.Count != 0 && (traverser.TypeMask & EquipType.Passive) != 0)
                {
                    traverser.State = EquipTraverserState.Passive;
                    traverser.Current = PassiveEquipment.Last;
                    break;
                }
                traverser.State = EquipTraverserState.NextList;
                continue;
            case EquipTraverserState.Passive:
                if (traverser.Current == PassiveEquipment.First)
                {
                    traverser.State = EquipTraverserState.NextList;
                    continue;
                }
                traverser.Current = traverser.RequiredCurrent.Previous;
                break;
            case EquipTraverserState.NextList:
                if (MainEquipment.Count != 0 && (traverser.TypeMask & ~EquipType.Passive) != 0)
                {
                    traverser.State = EquipTraverserState.Main;
                    traverser.Current = MainEquipment.Last;
                    break;
                }
                traverser.State = EquipTraverserState.Start;
                return null;
            case EquipTraverserState.Main:
                if (traverser.Current == MainEquipment.First)
                {
                    traverser.State = EquipTraverserState.Start;
                    return null;
                }
                traverser.Current = traverser.RequiredCurrent.Previous;
                break;
            default:
                return null;
            }

            Equip? equipment = traverser.RequiredCurrent.Value;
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

    public Equip RequireById(ushort id)
    {
        return FindById(id) ?? throw new InvalidOperationException("There is no equipment with the sub-object id.");
    }

    public Equip? FindById(ushort id)
    {
        for (LinkedListNode<Equip?>? node = MainEquipment.First; node != null; node = node.Next)
        {
            Equip equipment = RequireEquip(node);
            if (equipment.GetId() == id)
            {
                return equipment;
            }
        }
        for (LinkedListNode<Equip?>? node = PassiveEquipment.First; node != null; node = node.Next)
        {
            Equip equipment = RequireEquip(node);
            if (equipment.GetId() == id)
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

    private static Equip RequireEquip(LinkedListNode<Equip?> node)
    {
        return node.Value ?? throw new InvalidOperationException("The list node holds no equipment.");
    }

    internal static bool IsDecayingCargo(Equip equipment)
    {
        return equipment.GetType() == EquipType.Cargo && ((CargoEquip)equipment).GetDecayDamagePerSecond() != 0.0f;
    }

    internal static bool Visits(EquipTraverser traverser, Equip? equipment)
    {
        return equipment != null && (traverser.TypeMask & equipment.GetType()) != 0 &&
            (traverser.IncludeDestroyed || !equipment.IsDestroyed());
    }
}
