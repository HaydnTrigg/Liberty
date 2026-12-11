using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEquipManager_cpp;

public partial class CEquipTraverser
{
    public CEquipTraverser()
    {
        typeMask = EquipType.ALL;
        includeDestroyed = false;
        state = 0;
    }

    public CEquipTraverser(EquipType types)
    {
        typeMask = types;
        includeDestroyed = false;
        state = 0;
    }

    public CEquipTraverser(EquipType types, bool include_destroyed)
    {
        typeMask = types;
        includeDestroyed = include_destroyed;
        state = 0;
    }
}

public partial class CEquipManager
{
    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public void Init(CEqObj? @object)
    {
        if (owner == null)
        {
            owner = @object;
        }
    }

    public void AddNewEquipment(CEquip? equipment)
    {
        if ((equipment!.GetType() & EquipType.PASSIVE) != 0)
        {
            others.AddLast(equipment);
        }
        else
        {
            equip.AddLast(equipment);
        }
        if (is_decaying_cargo(equipment))
        {
            decayingCargo++;
        }
    }

    public void Clear()
    {
        Clear(others);
        Clear(equip);
        decayingCargo = 0;
    }

    private static void Clear(LinkedList<CEquip?> list)
    {
        for (LinkedListNode<CEquip?>? node = list.First; node != null; node = node.Next)
        {
            CEquip? equipment = node.Value;
            node.Value = null;
            equipment?.Delete();
        }
        list.Clear();
    }

    public void CleanUp()
    {
        CleanUp(others);
        CleanUp(equip);
    }

    private void CleanUp(LinkedList<CEquip?> list)
    {
        LinkedListNode<CEquip?>? node = list.First;
        while (node != null)
        {
            LinkedListNode<CEquip?>? next = node.Next;
            CEquip equipment = node.Value!;
            if (equipment.CanDelete())
            {
                if (is_decaying_cargo(equipment))
                {
                    decayingCargo--;
                }
                list.Remove(node);
                equipment.Delete();
            }
            node = next;
        }
    }

    public ushort InstToSubObjID(int instance)
    {
        if (instance == -1)
        {
            return SUBOBJ_ID_NONE;
        }
        CEquipTraverser traverser = new(EquipType.ATTACHED);
        CAttachedEquip? equipment;
        while ((equipment = (CAttachedEquip?)Traverse(traverser)) != null)
        {
            if (equipment.IsInstOnEquip(instance))
            {
                return equipment.GetID();
            }
        }
        return SUBOBJ_ID_NONE;
    }

    public CEquip? Traverse(CEquipTraverser traverser)
    {
        if (equip.Count == 0 && others.Count == 0)
        {
            return null;
        }

        while (true)
        {
            switch (traverser.state)
            {
            case 0:
                if (equip.Count != 0 && (traverser.typeMask & ~EquipType.PASSIVE) != 0)
                {
                    traverser.state = 1;
                    traverser.current = equip.First;
                    break;
                }
                traverser.state = 2;
                continue;
            case 1:
                traverser.current = traverser.current!.Next;
                if (traverser.current == null)
                {
                    traverser.state = 2;
                    continue;
                }
                break;
            case 2:
                if (others.Count != 0 && (traverser.typeMask & EquipType.PASSIVE) != 0)
                {
                    traverser.state = 3;
                    traverser.current = others.First;
                    break;
                }
                traverser.state = 0;
                return null;
            case 3:
                traverser.current = traverser.current!.Next;
                if (traverser.current == null)
                {
                    traverser.state = 0;
                    return null;
                }
                break;
            default:
                return null;
            }

            CEquip? equipment = traverser.current!.Value;
            if (visits(traverser, equipment))
            {
                return equipment;
            }
        }
    }

    public CEquip? ReverseTraverse(CEquipTraverser traverser)
    {
        if (equip.Count == 0 && others.Count == 0)
        {
            return null;
        }

        while (true)
        {
            switch (traverser.state)
            {
            case 0:
                if (others.Count != 0 && (traverser.typeMask & EquipType.PASSIVE) != 0)
                {
                    traverser.state = 3;
                    traverser.current = others.Last;
                    break;
                }
                traverser.state = 2;
                continue;
            case 3:
                if (traverser.current == others.First)
                {
                    traverser.state = 2;
                    continue;
                }
                traverser.current = traverser.current!.Previous;
                break;
            case 2:
                if (equip.Count != 0 && (traverser.typeMask & ~EquipType.PASSIVE) != 0)
                {
                    traverser.state = 1;
                    traverser.current = equip.Last;
                    break;
                }
                traverser.state = 0;
                return null;
            case 1:
                if (traverser.current == equip.First)
                {
                    traverser.state = 0;
                    return null;
                }
                traverser.current = traverser.current!.Previous;
                break;
            default:
                return null;
            }

            CEquip? equipment = traverser.current!.Value;
            if (visits(traverser, equipment))
            {
                return equipment;
            }
        }
    }

    public CExternalEquip? FindByHardpoint(in CacheString hardpoint)
    {
        CEquipTraverser traverser = new(EquipType.EXTERNAL);
        while (true)
        {
            CExternalEquip? equipment = (CExternalEquip?)Traverse(traverser);
            if (equipment == null)
            {
                return null;
            }
            if (string.Equals(equipment.GetParentHPName().get_string(), hardpoint.get_string(), StringComparison.OrdinalIgnoreCase))
            {
                return equipment;
            }
        }
    }

    public CEquip? FindByID(ushort id)
    {
        foreach (var equipment in equip)
        {
            if (equipment!.GetID() == id)
            {
                return equipment;
            }
        }
        foreach (var equipment in others)
        {
            if (equipment!.GetID() == id)
            {
                return equipment;
            }
        }
        return null;
    }

    public CEquip? FindFirst(EquipType types)
    {
        CEquipTraverser traverser = new(types);
        return Traverse(traverser);
    }
}

internal static partial class CEquipManager_cpp
{
    internal static bool is_decaying_cargo(CEquip? equipment)
    {
        return equipment!.GetType() == EquipType.CARGO && ((CECargo)equipment).GetDecayDamagePerSecond() != 0.0f;
    }

    internal static bool visits(CEquipTraverser traverser, CEquip? equipment)
    {
        return equipment != null && (traverser.typeMask & equipment.GetType()) != 0 &&
            (traverser.includeDestroyed || !equipment.IsDestroyed());
    }
}
