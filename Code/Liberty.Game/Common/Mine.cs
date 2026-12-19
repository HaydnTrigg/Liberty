using Liberty.Physics.World;

namespace Liberty.Game.Common;

public class Mine : Projectile
{
    public new static Mine? Cast(GameObject? @object)
    {
        return @object as Mine;
    }

    public new static Mine? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public Archetype.Mine MineArchetype()
    {
        return (Archetype.Mine)GetArchetype();
    }

    public Mine(GameObject.Class objectClass = GameObject.Class.Mine) : base(objectClass)
    {
    }

    public override int Update(float delta, UpdateLevel level)
    {
        return base.Update(delta, level);
    }

    public override void ExpireSafeTime()
    {
        PhysicsSystem.SetCollisionGroup(this, CollisionGroup.None);
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        PhysicsSystem.CreateParameters parms = new();
        parms.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner);
        parms.Unmovable = false;
        parms.Mass = MineArchetype().Mass;
        parms.LinearDamping = MineArchetype().LinearDrag / MineArchetype().Mass;
        parms.System = RequiredObjectDatabase.RequiredSystem.GetId();
        PhysicsSystem.MakePhysical(this, parms);
        PhysicsSystem.AddToVelocity(this, velocity);
        PhysicsSystem.AddToLocalAngularVelocity(this, GetOrientation().Transpose() * angularVelocity);
    }
}
