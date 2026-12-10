
namespace Liberty.Game.Common;

public abstract partial class CProjectile : CSimple
{
    public new partial class CreateParms : CSimple.CreateParms
    {
        public CreateParms()
        {
            owner = 0;
        }

        public uint owner;
    }

    public bool is_alive()
    {
        return lifetime >= 0.0f;
    }

    public virtual void set_dead()
    {
        lifetime = -1.0f;
    }

    public abstract void expire_safe_time();

    public new static CProjectile? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CPROJECTILE_MASK) == CObject.Class.CPROJECTILE_MASK ? (CProjectile)@object : null;
    }

    public new static CProjectile? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public ref readonly uint get_owner()
    {
        return ref owner;
    }

    public Archetype.Projectile? projarch()
    {
        return (Archetype.Projectile?)archetype;
    }

    public uint owner;
    public float lifetime;
    public float ownerSafeTime;
}
