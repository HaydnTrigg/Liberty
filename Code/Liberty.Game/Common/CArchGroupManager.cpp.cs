
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CArchGroupManager_cpp;

public partial class CArchGroupManager
{
    protected virtual void Destruct()
    {
        if (Clear() != 0)
        {
            COMMON_WARNING("Common/CArchGroupManager.cpp", 22, "%s", "CArchGroupList: Destructing with ArchGroups still present");
        }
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

    public bool IsOnMap(ushort id, bool destroyed)
    {
        StdMap<ushort, CArchGroup?>.Iterator it = groups.find(id);
        if (it == groups.end())
        {
            return false;
        }
        return destroyed ? it.Value.second!.IsDestroyed() : true;
    }

    public CArchGroup? FindByName(in CacheString name)
    {
        foreach (ref var entry in groups)
        {
            if (entry.second!.Name().value == name.value && !entry.second.IsDead())
            {
                return entry.second;
            }
        }
        return null;
    }

    public CArchGroup? FindByID(ushort id)
    {
        StdMap<ushort, CArchGroup?>.Iterator it = groups.find(id);
        return it != groups.end() ? it.Value.second : null;
    }

    public CArchGroup? Traverse(CArchGrpTraverser traverser)
    {
        if (traverser.restart)
        {
            if (groups.size() == 0)
            {
                return null;
            }
            traverser.restart = false;
            traverser.current = groups.begin();
            return traverser.current.Value.second;
        }

        ++traverser.current;
        if (traverser.current == groups.end())
        {
            traverser.Restart();
            return null;
        }
        return traverser.current.Value.second;
    }

    public ushort InstToSubObjID(int instance)
    {
        ushort id = SUBOBJ_ID_NONE;
        if (instance != -1)
        {
            int best = MAX_GROUP_DEPTH;
            for (StdMap<ushort, CArchGroup?>.Iterator it = groups.begin(); it != groups.end() && best > 0; ++it)
            {
                int depth = it.Value.second!.InstDepthInGroup(instance);
                if (depth != -1 && depth < best)
                {
                    best = depth;
                    id = it.Value.second!.GetID();
                }
            }
        }
        return id;
    }

    public int Clear()
    {
        int count = groups.size();
        foreach (ref var entry in groups)
        {
            entry.second?.Delete();
        }
        groups.clear();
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

    public bool AddNewArchGroup(CArchGroup? group)
    {
        if (groups.find(group!.GetID()) == groups.end())
        {
            groups[group.GetID()] = group;
            return true;
        }
        COMMON_WARNING("Common/CArchGroupManager.cpp", 162, "CArchGroupList: Insertion failed: Group SUBOBJ_ID[%d] already on list", group.GetID());
        return false;
    }

    public bool DeleteArchGroup(ushort id)
    {
        StdMap<ushort, CArchGroup?>.Iterator it = groups.find(id);
        if (it == groups.end())
        {
            COMMON_WARNING("Common/CArchGroupManager.cpp", 172, "CArchGroupList: Removal failed: Group SUBOBJ_ID[%d] not on list", id);
            return false;
        }
        it.Value.second?.Delete();
        groups.erase(it);
        return true;
    }

    public bool DestroyGroups(DamageList damage, bool arg1)
    {
        foreach (ref var entry in damage.damageEntries)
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
        return DestroyDeadGroups();
    }

    public bool DestroyDeadGroups()
    {
        for (StdMap<ushort, CArchGroup?>.Iterator it = groups.begin(); it != groups.end(); ++it)
        {
            CArchGroup? entry = it.Value.second;
            if (!entry!.IsDestroyed() && entry.IsDead())
            {
                owner!.flush_animations();
                DestroyDeadGroup(entry);
            }
        }
        return true;
    }

    protected void DestroyLowerGroups(CArchGroup group)
    {
        for (StdMap<ushort, CArchGroup?>.Iterator it = groups.begin(); it != groups.end();)
        {
            CArchGroup? lower = it.Value.second;
            if (group.GetID() == lower!.GetID() || !group.IsInstInGroup(lower.GetRootIndex()))
            {
                ++it;
                continue;
            }

            if (lower.IsDead())
            {
                DestroyDeadGroup(lower);
                ++it;
            }
            else
            {
                COMMON_WARNING("Common/CArchGroupManager.cpp", 238, "DestroyLowerGroups(%s): Deleting UnDead lower group[%s].", group.Name().get_string(),
                    lower.Name().get_string());
                COMMON_WARNING("Common/CArchGroupManager.cpp", 239, "Dead DUMP: Inst:%d\t ID:%d", lower.GetRootIndex(), lower.GetID());

                it.Value.second?.Delete();
                it.Value.second = null;
                it = groups.erase(it);
            }
        }
    }

    protected void DestroyDeadGroup(CArchGroup group)
    {
        DestroyLowerGroups(group);
        group.Destroy();
    }
}

internal static partial class CArchGroupManager_cpp
{
}
