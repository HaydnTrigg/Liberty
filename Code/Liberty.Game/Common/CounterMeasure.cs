using Liberty.Physics.World;

namespace Liberty.Game.Common;

public class CounterMeasure : Projectile
{
    public new static CounterMeasure? Cast(GameObject? @object)
    {
        return @object as CounterMeasure;
    }

    public new static CounterMeasure? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public Archetype.CounterMeasure CountermeasureArchetype()
    {
        return (Archetype.CounterMeasure)GetArchetype();
    }

    public CounterMeasure(GameObject.Class objectClass = GameObject.Class.Countermeasure) : base(objectClass)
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
        PhysicsSystem.CreateParameters parameters = new();
        parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner);
        parameters.Unmovable = false;
        parameters.Mass = CountermeasureArchetype().Mass;
        parameters.LinearDamping = CountermeasureArchetype().LinearDrag / CountermeasureArchetype().Mass;
        parameters.System = RequiredObjectDatabase.RequiredSystem.GetId();
        PhysicsSystem.MakePhysical(this, parameters);
        PhysicsSystem.AddToVelocity(this, velocity);
        PhysicsSystem.AddToLocalAngularVelocity(this, GetOrientation().Transpose() * angularVelocity);
    }
}
