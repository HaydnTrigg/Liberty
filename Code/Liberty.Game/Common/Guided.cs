namespace Liberty.Game.Common;

public class Guided : Munition
{
    public new class CreateParameters : Projectile.CreateParameters
    {
        public CreateParameters()
        {
            Target = null;
            SubTarget = SubObjectIds.None;
        }

        public SpaceObject? Target;
        public ushort SubTarget;
    }

    public new static Guided? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.Guided) == GameObject.Class.Guided ? (Guided)@object : null;
    }

    public new static Guided? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public Archetype.MotorData? GetMotor()
    {
        return Motor;
    }

    public ushort GetSubTarget()
    {
        return SubTarget;
    }

    public SpaceObject? GetTarget()
    {
        return Target.Get();
    }

    public void SetSubTarget(ushort id)
    {
        if (MunitionArchetype().IsGuided())
        {
            SubTarget = id;
        }
    }

    public void SetTarget(SpaceObject? @object)
    {
        if (MunitionArchetype().IsGuided())
        {
            Target.CopyFrom(@object);
        }
    }

    public Watcher<SpaceObject> Target = new();
    public ushort SubTarget;
    public Archetype.MotorData? Motor;
    public float Age;

    public Guided(GameObject.Class objectClass = GameObject.Class.Guided) : base(objectClass)
    {
        SubTarget = SubObjectIds.None;
        Motor = null;
    }

    protected override void Destruct()
    {
        Target.Delete();
        base.Destruct();
    }

    public void Initialize(Guided.CreateParameters parameters)
    {
        base.Initialize(parameters);
        Target.CopyFrom(parameters.Target);
        SubTarget = parameters.SubTarget;
        Age = 0.0f;
        Motor = !MunitionArchetype().MotorId.IsEmpty() ? Archetype.GetMotor(MunitionArchetype().MotorId.GetId()) : null;
    }

    public override int Update(float delta, UpdateFlags flags)
    {
        Age += delta;
        return base.Update(delta, flags);
    }

    public override void ExpireSafeTime()
    {
        PhysicsSystem.SetCollisionGroup(this, "");
    }

    public static bool SeekerCanSee(in Vector seekerPosition, in Vector targetPosition, in Vector heading, Archetype.Munition? munition)
    {
        Vector direction = targetPosition - seekerPosition;
        if (Vector.Dot(direction, direction) < munition.SeekerRange * munition.SeekerRange)
        {
            direction.Normalize();
            return Vector.Dot(direction, heading) >= munition.SeekerFovCosine;
        }
        return false;
    }

    public bool SeekerCanSee(in Vector position)
    {
        return SeekerCanSee(GetPosition(), position, -GetOrientation().GetK(), MunitionArchetype());
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        PhysicsSystem.CreateParameters parameters = new();
        parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner);
        parameters.Unmovable = false;
        parameters.Mass = archetype.Mass;
        parameters.LinearDamping = 0.0f;
        parameters.AngularDamping = default;
        parameters.System = GetObjectDatabase().GetSystem().GetId();
        PhysicsSystem.MakePhysical(this, parameters);
        PhysicsSystem.AddToVelocity(this, velocity);
        PhysicsSystem.AddToLocalAngularVelocity(this, GetOrientation().Transpose() * angularVelocity);
    }
}
