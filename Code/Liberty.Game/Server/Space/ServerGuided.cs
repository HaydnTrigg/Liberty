using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Server.Space;

public class ServerGuided : ServerMunition, PhysicsSystem.IController, PhysicsSystem.IPhantomCallback
{
    public virtual void Leave(GameObject @object)
    {
    }

    public PhysicsSystem.Phantom? Phantom;

    public bool Triggered;

    public ObjectId Killer;

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public ServerGuided()
    {
        Phantom = null;
        Triggered = false;
        Killer = ObjectId.None;
    }

    protected override void Destruct()
    {
        base.Kill();
        PhysicsSystem.DestroyPhantom(Phantom);
        Phantom = null;
        ControllerState.Delete();
        base.Destruct();
    }

    public override ObjectType GetObjectType()
    {
        return ObjectType.Guided;
    }

    public override void CreateCommonObject(Archetype.Root archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Guided);
        archetype.CreateInstance(CommonSimpleObject());
        EngineHost.Engine.UpdateInstance(CommonSimpleObject().Index, 0.0f);
        CommonSimpleObject().Open(archetype);
    }

    public override void LinkCommonObject(ObjectId id)
    {
        Link.CommonObject = GameObject.Find(id, GameObject.Class.Guided);
    }

    public void GetTargetPosition(ref Vector position)
    {
        Guided guided = (Guided)CommonSimpleObject();
        SpaceObject? target = guided.GetTarget();
        if (target != null)
        {
            EquippedObject? equippedObject = target.GetCommonObject() as EquippedObject;
            if (equippedObject == null || guided.GetSubTarget() == SubObjectIds.None ||
                !equippedObject.GetSubObjectCenterOfMass(guided.GetSubTarget(), ref position))
            {
                position = target.GetCenterOfMass();
            }
        }
    }

    public void GetTargetVelocity(ref Vector velocity)
    {
        Guided guided = (Guided)CommonSimpleObject();
        SpaceObject? target = guided.GetTarget();
        if (target != null)
        {
            EquippedObject? equippedObject = target.GetCommonObject() as EquippedObject;
            if (equippedObject == null || guided.GetSubTarget() == SubObjectIds.None ||
                !equippedObject.GetSubObjectVelocity(guided.GetSubTarget(), ref velocity))
            {
                velocity = target.GetVelocity();
            }
        }
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        Guided guided = (Guided)CommonSimpleObject();
        guided.Update(delta, UpdateLevel.Full);
        if (!guided.IsAlive())
        {
            ObjectDestroyed(DestroyType.Fuse, ObjectId.None);
            return !IsDead();
        }

        if (!PhysicsSystem.GetPhantomCollisionState(Phantom))
        {
            PhysicsSystem.SetPhantomCollisionState(Phantom, true);
        }
        else if (Triggered)
        {
            ObjectDestroyed(DestroyType.Fuse, Killer);
        }

        ((PhysicsSystem.IController)this).Wakeup();

        if (MunitionArchetype(CommonSimpleObject()).Seeker == Archetype.Munition.SeekerType.Lock && guided.GetTarget() != null)
        {
            Vector position = default;
            GetTargetPosition(ref position);
            if (guided.SeekerCanSee(position))
            {
                Vector velocity = default;
                GetTargetVelocity(ref velocity);
                Steer(position, velocity);
            }
            else
            {
                SetTarget(null, SubObjectIds.None, ClientId.None);
            }
        }
        return !IsDead();
    }

    public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
    {
        damage.SetDestroyed(true);
    }

    public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
    {
        if (impact.Munition.Seeker != Archetype.Munition.SeekerType.None)
        {
            damage.SetDestroyed(true);
        }
        else
        {
            base.ProcessMunitionImpact(impact, damage);
        }
    }

    public override void ProcessCollision(ObjectCollision collision)
    {
        if (collision.Other.GetId() == ObjectId.None || collision.Other.CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
        {
            return;
        }

        MunitionCollisionInfo collisionInfo = new MunitionCollisionInfo();
        collisionInfo.Munition = CommonSimpleObject().GetArchetype().GetId();
        collisionInfo.Attacker = ((Guided)CommonSimpleObject()).GetOwner();
        collisionInfo.Target = collision.Other.GetId();
        collisionInfo.TargetSubObject = collision.OtherSubObject;
        RequiredSystem.MunitionCollision(collisionInfo);
    }

    public void Start()
    {
        PhysicsSystem.IController.Register(this, CommonSimpleObject());

        float detonationDistanceSquared = MunitionArchetype(CommonSimpleObject()).DetonationDistanceSquared;
        if (detonationDistanceSquared > 0.0f)
        {
            PhysicsSystem.PhantomParameters parameters = new PhysicsSystem.PhantomParameters();
            parameters.System = RequiredSystem.GetId();
            parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(CommonSimpleObject());
            parameters.Position = GetPosition();
            parameters.Callback = this;
            parameters.FullCollision = true;
            PhysicsSystem.CreatePhantom(parameters, global::System.MathF.Sqrt(detonationDistanceSquared), ref Phantom);
            PhysicsSystem.AttachPhantom(CommonSimpleObject(), Phantom);
        }
    }

    public override bool ObjectDestroyed(DestroyType type, ObjectId killerId)
    {
        base.ObjectDestroyed(type, killerId);

        Archetype.Root? archetype = CommonSimpleObject().GetArchetype();
        if (type == DestroyType.Fuse && RequiredSystem.Find(killerId, [ObjectType.Countermeasure]) == null && !archetype.ExplosionArchetype.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent { Explosion = explosion };
                @event.SourceId = GetId();
                @event.AttackerId = ((Guided)CommonSimpleObject()).GetOwner();
                @event.Cause = MunitionArchetype(CommonSimpleObject()).CruiseDisruptor ? DamageCause.CruiseDisruptor : DamageCause.Missile;
                @event.Position = GetPosition();
                RequiredSystem.Explosion(@event);
            }
        }
        return true;
    }

    public void Steer(in Vector position, in Vector velocity)
    {
        Vector offset = position - GetPosition();
        Vector relative = velocity - GetVelocity();
        if (Vector.Dot(relative, offset) < 0.0f)
        {
            Vector axis = Vector.Cross(offset, relative);
            float distanceSquared = offset.MagnitudeSquared();
            if (distanceSquared >= 0.0001f)
            {
                Vector rate = axis * (float)(1.0 / distanceSquared) * GuidedTurnRate;
                float maxRate = MunitionArchetype(CommonSimpleObject()).MaxAngularVelocity;
                if (rate.Magnitude() > maxRate)
                {
                    rate.Normalize();
                    rate = rate * maxRate;
                }

                Vector spin = -PhysicsSystem.GetLocalAngularVelocity(CommonSimpleObject());
                Matrix3 rotation = CommonSimpleObject().GetOrientation().Transpose();
                PhysicsSystem.AddToLocalAngularVelocity(CommonSimpleObject(), spin + rotation * rate);
            }
        }

        Vector current = GetVelocity();
        Vector forward = -GetOrientation().GetK();
        if (Vector.Dot(forward, current) > 0.0)
        {
            float speed = global::System.MathF.Sqrt(current.MagnitudeSquared());
            Vector forwardAxis = GetOrientation().GetK();
            PhysicsSystem.AddToVelocity(CommonSimpleObject(), -forwardAxis * speed + -current);
        }
    }

    public virtual void Enter(GameObject @object)
    {
        SimpleObject? root = Hierarchy.GetRoot(@object) as SimpleObject;
        ObjectId id = root != null ? root.GetId() : ObjectId.None;
        Guided guided = (Guided)CommonSimpleObject();
        if (id == ObjectId.None || id != guided.GetOwner() || !guided.IsOwnerSafe())
        {
            Triggered = true;
            Killer = id;
        }
    }

    public virtual void Simulate(float delta)
    {
        Guided guided = (Guided)CommonSimpleObject();
        if (MotorOn(guided, out Archetype.MotorData? motor))
        {
            ((PhysicsSystem.IController)this).Push(GetOrientation().GetK(), -(GetMass() * motor.Acceleration * delta));
        }
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, ClientId client)
    {
        if (client == ClientId.Local)
        {
            client = ClientId.None;
        }

        Guided guided = (Guided)CommonSimpleObject();
        if (guided.MunitionArchetype().Seeker == Archetype.Munition.SeekerType.None)
        {
            return;
        }

        bool changed = false;
        if (!GameMode.IsSinglePlayer() || client == ClientId.None)
        {
            if (guided.GetTarget() != target || guided.GetSubTarget() != subObject)
            {
                changed = true;
                guided.Target.CopyFrom(target);
                guided.SubTarget = subObject;
            }
        }

        if (client != ClientId.None || changed)
        {
            RequiredSystem.SetGunTarget(GetId(), SubObjectIds.None, target, subObject, client);
        }
    }

    internal const float GuidedTurnRate = 3.0f;

    internal static Archetype.Munition MunitionArchetype(GameObject @object)
    {
        return (Archetype.Munition)@object.GetArchetype();
    }

    internal static bool MotorOn(Guided guided, [NotNullWhen(true)] out Archetype.MotorData? motor)
    {
        motor = guided.GetMotor();
        return motor != null && guided.Age >= motor.Delay && motor.Lifetime + motor.Delay >= guided.Age;
    }
}
