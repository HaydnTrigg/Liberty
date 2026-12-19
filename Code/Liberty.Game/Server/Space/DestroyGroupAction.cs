using System;

namespace Liberty.Game.Server.Space;

public class DestroyGroupAction : ServerFuseAction
{
    public DestroyGroupAction()
    {
        Fate = DamageEntry.SubObjectFate.Alive;
    }

    protected internal CacheString GroupName = new();
    protected internal DamageEntry.SubObjectFate Fate;

    public override FuseAction Clone()
    {
        DestroyGroupAction action = new DestroyGroupAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.IsValue("group_name"))
            {
                GroupName = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("fate"))
            {
                ReadFate(ini.GetValueString(), ref Fate, false);
            }
        }
        return true;
    }

    public override void Trigger(ObjectId @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            if (string.Equals(GroupName, s_randomName, StringComparison.OrdinalIgnoreCase))
            {
                EquippedObject equippedObject = RequiredOwner.CommonEquippedObject();
                int living = equippedObject.CollisionGroupManager.CountLiving();
                if (living > 0)
                {
                    int pick = GameRandom.Next(living);
                    int count = 0;
                    CollisionGroupTraverser traverser = new CollisionGroupTraverser();
                    for (CollisionGroupInstance? group = equippedObject.CollisionGroupManager.Traverse(traverser); group != null;
                        group = equippedObject.CollisionGroupManager.Traverse(traverser))
                    {
                        if (group.State != CollisionGroupStatus.Dead && group.State != CollisionGroupStatus.Destroyed && ++count == pick)
                        {
                            GroupName = group.Name();
                            break;
                        }
                    }
                }
                else
                {
                    GroupName.Clear();
                }
            }

            if (!string.IsNullOrEmpty(GroupName.Value))
            {
                DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
                RequiredOwner.DestroyGroup(GroupName, Fate, damage);
                RequiredOwner.ApplyDamageList(damage);
            }
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(DestroyGroupAction other)
    {
        base.CopyArchetypeProperties(other);
        GroupName = other.GroupName;
        Fate = other.Fate;
    }
}
