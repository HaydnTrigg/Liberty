namespace Liberty.Game.Server.Space;

public class DumpCargoAction : ServerFuseAction
{
    protected internal CacheString OriginHardpoint = new();

    public override FuseAction? Clone()
    {
        DumpCargoAction action = new DumpCargoAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (!ReadFuseActionValue(ini) && ini.IsValue("origin_hardpoint"))
            {
                OriginHardpoint = new CacheString(ini.GetValueString(0));
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
            Owner.DumpCargo(OriginHardpoint, damage);
            Owner.ApplyDamageList(damage);
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(DumpCargoAction other)
    {
        base.CopyArchetypeProperties(other);
        OriginHardpoint = other.OriginHardpoint;
    }
}
