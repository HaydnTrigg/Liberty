
namespace Liberty.Game.Common;

public partial class CCounterMeasure : CProjectile
{
    public new static CCounterMeasure? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CCOUNTERMEASURE_OBJECT) == CObject.Class.CCOUNTERMEASURE_OBJECT ? (CCounterMeasure)@object : null;
    }

    public new static CCounterMeasure? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public Archetype.CounterMeasure? countermeasure_arch()
    {
        return (Archetype.CounterMeasure?)archetype;
    }
}
