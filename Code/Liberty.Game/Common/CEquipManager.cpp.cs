
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEquipManager_cpp;

public partial class CEquipTraverser
{
    public CEquipTraverser()
    {
        typeMask = -1;
        includeDestroyed = false;
        state = 0;
    }

    public CEquipTraverser(int types)
    {
        typeMask = types;
        includeDestroyed = false;
        state = 0;
    }

    public CEquipTraverser(int types, bool include_destroyed)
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

    public bool Init(CEqObj? @object)
    {
        if (owner == null)
        {
            owner = @object;
        }
        return owner != null;
    }

    public bool AddNewEquipment(CEquip? equipment)
    {
        if ((equipment!.GetType() & CEquip.PASSIVE_TYPES) != 0)
        {
            others.push_back(equipment);
        }
        else
        {
            equip.push_back(equipment);
        }
        if (is_decaying_cargo(equipment))
        {
            decayingCargo++;
        }
        return true;
    }

    public void Clear()
    {
        Clear(others);
        Clear(equip);
        decayingCargo = 0;
    }

    private static void Clear(StdList<CEquip?> list)
    {
        foreach (ref var slot in list)
        {
            CEquip? equipment = slot;
            slot = null;
            equipment?.Delete();
        }
        list.clear();
    }

    public int CleanUp()
    {
        return CleanUp(others) + CleanUp(equip);
    }

    private int CleanUp(StdList<CEquip?> list)
    {
        int count = 0;
        StdList<CEquip?>.Iterator it = list.begin();
        while (it != list.end())
        {
            if (it.Value!.CanDelete())
            {
                CEquip? equipment = it.Value;
                if (is_decaying_cargo(equipment))
                {
                    decayingCargo--;
                }
                it = list.erase(it);
                equipment!.Delete();
                count++;
            }
            else
            {
                ++it;
            }
        }
        return count;
    }

    public ushort InstToSubObjID(int instance)
    {
        if (instance == -1)
        {
            return SUBOBJ_ID_NONE;
        }
        CEquipTraverser traverser = new((int)CEquip.ATTACHED_TYPES);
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
        if (equip.size() == 0 && others.size() == 0)
        {
            return null;
        }

        while (true)
        {
            switch (traverser.state)
            {
            case 0:
                if (equip.size() != 0 && ((uint)traverser.typeMask & ~CEquip.PASSIVE_TYPES) != 0)
                {
                    traverser.state = 1;
                    traverser.current = equip.begin();
                    break;
                }
                traverser.state = 2;
                continue;
            case 1:
                ++traverser.current;
                if (traverser.current == equip.end())
                {
                    traverser.state = 2;
                    continue;
                }
                break;
            case 2:
                if (others.size() != 0 && ((uint)traverser.typeMask & CEquip.PASSIVE_TYPES) != 0)
                {
                    traverser.state = 3;
                    traverser.current = others.begin();
                    break;
                }
                traverser.state = 0;
                return null;
            case 3:
                ++traverser.current;
                if (traverser.current == others.end())
                {
                    traverser.state = 0;
                    return null;
                }
                break;
            default:
                return null;
            }

            CEquip? equipment = traverser.current.Value;
            if (visits(traverser, equipment))
            {
                return equipment;
            }
        }
    }

    public CEquip? ReverseTraverse(CEquipTraverser traverser)
    {
        if (equip.size() == 0 && others.size() == 0)
        {
            return null;
        }

        while (true)
        {
            switch (traverser.state)
            {
            case 0:
                if (others.size() != 0 && ((uint)traverser.typeMask & CEquip.PASSIVE_TYPES) != 0)
                {
                    traverser.state = 3;
                    traverser.current = others.end();
                    --traverser.current;
                    break;
                }
                traverser.state = 2;
                continue;
            case 3:
                if (traverser.current == others.begin())
                {
                    traverser.state = 2;
                    continue;
                }
                --traverser.current;
                break;
            case 2:
                if (equip.size() != 0 && ((uint)traverser.typeMask & ~CEquip.PASSIVE_TYPES) != 0)
                {
                    traverser.state = 1;
                    traverser.current = equip.end();
                    --traverser.current;
                    break;
                }
                traverser.state = 0;
                return null;
            case 1:
                if (traverser.current == equip.begin())
                {
                    traverser.state = 0;
                    return null;
                }
                --traverser.current;
                break;
            default:
                return null;
            }

            CEquip? equipment = traverser.current.Value;
            if (visits(traverser, equipment))
            {
                return equipment;
            }
        }
    }

    public CExternalEquip? FindByHardpoint(in CacheString hardpoint)
    {
        CEquipTraverser traverser = new((int)CEquip.EXTERNAL_TYPES);
        while (true)
        {
            CExternalEquip? equipment = (CExternalEquip?)Traverse(traverser);
            if (equipment == null)
            {
                return null;
            }
            if (CRuntime.StrICmp(equipment.GetParentHPName().get_string(), hardpoint.get_string()) == 0)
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

    public CEquip? FindFirst(uint types)
    {
        CEquipTraverser traverser = new((int)types);
        return Traverse(traverser);
    }

    public bool VerifyListSync(EquipDescList list)
    {
        foreach (var desc in list.equip)
        {
            CEquip? equipment = FindByID(desc.get_id());
            if (equipment == null || desc.get_arch_id() != equipment.EquipArch()!.get_id() ||
                !(global::System.Math.Abs((double)(desc.get_status() - equipment.GetRelativeHealth())) < 0.001))
            {
                return false;
            }

            CExternalEquip? external = CExternalEquip.cast(equipment);
            if (external != null && CRuntime.StrICmp(desc.get_hardpoint().get_string(), external.GetParentHPName().get_string()) != 0)
            {
                return false;
            }
        }

        CEquipTraverser traverser = new();
        CEquip? equipment2;
        while ((equipment2 = Traverse(traverser)) != null)
        {
            EquipDesc desc = new();
            if (equipment2.GetEquipDesc(desc) && list.find_equipment_item(equipment2.GetID()) == null)
            {
                return false;
            }
        }
        return true;
    }
}

internal static partial class CEquipManager_cpp
{
    internal static bool is_decaying_cargo(CEquip? equipment)
    {
        return equipment!.GetType() == CEquip.CARGO_TYPE && ((CECargo)equipment).GetDecayDamagePerSecond() != 0.0f;
    }

    internal static bool visits(CEquipTraverser traverser, CEquip? equipment)
    {
        return equipment != null && ((uint)traverser.typeMask & equipment.GetType()) != 0 &&
            (traverser.includeDestroyed || !equipment.IsDestroyed());
    }
}
