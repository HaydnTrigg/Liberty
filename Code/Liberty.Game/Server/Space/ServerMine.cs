namespace Liberty.Game.Server.Space;

public class ServerMine : ServerProjectile, PhysicsSystem.IController, PhysicsSystem.IPhantomCallback
{
    public PhysicsSystem.Phantom? Phantom;

    public int IntruderCount;

    public bool Seeking;

    public Vector TargetPosition;
    public float Timer;

    public bool Triggered;

    public ObjectId Killer;

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public ServerMine()
    {
        Phantom = null;
        IntruderCount = 0;
        Seeking = false;
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        Timer = float.MaxValue;
        Triggered = false;
        Killer = ObjectId.None;
    }

    protected override void Destruct()
    {
        PhysicsSystem.DestroyPhantom(Phantom);
        Phantom = null;
        ControllerState.Delete();
        base.Destruct();
    }

    public Archetype.Mine MineArchetype()
    {
        return (Archetype.Mine)CommonSimpleObject().GetArchetype();
    }

    public override ObjectType GetObjectType()
    {
        return ObjectType.Mine;
    }

    public override void CreateCommonObject(Archetype.Root archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Mine);
        archetype.CreateInstance(CommonSimpleObject());
        EngineHost.Engine.UpdateInstance(CommonSimpleObject().Index, 0.0f);
        CommonSimpleObject().Open(archetype);
    }

    public override void LinkCommonObject(ObjectId id)
    {
    }

    public void Start()
    {
        float radius;
        if (MineArchetype().SeekDistance > 0.0f)
        {
            radius = MineArchetype().SeekDistance;
            PhysicsSystem.IController.Register(this, CommonSimpleObject());
        }
        else if (MineArchetype().DetonationDistance > 0.0f)
        {
            radius = MineArchetype().SeekDistance;
        }
        else
        {
            return;
        }

        if (radius != 0.0f)
        {
            PhysicsSystem.PhantomParameters parameters = new PhysicsSystem.PhantomParameters();
            parameters.System = RequiredSystem.GetId();
            parameters.Position = GetPosition();
            parameters.Callback = this;
            parameters.FullCollision = true;
            PhysicsSystem.CreatePhantom(parameters, radius, ref Phantom);
            PhysicsSystem.AttachPhantom(CommonSimpleObject(), Phantom);
        }
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        Mine mine = (Mine)CommonSimpleObject();
        mine.Update(delta, UpdateLevel.Full);
        if (!mine.IsAlive())
        {
            ObjectDestroyed(DestroyType.Vanish, ObjectId.None);
            return !IsDead();
        }

        if (!PhysicsSystem.GetPhantomCollisionState(Phantom))
        {
            PhysicsSystem.SetPhantomCollisionState(Phantom, true);
        }

        if (IntruderCount == 0)
        {
            Seeking = false;
            TargetPosition = default;
            if (Triggered)
            {
                ObjectDestroyed(DestroyType.Fuse, Killer);
            }
            return !IsDead();
        }

        ObjectId owner = ObjectId.None;
        if (mine.IsOwnerSafe())
        {
            owner = mine.GetOwner();
        }

        SimpleObject? closest = null;
        PhysicsSystem.GetClosestPhantomIntruderPosition(Phantom, s_mineTargets, owner, ref closest, ref TargetPosition);
        if (closest == null)
        {
            Seeking = false;
            TargetPosition = default;
        }
        else if ((TargetPosition - GetPosition()).MagnitudeSquared() < MineArchetype().DetonationDistance * MineArchetype().DetonationDistance)
        {
            ObjectDestroyed(DestroyType.Fuse, closest.GetId());
        }
        else
        {
            ((PhysicsSystem.IController)this).Wakeup();
            Seeking = true;
            Timer += delta;
            if (Timer > 1.0f)
            {
                Timer = 0.0f;
            }
        }
        return !IsDead();
    }

    public override bool ObjectDestroyed(DestroyType type, ObjectId killerId)
    {
        base.ObjectDestroyed(type, killerId);

        Archetype.Root? archetype = CommonSimpleObject().GetArchetype();
        if (type == DestroyType.Fuse && !archetype.ExplosionArchetype.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent { Explosion = explosion };
                @event.SourceId = GetId();
                @event.AttackerId = ((Mine)CommonSimpleObject()).GetOwner();
                @event.Cause = DamageCause.Mine;
                @event.Position = GetPosition();
                RequiredSystem.Explosion(@event);
            }
        }
        return true;
    }

    public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
    {
        damage.SetDestroyed(true);
    }

    public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
    {
        damage.SetDestroyed(true);
    }

    public virtual void Enter(GameObject @object)
    {
        SimpleObject? root = Hierarchy.GetRoot(@object) as SimpleObject;
        if (MineArchetype().SeekDistance > 0.0f)
        {
            if (root != null)
            {
                IntruderCount++;
            }
            return;
        }

        if (root != null)
        {
            Mine mine = (Mine)CommonSimpleObject();
            if (root.GetId() != mine.GetOwner() || !mine.IsOwnerSafe())
            {
                Triggered = true;
                Killer = root.GetId();
            }
        }
    }

    public virtual void Leave(GameObject @object)
    {
        if (MineArchetype().SeekDistance > 0.0f && Hierarchy.GetRoot(@object) is SimpleObject)
        {
            IntruderCount--;
        }
    }

    public virtual void Simulate(float delta)
    {
        if (!Seeking)
        {
            return;
        }

        Vector velocity = GetVelocity();
        Vector direction = TargetPosition - GetPosition();
        direction.Normalize();
        float speed = Vector.Dot(direction, velocity);
        float missing = MineArchetype().TopSpeed - speed;
        if (missing <= 0.0f)
        {
            return;
        }

        float acceleration = MineArchetype().TopSpeed < missing ? MineArchetype().TopSpeed : missing;
        if (MineArchetype().Acceleration != -1.0f)
        {
            acceleration = MineArchetype().Acceleration * delta < acceleration ? MineArchetype().Acceleration * delta : acceleration;
        }

        float drag = MineArchetype().LinearDrag / MineArchetype().Mass;
        float push = drag * delta * (acceleration + speed) + acceleration;
        PhysicsSystem.AddCoreVelocity(CommonSimpleObject(), direction * push);
    }

    internal static readonly ObjectTypeSet s_mineTargets = [.. ObjectTypeSet.Ships, ObjectType.BlackHole, ObjectType.Satellite, ObjectType.DockingRing, ObjectType.JumpGate, ObjectType.TradelaneRing, ObjectType.Station, ObjectType.AirlockGate, ObjectType.JumpHole, ObjectType.WeaponsPlatform, ObjectType.DestroyableDepot, ObjectType.NonTargetable, ObjectType.MissionSatellite];
}
