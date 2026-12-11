
namespace Liberty.Game.Server;
using static Liberty.Game.Server.Mine_cpp;

public partial class Mine
{
    public Mine()
    {
        phantom = null;
        intruders = 0;
        seeking = false;
        target = new Vector(0.0f, 0.0f, 0.0f);
        timer = float.MaxValue;
        triggered = false;
        killer = 0;
    }

    protected override void Destruct()
    {
        PhySys.DestroyPhantom(phantom);
        phantom = null;
        Controller_state.Delete();
        base.Destruct();
    }

    public Archetype.Mine? mine_arch()
    {
        return (Archetype.Mine?)CBase_state.cobj.get_archetype();
    }

    public override ObjectType get_object_type()
    {
        return OBJ_MINE;
    }

    public override void instantiate_cobject(Archetype.Root? archetype)
    {
        CBase_state.cobj = CObject.Alloc(CObject.Class.CMINE_OBJECT);
        archetype.create_instance(CBase_state.cobj);
        EngineHost.Engine.UpdateInstance(CBase_state.cobj.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        CBase_state.cobj.open(archetype);
    }

    public override void set_cobject(uint id)
    {
    }

    public void start()
    {
        float radius;
        if (mine_arch().seekDist > 0.0f)
        {
            radius = mine_arch().seekDist;
            PhySys.Controller.Register(this, CBase_state.cobj);
        }
        else if (mine_arch().detonationDist > 0.0f)
        {
            radius = mine_arch().seekDist;
        }
        else
        {
            return;
        }

        if (radius != 0.0f)
        {
            PhySys.PhantomParms parms = new PhySys.PhantomParms();
            parms.system = starSystem.get_id();
            parms.position = get_position();
            parms.callback = this;
            parms.fullCollision = true;
            PhySys.CreatePhantom(parms, radius, ref phantom);
            PhySys.AttachPhantom(CBase_state.cobj, phantom);
        }
    }

    public override bool update(float delta)
    {
        if (!base.update(delta))
        {
            return false;
        }

        CMine? mine = CObjectCast<CMine>(CBase_state.cobj);
        mine.update(delta, UpdateFlags.DEFAULT);
        if (!mine.is_alive())
        {
            object_destroyed(VANISH, 0);
            return !is_dead();
        }

        if (!PhySys.GetCollisionStatePhantom(phantom))
        {
            PhySys.SetCollisionStatePhantom(phantom, true);
        }

        if (intruders == 0)
        {
            seeking = false;
            target = default;
            if (triggered)
            {
                object_destroyed(FUSE, killer);
            }
            return !is_dead();
        }

        uint owner = 0;
        if (mine.is_owner_safe())
        {
            owner = mine.get_owner();
        }

        CSimple? closest = null;
        PhySys.GetClosestPhantomIntruderPos(phantom, MINE_TARGETS, owner, ref closest, ref target);
        if (closest == null)
        {
            seeking = false;
            target = default;
        }
        else if ((target - get_position()).MagnitudeSquared() < mine_arch().detonationDist * mine_arch().detonationDist)
        {
            object_destroyed(FUSE, closest.get_id());
        }
        else
        {
            ((PhySys.Controller)this).wakeup();
            seeking = true;
            timer += delta;
            if (timer > 1.0f)
            {
                timer = 0.0f;
            }
        }
        return !is_dead();
    }

    public override bool object_destroyed(DestroyType type, uint killer_id)
    {
        base.object_destroyed(type, killer_id);

        Archetype.Root? archetype = CBase_state.cobj.get_archetype();
        if (type == FUSE && !archetype.explosionArch.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.explosionArch);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent();
                @event.projectileID = get_id();
                @event.attackerID = CObjectCast<CMine>(CBase_state.cobj).get_owner();
                @event.cause = DC_MINE;
                @event.position = get_position();
                @event.explosion = explosion;
                starSystem.explosion(@event);
            }
        }
        return true;
    }

    public override void process_damage_hit(in DamageHit hit, DamageList damage)
    {
        damage.set_destroyed(true);
    }

    public override void process_munition_impact(MunitionImpact impact, DamageList damage)
    {
        damage.set_destroyed(true);
    }

    public virtual void enter(CObject? @object)
    {
        CSimple? root = CObjectCast<CSimple>(GetRoot(@object));
        if (mine_arch().seekDist > 0.0f)
        {
            if (root != null)
            {
                intruders++;
            }
            return;
        }

        if (root != null)
        {
            CMine? mine = CObjectCast<CMine>(CBase_state.cobj);
            if (root.get_id() != mine.get_owner() || !mine.is_owner_safe())
            {
                triggered = true;
                killer = root.get_id();
            }
        }
    }

    public virtual void leave(CObject? @object)
    {
        if (mine_arch().seekDist > 0.0f && CObjectCast<CSimple>(GetRoot(@object)) != null)
        {
            intruders--;
        }
    }

    public virtual void simulate(float delta)
    {
        if (!seeking)
        {
            return;
        }

        Vector velocity = get_velocity();
        Vector direction = target - get_position();
        direction.Normalize();
        float speed = Vector.Dot(direction, velocity);
        float missing = mine_arch().topSpeed - speed;
        if (missing <= 0.0f)
        {
            return;
        }

        float accel = mine_arch().topSpeed < missing ? mine_arch().topSpeed : missing;
        if (mine_arch().acceleration != -1.0f)
        {
            accel = mine_arch().acceleration * delta < accel ? mine_arch().acceleration * delta : accel;
        }

        float drag = mine_arch().linearDrag / mine_arch().mass;
        float push = drag * delta * (accel + speed) + accel;
        PhySys.AddCoreVelocity(CBase_state.cobj, direction * push);
    }
}

internal static partial class Mine_cpp
{
    internal const ObjectType MINE_TARGETS = OBJ_SHIPS | OBJ_BLACKHOLE | OBJ_SATELLITE | OBJ_DOCKING_RING | OBJ_JUMP_GATE | OBJ_TRADELANE_RING | OBJ_STATION | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE | OBJ_WEAPONS_PLATFORM | OBJ_DESTROYABLE_DEPOT | OBJ_NON_TARGETABLE | OBJ_MISSION_SATELLITE;
}
