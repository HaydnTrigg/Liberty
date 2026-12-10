
namespace Liberty.Game.Common;

public partial class CMine : CProjectile
{
    public new static CMine? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CMINE_OBJECT) == CObject.Class.CMINE_OBJECT ? (CMine)@object : null;
    }

    public new static CMine? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public Archetype.Mine? minearch()
    {
        return (Archetype.Mine?)archetype;
    }
}
