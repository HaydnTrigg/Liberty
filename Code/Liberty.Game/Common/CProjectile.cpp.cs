
namespace Liberty.Game.Common;

public partial class CProjectile
{
    public CProjectile(CObject.Class object_class) : base(object_class)
    {
        owner = 0;
        ownerSafeTime = 0.0f;
    }

    public virtual void init(CProjectile.CreateParms parms)
    {
        owner = parms.owner;
        base.init(parms);
        lifetime = projarch().lifeTime;
        ownerSafeTime = projarch().ownerSafeTime;
    }

    public override int update(float delta, UpdateFlags flags)
    {
        base.update(delta, flags);
        lifetime -= delta;
        if (ownerSafeTime > 0.0f)
        {
            ownerSafeTime -= delta;
            if (ownerSafeTime <= 0.0f)
            {
                ownerSafeTime = 0.0f;
                expire_safe_time();
            }
        }
        return 0;
    }

    public bool is_owner_safe()
    {
        return ownerSafeTime < 0.0f || ownerSafeTime > 0.0f;
    }
}

