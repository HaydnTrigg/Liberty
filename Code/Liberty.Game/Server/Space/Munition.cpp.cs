
namespace Liberty.Game.Server;
using static Liberty.Game.Server.Munition_cpp;

public partial class Guided
{
    public Guided()
    {
        phantom = null;
        triggered = false;
        killer = 0;
    }

    protected override void Destruct()
    {
        base.kill();
        PhySys.DestroyPhantom(phantom);
        phantom = null;
        Controller_state.Delete();
        base.Destruct();
    }

    public override uint get_object_type()
    {
        return OBJ_GUIDED;
    }

    public override bool instantiate_cobject(Archetype.Root? archetype)
    {
        CBase_state.cobj = CObject.Alloc(CObject.Class.CGUIDED_OBJECT);
        archetype.create_instance(CBase_state.cobj);
        DALib.Engine.UpdateInstance(CBase_state.cobj.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        CBase_state.cobj.open(archetype);
        ((CBase)this).advise(true);
        return get_index() != -1;
    }

    public override bool set_cobject(uint id)
    {
        CBase_state.cobj = CObject.Find(id, CObject.Class.CGUIDED_OBJECT);
        ((CBase)this).advise(true);
        return CBase_state.cobj != null;
    }

    public void get_target_position(ref Vector position)
    {
        CGuided? guided = CObjectCast<CGuided>(CBase_state.cobj);
        IObjRW? target = guided.get_target();
        if (target != null)
        {
            CEqObj? eqobj = CObjectCast<CEqObj>(target.cobject());
            if (eqobj == null || guided.get_sub_target() == SUBOBJ_ID_NONE ||
                !eqobj.get_sub_obj_center_of_mass(guided.get_sub_target(), ref position))
            {
                position = target.get_center_of_mass();
            }
        }
    }

    public void get_target_velocity(ref Vector velocity)
    {
        CGuided? guided = CObjectCast<CGuided>(CBase_state.cobj);
        IObjRW? target = guided.get_target();
        if (target != null)
        {
            CEqObj? eqobj = CObjectCast<CEqObj>(target.cobject());
            if (eqobj == null || guided.get_sub_target() == SUBOBJ_ID_NONE ||
                !eqobj.get_sub_obj_velocity(guided.get_sub_target(), ref velocity))
            {
                velocity = target.get_velocity();
            }
        }
    }

    public override bool update(float delta)
    {
        if (!base.update(delta))
        {
            return false;
        }

        CGuided? guided = CObjectCast<CGuided>(CBase_state.cobj);
        guided.update(delta, CObject.UPDATE_DEFAULT);
        if (!guided.is_alive())
        {
            object_destroyed(FUSE, 0);
            return !is_dead();
        }

        if (!PhySys.GetCollisionStatePhantom(phantom))
        {
            PhySys.SetCollisionStatePhantom(phantom, true);
        }
        else if (triggered)
        {
            object_destroyed(FUSE, killer);
        }

        ((PhySys.Controller)this).wakeup();

        if (MunitionArch(CBase_state.cobj).seeker == Archetype.Munition.SeekerType.Lock && guided.get_target() != null)
        {
            Vector position = default;
            get_target_position(ref position);
            if (guided.seeker_can_see(position))
            {
                Vector velocity = default;
                get_target_velocity(ref velocity);
                steer(position, velocity);
            }
            else
            {
                set_target(null, SUBOBJ_ID_NONE, 0);
            }
        }
        return !is_dead();
    }

    public override void process_damage_hit(in DamageHit arg0, DamageList damage)
    {
        damage.set_destroyed(true);
    }

    public override void process_munition_impact(MunitionImpact impact, DamageList damage)
    {
        if (impact.munition.seeker != Archetype.Munition.SeekerType.None)
        {
            damage.set_destroyed(true);
        }
        else
        {
            base.process_munition_impact(impact, damage);
        }
    }

    public override void process_collision(ObjCollision collision)
    {
        if (collision.other.get_id() == 0 || collision.other.csimple().GetOwnerPlayer() != 0)
        {
            return;
        }

        SSPMunitionCollisionInfo info = new SSPMunitionCollisionInfo();
        info.unknown00 = CBase_state.cobj.get_archetype().get_id();
        info.unknown04 = CObjectCast<CGuided>(CBase_state.cobj).get_owner();
        info.unknown08 = collision.other.get_id();
        info.unknown0C = collision.otherSubObj;
        starSystem.munition_collision(info);
    }

    public void start()
    {
        PhySys.Controller.Register(this, CBase_state.cobj);

        float detonationDistSq = MunitionArch(CBase_state.cobj).detonationDist;
        if (detonationDistSq > 0.0f)
        {
            PhySys.PhantomParms parms = new PhySys.PhantomParms();
            parms.system = starSystem.get_id();
            string collisionGroup = parms.collisionGroup;
            CopyTruncated(ref collisionGroup, 10, PhySys.GetCollisionGroup(CBase_state.cobj));
            parms.collisionGroup = collisionGroup;
            parms.position = get_position();
            parms.callback = this;
            parms.fullCollision = true;
            PhySys.CreatePhantom(parms, global::System.MathF.Sqrt(detonationDistSq), ref phantom);
            PhySys.AttachPhantom(CBase_state.cobj, phantom);
        }
    }

    public override bool object_destroyed(DestroyType type, uint killer_id)
    {
        base.object_destroyed(type, killer_id);

        Archetype.Root? archetype = CBase_state.cobj.get_archetype();
        if (type == FUSE && starSystem.find(killer_id, OBJ_COUNTERMEASURE) == null && !archetype.explosionArch.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.explosionArch);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent();
                @event.projectileID = get_id();
                @event.attackerID = CObjectCast<CGuided>(CBase_state.cobj).get_owner();
                @event.cause = MunitionArch(CBase_state.cobj).cruiseDisruptor ? DC_CRUISE_DISRUPTOR : DC_MISSILE;
                @event.position = get_position();
                @event.explosion = explosion;
                starSystem.explosion(@event);
            }
        }
        return true;
    }

    public void steer(in Vector position, in Vector velocity)
    {
        Vector offset = position - get_position();
        Vector relative = velocity - get_velocity();
        if (Vector.Dot(relative, offset) < 0.0f)
        {
            Vector axis = Vector.Cross(offset, relative);
            float distanceSq = offset.MagnitudeSquared();
            if (distanceSq >= 0.0001f)
            {
                Vector rate = axis * (float)(1.0 / distanceSq) * GUIDED_TURN_RATE;
                float maxRate = MunitionArch(CBase_state.cobj).maxAngularVelocity;
                if (rate.Magnitude() > maxRate)
                {
                    rate.Normalize();
                    rate = rate * maxRate;
                }

                Vector spin = -PhySys.GetAngularVelocityOS(CBase_state.cobj);
                Matrix3 rotation = CBase_state.cobj.get_orientation().Transpose();
                PhySys.AddToAngularVelocityOS(CBase_state.cobj, spin + rotation * rate);
            }
        }

        Vector current = get_velocity();
        Vector forward = -get_orientation().GetK();
        if (Vector.Dot(forward, current) > 0.0)
        {
            float speed = global::System.MathF.Sqrt(current.MagnitudeSquared());
            Vector k = get_orientation().GetK();
            PhySys.AddToVelocity(CBase_state.cobj, -k * speed + -current);
        }
    }

    public virtual void enter(CObject? @object)
    {
        CSimple? root = CObjectCast<CSimple>(GetRoot(@object));
        uint id = root != null ? root.get_id() : 0;
        CGuided? guided = CObjectCast<CGuided>(CBase_state.cobj);
        if (id == 0 || id != guided.get_owner() || !guided.is_owner_safe())
        {
            triggered = true;
            killer = id;
        }
    }

    public virtual void simulate(float delta)
    {
        CGuided? guided = CObjectCast<CGuided>(CBase_state.cobj);
        if (MotorOn(guided))
        {
            Archetype.MotorData? motor = guided.get_motor_arch();
            ((PhySys.Controller)this).push(get_orientation().GetK(), -(get_mass() * motor.accel * delta));
        }
    }

    public override int set_target(IObjRW? target, ushort sub_obj, int client)
    {
        if (client == -1)
        {
            client = 0;
        }

        CGuided? guided = CObjectCast<CGuided>(CBase_state.cobj);
        if (guided.munitionarch().seeker == Archetype.Munition.SeekerType.None)
        {
            return -3;
        }

        bool changed = false;
        if (!SinglePlayer() || client == 0)
        {
            if (guided.get_target() != target || guided.get_sub_target() != sub_obj)
            {
                changed = true;
                guided.target.CopyFrom(target);
                guided.subTarget = sub_obj;
            }
        }

        if (client != 0 || changed)
        {
            starSystem.set_gun_target(get_id(), SUBOBJ_ID_NONE, target, sub_obj, client);
        }
        return 0;
    }
}

public partial class Bullet
{
    public override uint get_object_type()
    {
        return OBJ_BULLET;
    }

    public override bool instantiate_cobject(Archetype.Root? archetype)
    {
        CBase_state.cobj = CObject.Alloc(CObject.Class.CBEAM_OBJECT);
        archetype.create_instance(CBase_state.cobj);
        DALib.Engine.UpdateInstance(CBase_state.cobj.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        CBase_state.cobj.open(archetype);
        ((CBase)this).advise(true);
        return get_index() != -1;
    }

    public override bool set_cobject(uint arg0)
    {
        return false;
    }

    public override bool update(float delta)
    {
        if (!base.update(delta))
        {
            return false;
        }

        CBeam? beam = CObjectCast<CBeam>(CBase_state.cobj);
        beam.update(delta, CObject.UPDATE_DEFAULT);
        if (!beam.is_alive())
        {
            object_destroyed(VANISH, 0);
        }
        return !is_dead();
    }

    public override void process_collision(ObjCollision collision)
    {
        SSPMunitionCollisionInfo info = new SSPMunitionCollisionInfo();
        info.unknown00 = CBase_state.cobj.get_archetype().get_id();
        info.unknown04 = CObjectCast<CBeam>(CBase_state.cobj).get_owner();
        info.unknown08 = collision.other.get_id();
        info.unknown0C = collision.otherSubObj;
        starSystem.munition_collision(info);
        object_destroyed(FUSE, collision.other.get_id());
    }
}

internal static partial class Munition_cpp
{
    internal const float GUIDED_TURN_RATE = 3.0f;

    internal static Archetype.Munition? MunitionArch(CObject? @object)
    {
        return (Archetype.Munition?)@object.get_archetype();
    }

    internal static bool MotorOn(CGuided? guided)
    {
        Archetype.MotorData? motor = guided.get_motor_arch();
        return motor != null && guided.age >= motor.delay && motor.lifetime + motor.delay >= guided.age;
    }
}
