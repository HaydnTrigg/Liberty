
namespace Liberty.Game.Common;

public partial class CGuided : CMunition
{
    public new partial class CreateParms : CProjectile.CreateParms
    {
        public CreateParms()
        {
            target = null;
            subTarget = SUBOBJ_ID_NONE;
        }

        public IObjRW? target;
        public ushort subTarget;
    }

    public new static CGuided? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CGUIDED_OBJECT) == CObject.Class.CGUIDED_OBJECT ? (CGuided)@object : null;
    }

    public new static CGuided? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public Archetype.MotorData? get_motor_arch()
    {
        return motor;
    }

    public ushort get_sub_target()
    {
        return subTarget;
    }

    public IObjRW? get_target()
    {
        return target.get();
    }

    public bool motor_on()
    {
        return motor != null && age >= motor.delay && motor.lifetime + motor.delay >= age;
    }

    public void set_sub_target(ushort id)
    {
        if (munitionarch().is_guided())
        {
            subTarget = id;
        }
    }

    public void set_target(IObjRW? @object)
    {
        if (munitionarch().is_guided())
        {
            target.CopyFrom(@object);
        }
    }

    public Watcher<IObjRW> target = new();
    public ushort subTarget;
    public Archetype.MotorData? motor;
    public float age;
}
