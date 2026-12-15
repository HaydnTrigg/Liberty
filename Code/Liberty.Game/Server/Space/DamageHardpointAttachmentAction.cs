namespace Liberty.Game.Server.Space;

public class DamageHardpointAttachmentAction : ServerFuseAction
{
    public DamageHardpointAttachmentAction()
    {
        Hitpoints = 0;
        Relative = true;
    }

    protected internal CacheString Hardpoint = new();
    protected internal int Hitpoints;

    protected internal bool Relative;

    public override FuseAction Clone()
    {
        DamageHardpointAttachmentAction action = new DamageHardpointAttachmentAction();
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

            if (ini.IsValue("hardpoint"))
            {
                Hardpoint = new CacheString(ini.GetValueString());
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
            RequiredOwner.DamageHardpointAttachment(Hardpoint, (float)Hitpoints, Relative, damage);
            RequiredOwner.ApplyDamageList(damage);
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(DamageHardpointAttachmentAction other)
    {
        base.CopyArchetypeProperties(other);
        Hardpoint = other.Hardpoint;
        Hitpoints = other.Hitpoints;
        Relative = other.Relative;
    }
}
