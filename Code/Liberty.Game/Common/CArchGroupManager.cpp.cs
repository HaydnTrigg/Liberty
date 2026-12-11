using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CArchGroupManager
{
    protected virtual void Destruct()
    {
        if (Clear() != 0)
        {
            COMMON_WARNING("Common/CArchGroupManager.cpp", 22, "CArchGroupList: Destructing with ArchGroups still present");
        }
    }

    public void Delete() => Destruct();

    public void Init(CEqObj? @object)
    {
        if (owner == null)
        {
            owner = @object;
        }
    }

    public CArchGroup? FindByName(in CacheString name)
    {
        foreach (CArchGroup group in groups.Values)
        {
            if (group.Name().value == name.value && !group.IsDead())
            {
                return group;
            }
        }
        return null;
    }

    public CArchGroup? FindByID(ushort id)
    {
        return groups.TryGetValue(id, out CArchGroup? group) ? group : null;
    }

    private int UpperBound(ushort id)
    {
        IList<ushort> ids = groups.Keys;
        int low = 0;
        int high = ids.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (ids[middle] <= id)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }

    public CArchGroup? Traverse(CArchGrpTraverser traverser)
    {
        int index;
        if (traverser.restart)
        {
            if (groups.Count == 0)
            {
                return null;
            }
            traverser.restart = false;
            index = 0;
        }
        else
        {
            index = UpperBound(traverser.current);
            if (index == groups.Count)
            {
                traverser.Restart();
                return null;
            }
        }
        traverser.current = groups.Keys[index];
        return groups.Values[index];
    }

    public ushort InstToSubObjID(int instance)
    {
        ushort id = SUBOBJ_ID_NONE;
        if (instance != -1)
        {
            int best = MAX_GROUP_DEPTH;
            foreach (CArchGroup group in groups.Values)
            {
                if (best <= 0)
                {
                    break;
                }
                int depth = group.InstDepthInGroup(instance);
                if (depth != -1 && depth < best)
                {
                    best = depth;
                    id = group.GetID();
                }
            }
        }
        return id;
    }

    public int Clear()
    {
        int count = groups.Count;
        foreach (CArchGroup group in groups.Values)
        {
            group.Delete();
        }
        groups.Clear();
        return count;
    }

    public int NumLiving()
    {
        int count = 0;
        CArchGrpTraverser traverser = new();
        CArchGroup? group;
        while ((group = Traverse(traverser)) != null)
        {
            if (!group.IsDead())
            {
                count++;
            }
        }
        return count;
    }

    public void AddNewArchGroup(CArchGroup? group)
    {
        if (groups.TryAdd(group!.GetID(), group))
        {
            return;
        }
        COMMON_WARNING("Common/CArchGroupManager.cpp", 162, $"CArchGroupList: Insertion failed: Group SUBOBJ_ID[{group.GetID()}] already on list");
    }

    public void DestroyGroups(DamageList damage)
    {
        foreach (DamageEntry entry in damage.damageEntries)
        {
            if (!SubObjectID.IsArchGroupID(entry.subObj) || entry.fate == DamageEntry.SubObjFate.SOF_ALIVE)
            {
                continue;
            }

            CArchGroup? group = FindByID(entry.subObj);
            if (group != null && !group.IsDead())
            {
                group.Kill(entry.fate);
            }
        }
        DestroyDeadGroups();
    }

    public void DestroyDeadGroups()
    {
        for (int index = 0; index < groups.Count;)
        {
            ushort id = groups.Keys[index];
            CArchGroup entry = groups.Values[index];
            if (!entry.IsDestroyed() && entry.IsDead())
            {
                owner!.flush_animations();
                DestroyDeadGroup(entry);
            }
            index = UpperBound(id);
        }
    }

    protected void DestroyLowerGroups(CArchGroup group)
    {
        for (int index = 0; index < groups.Count;)
        {
            ushort id = groups.Keys[index];
            CArchGroup lower = groups.Values[index];
            if (group.GetID() == lower.GetID() || !group.IsInstInGroup(lower.GetRootIndex()))
            {
                index = UpperBound(id);
                continue;
            }

            if (lower.IsDead())
            {
                DestroyDeadGroup(lower);
            }
            else
            {
                COMMON_WARNING("Common/CArchGroupManager.cpp", 238, $"DestroyLowerGroups({group.Name().get_string()}): Deleting UnDead lower group[{lower.Name().get_string()}].");
                COMMON_WARNING("Common/CArchGroupManager.cpp", 239, $"Dead DUMP: Inst:{lower.GetRootIndex()}	 ID:{lower.GetID()}");

                lower.Delete();
                groups.Remove(id);
            }
            index = UpperBound(id);
        }
    }

    protected void DestroyDeadGroup(CArchGroup group)
    {
        DestroyLowerGroups(group);
        group.Destroy();
    }
}

