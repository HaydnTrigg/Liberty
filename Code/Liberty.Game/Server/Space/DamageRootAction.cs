namespace Liberty.Game.Server.Space;

public class DamageRootAction : ServerFuseAction
{
    public DamageRootAction()
    {
        Hitpoints = 0;
        Relative = true;
    }

    protected internal int Hitpoints;

    protected internal bool Relative;

    public override FuseAction Clone()
    {
        DamageRootAction action = new DamageRootAction();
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

            if (ini.IsValue("damage_type"))
            {
                Relative = IsRelative(ini.GetValueString(), true);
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
            RequiredOwner.DamageRoot((float)Hitpoints, Relative, damage);
            RequiredOwner.ApplyDamageList(damage);
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(DamageRootAction other)
    {
        base.CopyArchetypeProperties(other);
        Hitpoints = other.Hitpoints;
        Relative = other.Relative;
    }
}
