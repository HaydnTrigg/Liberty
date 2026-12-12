namespace Liberty.Game.Server.Space;

public class ServerGuided : ServerMunition, PhysicsSystem.IController, PhysicsSystem.IPhantomCallback
{
    public virtual void Leave(GameObject? @object)
    {
    }

    public object? Phantom;

    public bool Triggered;

    public uint Killer;

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public ServerGuided()
    {
        Phantom = null;
        Triggered = false;
        Killer = 0;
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

    public override void CreateCommonObject(Archetype.Root? archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Guided);
        archetype.CreateInstance(Link.CommonObject);
        EngineHost.Engine.UpdateInstance(Link.CommonObject.Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        Link.CommonObject.Open(archetype);
    }

    public override void LinkCommonObject(uint id)
    {
        Link.CommonObject = GameObject.Find(id, GameObject.Class.Guided);
    }

    public void GetTargetPosition(ref Vector position)
    {
        Guided? guided = ObjectCast.To<Guided>(Link.CommonObject);
        SpaceObject? target = guided.GetTarget();
        if (target != null)
        {
            EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(target.GetCommonObject());
            if (equippedObject == null || guided.GetSubTarget() == SubObjectIds.None ||
                !equippedObject.GetSubObjectCenterOfMass(guided.GetSubTarget(), ref position))
            {
                position = target.GetCenterOfMass();
            }
        }
    }

    public void GetTargetVelocity(ref Vector velocity)
    {
        Guided? guided = ObjectCast.To<Guided>(Link.CommonObject);
        SpaceObject? target = guided.GetTarget();
        if (target != null)
        {
            EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(target.GetCommonObject());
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

        Guided? guided = ObjectCast.To<Guided>(Link.CommonObject);
        guided.Update(delta, UpdateFlags.Default);
        if (!guided.IsAlive())
        {
            ObjectDestroyed(DestroyType.Fuse, 0);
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

        if (MunitionArchetype(Link.CommonObject).Seeker == Archetype.Munition.SeekerType.Lock && guided.GetTarget() != null)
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
                SetTarget(null, SubObjectIds.None, 0);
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
        if (collision.Other.GetId() == 0 || collision.Other.CommonSimpleObject().GetOwnerPlayer() != 0)
        {
            return;
        }

        MunitionCollisionInfo collisionInfo = new MunitionCollisionInfo();
        collisionInfo.Munition = Link.CommonObject.GetArchetype().GetId();
        collisionInfo.Attacker = ObjectCast.To<Guided>(Link.CommonObject).GetOwner();
        collisionInfo.Target = collision.Other.GetId();
        collisionInfo.TargetSubObject = collision.OtherSubObject;
        StarSystem.MunitionCollision(collisionInfo);
    }

    public void Start()
    {
        PhysicsSystem.IController.Register(this, Link.CommonObject);

        float detonationDistanceSquared = MunitionArchetype(Link.CommonObject).DetonationDistanceSquared;
        if (detonationDistanceSquared > 0.0f)
        {
            PhysicsSystem.PhantomParameters parameters = new PhysicsSystem.PhantomParameters();
            parameters.System = StarSystem.GetId();
            parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(Link.CommonObject)!;
            parameters.Position = GetPosition();
            parameters.Callback = this;
            parameters.FullCollision = true;
            PhysicsSystem.CreatePhantom(parameters, global::System.MathF.Sqrt(detonationDistanceSquared), ref Phantom);
            PhysicsSystem.AttachPhantom(Link.CommonObject, Phantom);
        }
    }

    public override bool ObjectDestroyed(DestroyType type, uint killerId)
    {
        base.ObjectDestroyed(type, killerId);

        Archetype.Root? archetype = Link.CommonObject.GetArchetype();
        if (type == DestroyType.Fuse && StarSystem.Find(killerId, ObjectType.Countermeasure) == null && !archetype.ExplosionArchetype.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent();
                @event.SourceId = GetId();
                @event.AttackerId = ObjectCast.To<Guided>(Link.CommonObject).GetOwner();
                @event.Cause = MunitionArchetype(Link.CommonObject).CruiseDisruptor ? DamageCause.CruiseDisruptor : DamageCause.Missile;
                @event.Position = GetPosition();
                @event.Explosion = explosion;
                StarSystem.Explosion(@event);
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
                float maxRate = MunitionArchetype(Link.CommonObject).MaxAngularVelocity;
                if (rate.Magnitude() > maxRate)
                {
                    rate.Normalize();
                    rate = rate * maxRate;
                }

                Vector spin = -PhysicsSystem.GetLocalAngularVelocity(Link.CommonObject);
                Matrix3 rotation = Link.CommonObject.GetOrientation().Transpose();
                PhysicsSystem.AddToLocalAngularVelocity(Link.CommonObject, spin + rotation * rate);
            }
        }

        Vector current = GetVelocity();
        Vector forward = -GetOrientation().GetK();
        if (Vector.Dot(forward, current) > 0.0)
        {
            float speed = global::System.MathF.Sqrt(current.MagnitudeSquared());
            Vector forwardAxis = GetOrientation().GetK();
            PhysicsSystem.AddToVelocity(Link.CommonObject, -forwardAxis * speed + -current);
        }
    }

    public virtual void Enter(GameObject? @object)
    {
        SimpleObject? root = ObjectCast.To<SimpleObject>(Hierarchy.GetRoot(@object));
        uint id = root != null ? root.GetId() : 0;
        Guided? guided = ObjectCast.To<Guided>(Link.CommonObject);
        if (id == 0 || id != guided.GetOwner() || !guided.IsOwnerSafe())
        {
            Triggered = true;
            Killer = id;
        }
    }

    public virtual void Simulate(float delta)
    {
        Guided? guided = ObjectCast.To<Guided>(Link.CommonObject);
        if (MotorOn(guided))
        {
            Archetype.MotorData? motor = guided.GetMotor();
            ((PhysicsSystem.IController)this).Push(GetOrientation().GetK(), -(GetMass() * motor.Acceleration * delta));
        }
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, int client)
    {
        if (client == -1)
        {
            client = 0;
        }

        Guided? guided = ObjectCast.To<Guided>(Link.CommonObject);
        if (guided.MunitionArchetype().Seeker == Archetype.Munition.SeekerType.None)
        {
            return;
        }

        bool changed = false;
        if (!GameMode.IsSinglePlayer() || client == 0)
        {
            if (guided.GetTarget() != target || guided.GetSubTarget() != subObject)
            {
                changed = true;
                guided.Target.CopyFrom(target);
                guided.SubTarget = subObject;
            }
        }

        if (client != 0 || changed)
        {
            StarSystem.SetGunTarget(GetId(), SubObjectIds.None, target, subObject, client);
        }
    }

    internal const float GuidedTurnRate = 3.0f;

    internal static Archetype.Munition? MunitionArchetype(GameObject? @object)
    {
        return (Archetype.Munition?)@object.GetArchetype();
    }

    internal static bool MotorOn(Guided? guided)
    {
        Archetype.MotorData? motor = guided.GetMotor();
        return motor != null && guided.Age >= motor.Delay && motor.Lifetime + motor.Delay >= guided.Age;
    }
}
