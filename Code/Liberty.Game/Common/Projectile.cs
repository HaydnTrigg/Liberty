namespace Liberty.Game.Common;

public abstract class Projectile : SimpleObject
{
    public new class CreateParameters : SimpleObject.CreateParameters
    {
        public CreateParameters()
        {
            Owner = 0;
        }

        public uint Owner;
    }

    public bool IsAlive()
    {
        return Lifetime >= 0.0f;
    }

    public abstract void ExpireSafeTime();

    public new static Projectile? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.ProjectileMask) == GameObject.Class.ProjectileMask ? (Projectile)@object : null;
    }

    public new static Projectile? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public ref readonly uint GetOwner()
    {
        return ref Owner;
    }

    public Archetype.Projectile? ProjectileArchetype()
    {
        return (Archetype.Projectile?)archetype;
    }

    public uint Owner;
    public float Lifetime;
    public float OwnerSafeTime;

    public Projectile(GameObject.Class objectClass) : base(objectClass)
    {
        Owner = 0;
        OwnerSafeTime = 0.0f;
    }

    public virtual void Initialize(Projectile.CreateParameters parameters)
    {
        Owner = parameters.Owner;
        base.Initialize(parameters);
        Lifetime = ProjectileArchetype().LifeTime;
        OwnerSafeTime = ProjectileArchetype().OwnerSafeTime;
    }

    public override int Update(float delta, UpdateFlags flags)
    {
        base.Update(delta, flags);
        Lifetime -= delta;
        if (OwnerSafeTime > 0.0f)
        {
            OwnerSafeTime -= delta;
            if (OwnerSafeTime <= 0.0f)
            {
                OwnerSafeTime = 0.0f;
                ExpireSafeTime();
            }
        }
        return 0;
    }

    public bool IsOwnerSafe()
    {
        return OwnerSafeTime < 0.0f || OwnerSafeTime > 0.0f;
    }
}
