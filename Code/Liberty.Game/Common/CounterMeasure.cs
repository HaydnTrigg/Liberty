namespace Liberty.Game.Common;

public class CounterMeasure : Projectile
{
    public new static CounterMeasure? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.Countermeasure) == GameObject.Class.Countermeasure ? (CounterMeasure)@object : null;
    }

    public new static CounterMeasure? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public Archetype.CounterMeasure? CountermeasureArchetype()
    {
        return (Archetype.CounterMeasure?)archetype;
    }

    public CounterMeasure(GameObject.Class objectClass = GameObject.Class.Countermeasure) : base(objectClass)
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
        PhysicsSystem.CreateParameters parameters = new();
        parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner);
        parameters.Unmovable = false;
        parameters.Mass = CountermeasureArchetype().Mass;
        parameters.LinearDamping = CountermeasureArchetype().LinearDrag / CountermeasureArchetype().Mass;
        parameters.System = GetObjectDatabase().GetSystem().GetId();
        PhysicsSystem.MakePhysical(this, parameters);
        PhysicsSystem.AddToVelocity(this, velocity);
        PhysicsSystem.AddToLocalAngularVelocity(this, GetOrientation().Transpose() * angularVelocity);
    }
}
