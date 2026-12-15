namespace Liberty.Game.Server.Space;

public class DamageGroupAction : ServerFuseAction
{
    public DamageGroupAction()
    {
        Hitpoints = 0;
        Relative = true;
    }

    protected internal CacheString GroupName = new();
    protected internal int Hitpoints;

    protected internal bool Relative;

    public override FuseAction Clone()
    {
        DamageGroupAction action = new DamageGroupAction();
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
            else if (ini.IsValue("damage_type"))
            {
                Relative = IsRelative(ini.GetValueString(), false);
            }
            else if (ini.IsValue("hitpoints"))
            {
                Hitpoints = ini.GetValueInt(0);
            }
        }
        return true;
    }

    public override void Trigger(ObjectId @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
            RequiredOwner.DamageGroup(GroupName, (float)Hitpoints, Relative, damage);
            RequiredOwner.ApplyDamageList(damage);
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(DamageGroupAction other)
    {
        base.CopyArchetypeProperties(other);
        GroupName = other.GroupName;
        Hitpoints = other.Hitpoints;
        Relative = other.Relative;
    }
}
