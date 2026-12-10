
namespace Liberty.Game.Common;

public abstract partial class CMunition : CProjectile
{
    public CMunition(CObject.Class object_class) : base(object_class)
    {
    }

    public Archetype.Munition? munitionarch()
    {
        return (Archetype.Munition?)archetype;
    }

    public new static CMunition? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CMUNITION_MASK) == CObject.Class.CMUNITION_MASK ? (CMunition)@object : null;
    }

    public new static CMunition? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }
}
