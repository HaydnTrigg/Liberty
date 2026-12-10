
namespace Liberty.Game.Common;

public partial class CDynamicAsteroid : CObject
{
    public partial class CreateParms
    {
        public uint system;
        public Vector velocity;
        public Vector angularVelocity;
    }

    public new static CDynamicAsteroid? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CDYNAMICASTEROID_OBJECT) == CObject.Class.CDYNAMICASTEROID_OBJECT ? (CDynamicAsteroid)@object : null;
    }

    public new static CDynamicAsteroid? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }
}
