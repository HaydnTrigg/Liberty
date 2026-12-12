using System.Collections.Generic;

namespace Liberty.Game.Common;

public class CollisionGroupManager
{
    public CollisionGroupManager()
    {
        Owner = null;
    }

    protected const int MaxGroupDepth = 0x7FFF;
    public EquippedObject? Owner;
    public SortedList<ushort, CollisionGroupInstance> Groups = [];

    protected virtual void Destruct()
    {
        if (Clear() != 0)
        {
            GameLog.Warning("CollisionGroupManager: destroyed with collision groups still present");
        }
    }

    public void Delete() => Destruct();

    public void Initialize(EquippedObject? @object)
    {
        if (Owner == null)
        {
            Owner = @object;
        }
    }

    public CollisionGroupInstance? FindByName(in CacheString name)
    {
        foreach (CollisionGroupInstance group in Groups.Values)
        {
            if (group.Name().Value == name.Value && !group.IsDead())
            {
                return group;
            }
        }
        return null;
    }

    public CollisionGroupInstance? FindById(ushort id)
    {
        return Groups.TryGetValue(id, out CollisionGroupInstance? group) ? group : null;
    }

    private int UpperBound(ushort id)
    {
        IList<ushort> ids = Groups.Keys;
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

    public CollisionGroupInstance? Traverse(CollisionGroupTraverser traverser)
    {
        int index;
        if (traverser.RestartPending)
        {
            if (Groups.Count == 0)
            {
                return null;
            }
            traverser.RestartPending = false;
            index = 0;
        }
        else
        {
            index = UpperBound(traverser.Current);
            if (index == Groups.Count)
            {
                traverser.Restart();
                return null;
            }
        }
        traverser.Current = Groups.Keys[index];
        return Groups.Values[index];
    }

    public ushort InstanceToSubObjectId(int instance)
    {
        ushort id = SubObjectIds.None;
        if (instance != -1)
        {
            int best = MaxGroupDepth;
            foreach (CollisionGroupInstance group in Groups.Values)
            {
                if (best <= 0)
                {
                    break;
                }
                int depth = group.InstanceDepthInGroup(instance);
                if (depth != -1 && depth < best)
                {
                    best = depth;
                    id = group.GetId();
                }
            }
        }
        return id;
    }

    public int Clear()
    {
        int count = Groups.Count;
        foreach (CollisionGroupInstance group in Groups.Values)
        {
            group.Delete();
        }
        Groups.Clear();
        return count;
    }

    public int CountLiving()
    {
        int count = 0;
        CollisionGroupTraverser traverser = new();
        CollisionGroupInstance? group;
        while ((group = Traverse(traverser)) != null)
        {
            if (!group.IsDead())
            {
                count++;
            }
        }
        return count;
    }

    public void AddGroup(CollisionGroupInstance? group)
    {
        if (Groups.TryAdd(group!.GetId(), group))
        {
            return;
        }
        GameLog.Warning($"CollisionGroupManager: insertion failed: group {group.GetId()} already on the list");
    }

    public void DestroyGroups(DamageList damage)
    {
        foreach (DamageEntry entry in damage.DamageEntries)
        {
            if (!SubObjectIds.IsCollisionGroupId(entry.SubObjectId) || entry.Fate == DamageEntry.SubObjectFate.Alive)
            {
                continue;
            }

            CollisionGroupInstance? group = FindById(entry.SubObjectId);
            if (group != null && !group.IsDead())
            {
                group.Kill(entry.Fate);
            }
        }
        DestroyDeadGroups();
    }

    public void DestroyDeadGroups()
    {
        for (int index = 0; index < Groups.Count;)
        {
            ushort id = Groups.Keys[index];
            CollisionGroupInstance entry = Groups.Values[index];
            if (!entry.IsDestroyed() && entry.IsDead())
            {
                Owner!.FlushAnimations();
                DestroyDeadGroup(entry);
            }
            index = UpperBound(id);
        }
    }

    protected void DestroyLowerGroups(CollisionGroupInstance group)
    {
        for (int index = 0; index < Groups.Count;)
        {
            ushort id = Groups.Keys[index];
            CollisionGroupInstance lower = Groups.Values[index];
            if (group.GetId() == lower.GetId() || !group.IsInstanceInGroup(lower.GetRootIndex()))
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
                GameLog.Warning($"DestroyLowerGroups({group.Name().GetString()}): Deleting UnDead lower group[{lower.Name().GetString()}].");
                GameLog.Warning($"Dead DUMP: Inst:{lower.GetRootIndex()}	 ID:{lower.GetId()}");

                lower.Delete();
                Groups.Remove(id);
            }
            index = UpperBound(id);
        }
    }

    protected void DestroyDeadGroup(CollisionGroupInstance group)
    {
        DestroyLowerGroups(group);
        group.Destroy();
    }
}
