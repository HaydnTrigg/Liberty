namespace Liberty.Game.Common;

public class Mine : Projectile
{
    public new static Mine? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.Mine) == GameObject.Class.Mine ? (Mine)@object : null;
    }

    public new static Mine? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public Archetype.Mine? MineArchetype()
    {
        return (Archetype.Mine?)archetype;
    }

    public Mine(GameObject.Class objectClass = GameObject.Class.Mine) : base(objectClass)
    {
    }

    public override int Update(float delta, UpdateFlags flags)
    {
        return base.Update(delta, flags);
    }

    public override void ExpireSafeTime()
    {
        PhysicsSystem.SetCollisionGroup(this, "");
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        PhysicsSystem.CreateParameters parms = new();
        parms.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner);
        parms.Unmovable = false;
        parms.Mass = MineArchetype().Mass;
        parms.LinearDamping = MineArchetype().LinearDrag / MineArchetype().Mass;
        parms.System = GetObjectDatabase().GetSystem().GetId();
        PhysicsSystem.MakePhysical(this, parms);
        PhysicsSystem.AddToVelocity(this, velocity);
        PhysicsSystem.AddToLocalAngularVelocity(this, GetOrientation().Transpose() * angularVelocity);
    }
}
