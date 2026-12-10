
namespace Liberty.Game.Server;
using static Liberty.Game.Server.GameObject_cpp;

public partial class GameObject
{
    public GameObject()
    {
        lastDamageTime = 0.0;
        starSystem = null;
        invulnerable = false;
        playerProof = false;
        maxHitPtsLoss = 1.0f;
        dead = false;
        damageCallback = false;
        pendingDamage.set_cause(DC_ADMIN);
    }

    protected override void Destruct()
    {
        ((CBase)this).advise(false);
        CBase_state.cobj.Release();
        base.Destruct();
    }

    public virtual bool object_destroyed(DestroyType type, uint arg1)
    {
        csimple().set_hit_pts(0.0f);
        starSystem.object_destroyed(this, type);
        kill();
        return true;
    }

    public virtual void kill()
    {
        dead = true;

        if (!SinglePlayer() || csimple().GetOwnerPlayer() == 0)
        {
            csimple().disconnect(starSystem);
        }
    }

    public virtual bool is_dead()
    {
        return dead;
    }

    public virtual void connect(StarSystem? system, PhySys.CreateParms? parms)
    {
        starSystem = system;
        if (parms != null)
        {
            CBase_state.cobj.remake_physical(parms, 0.0f);
        }

        if (!SinglePlayer() && csimple().GetOwnerPlayer() != 0)
        {
            PhySys.RCBegin(csimple(), CBase_state.cobj.get_position(), CBase_state.cobj.get_velocity(),
                new Quaternion(CBase_state.cobj.get_orientation()), CBase_state.cobj.get_angular_velocity());
        }

        if (!SinglePlayer() || csimple().GetOwnerPlayer() == 0)
        {
            csimple().connect(system);
        }
    }

    public virtual void disconnect(PhySys.CreateParms? parms)
    {
        CObject? @object = CBase_state.cobj;
        starSystem.remove_object(CObjectCast<CSimple>(@object).get_id());

        if (!SinglePlayer() && csimple().GetOwnerPlayer() != 0)
        {
            PhySys.RCEnd(csimple());
        }

        if (parms != null)
        {
            parms.mass = @object.get_mass();
            parms.hasInertia = true;
            parms.momentOfInertia = @object.get_moment_of_inertia();
            parms.collisionState = PhySys.GetCollisionState(@object);
            PhySys.GetDamping(@object, ref parms.linearDamping, ref parms.angularDamping);
            string collisionGroup = parms.collisionGroup;
            CopyTruncated(ref collisionGroup, 9, PhySys.GetCollisionGroup(@object));
            parms.collisionGroup = collisionGroup;
        }

        @object.unmake_physical();

        if (!SinglePlayer() || csimple().GetOwnerPlayer() == 0)
        {
            csimple().disconnect(starSystem);
        }

        starSystem = null;
    }

    public virtual void notify_behavior(int id)
    {
        CEqObj? eqobj = CObjectCast<CEqObj>(CBase_state.cobj);
        if (eqobj == null)
        {
            return;
        }

        IBehaviorManager? behavior = eqobj.get_behavior_interface();
        if (behavior != null)
        {
            ObjectGoneEvent data = new ObjectGoneEvent();
            data.gate = 0;
            data.gateType = 0;
            data.ship = (uint)id;

            BehaviorEvent message = new BehaviorEvent();
            message.type = BEHAVIOR_MSG_OBJECT_GONE;
            message.data = data;
            behavior.receive(message);
        }
    }

    public virtual bool update(float arg0)
    {
        return !is_dead();
    }

    public virtual void process_collision(ObjCollision collision)
    {
        if (collision.other.get_id() == 0 || collision.other.csimple().GetOwnerPlayer() != 0)
        {
            return;
        }

        Vector velocity = get_velocity() - collision.other.get_velocity();
        float damage = Collision.CalcCollisionDamage(velocity.Magnitude(), collision.other.get_mass(), get_mass());

        SSPObjCollisionInfo info = default;
        info.unknown00 = get_id();
        info.unknown04 = collision.subObj;
        info.unknown08 = collision.other.get_id();
        info.unknown0C = collision.otherSubObj;
        info.unknown10 = damage;
        starSystem.object_collision(info, collision.other);
    }

    public virtual void process_damage_hit(in DamageHit hit, DamageList damage)
    {
        if (hit.subObj == SUBOBJ_ID_ROOT || hit.subObj == SUBOBJ_ID_NONE)
        {
            damage_hull(hit.damage, damage);
        }
    }

    public virtual void process_munition_impact(MunitionImpact impact, DamageList damage)
    {
        if (impact.subObj == SUBOBJ_ID_ROOT || impact.subObj == SUBOBJ_ID_NONE)
        {
            damage_hull(impact.munition.hullDamage, damage);
        }
    }

    public virtual void process_explosion_damage(ExplosionDamageEvent explosion, DamageList damage)
    {
        Vector center = default;
        float radius = CBase_state.cobj.get_physical_radius_r(ref center);
        int thirds = ExplosionThirds(explosion.explosion, explosion.position, center, radius);
        if (thirds == 0)
        {
            return;
        }

        float resistance = CBase_state.cobj.get_archetype().explosionResistance;
        damage_hull(explosion.explosion.hullDamage * resistance * (thirds / 3.0f), damage);
    }

    public virtual bool damage_hull(float damage, DamageList damage_list)
    {
        if (damage == 0.0f)
        {
            return false;
        }

        float hitPts = damage_list.get_hit_pts_left(SUBOBJ_ID_ROOT);
        if (hitPts < 0.0f)
        {
            hitPts = csimple().get_hit_pts();
        }

        float newHitPts = hitPts;
        if (damage > 0.0f)
        {
            newHitPts = hitPts - damage > 0.0f ? hitPts - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPts = 0.0f;
        }

        if (ignores_damage(damage_list))
        {
            float maxHitPts = csimple().get_max_hit_pts();
            float minRelative = 1.0f - get_max_hit_pts_loss();
            float scale = 1.0f / maxHitPts;
            if (hitPts * scale < minRelative)
            {
                newHitPts = hitPts;
            }
            else if (newHitPts * scale < minRelative)
            {
                newHitPts = minRelative * maxHitPts;
            }
        }

        if (newHitPts == hitPts)
        {
            return false;
        }

        damage_list.add_damage_entry(SUBOBJ_ID_ROOT, newHitPts, DamageEntry.SubObjFate.SOF_ALIVE);
        if (newHitPts <= 0.0f)
        {
            damage_list.set_destroyed(true);
            return true;
        }
        return false;
    }

    public virtual void limit_damage(DamageList damage, float relative_health)
    {
        CSimple? simple = csimple();
        if (simple != null && simple.get_relative_health() < relative_health)
        {
            damage.add_damage_entry(SUBOBJ_ID_ROOT, simple.get_hit_pts(), DamageEntry.SubObjFate.SOF_ALIVE);
        }
    }

    public virtual void apply_damage_list(DamageList damage)
    {
        if (in_damage_callback())
        {
            SERVER_ERROR("Server/Space/GameObject.cpp", 296, "ID(0x%X) Arch(%s): Tried to apply damage of type %s within another damage callback.", get_id(),
                CBase_state.cobj.get_archetype().archID.get_string(), DamageList.DmgCauseToString(damage.get_cause()));
        }

        set_damage_callback(true);

        if (!damage.damageEntries.empty())
        {
            foreach (ref var entry in damage.damageEntries)
            {
                if (entry.subObj == SUBOBJ_ID_ROOT)
                {
                    apply_damage_entry(entry);
                }
            }
            starSystem.damage_applied(this, damage);
        }

        if (damage.is_destroyed() && !is_dead() && !ignores_damage(damage))
        {
            object_destroyed(FUSE, damage.get_inflictor_id());
        }

        set_damage_callback(false);
    }

    public virtual void apply_damage_entry(in DamageEntry entry)
    {
        csimple().set_hit_pts(entry.health);
    }

    public virtual void set_damage_callback(bool on)
    {
        damageCallback = on;
        if (!on && !pendingDamage.damageEntries.empty())
        {
            DamageList damage = pendingDamage.Clone();
            pendingDamage.damageEntries.clear();
            apply_damage_list(damage);
        }
    }

    public virtual bool ignores_damage(DamageList damage)
    {
        if (damage.get_cause() >= DC_NON_COMBAT)
        {
            return false;
        }
        return damage.is_inflictor_a_player() ? is_player_proof() : is_invulnerable();
    }

    public virtual void set_invulnerability(in Invulnerability invulnerability)
    {
        invulnerable = invulnerability.invulnerable;
        playerProof = invulnerability.playerProof;
        maxHitPtsLoss = invulnerability.maxHitPtsLoss;

        bool add = true;
        foreach (ref var entry in invulnerabilities)
        {
            if (entry.id == invulnerability.id)
            {
                entry = invulnerability;
                add = false;
            }
            else
            {
                invulnerable = invulnerable || entry.invulnerable;
                playerProof = playerProof || entry.playerProof;
                maxHitPtsLoss = entry.maxHitPtsLoss < maxHitPtsLoss ? entry.maxHitPtsLoss : maxHitPtsLoss;
            }
        }

        if (add)
        {
            invulnerabilities.push_back(invulnerability);
        }
    }

    public virtual uint get_object_type()
    {
        return csimple().get_type();
    }

    public virtual void set_relative_health(float health)
    {
        pendingDamage.add_damage_entry(SUBOBJ_ID_ROOT, csimple().get_max_hit_pts() * health, DamageEntry.SubObjFate.SOF_ALIVE);
        if (health <= 0.0f)
        {
            pendingDamage.set_destroyed(true);
        }

        if (!in_damage_callback())
        {
            DamageList damage = pendingDamage.Clone();
            pendingDamage.damageEntries.clear();
            apply_damage_list(damage);
        }
    }

    public void set_flag(uint client, int on)
    {
        StdList<uint>.Iterator it = Std.find(flaggedFor.begin(), flaggedFor.end(), client);
        if (on == 1)
        {
            if (it == flaggedFor.end())
            {
                flaggedFor.push_back(client);
            }
        }
        else if (on == 0 && it != flaggedFor.end())
        {
            flaggedFor.erase(it);
        }
    }

    public bool has_flag(uint client)
    {
        return Std.find(flaggedFor.begin(), flaggedFor.end(), client) != flaggedFor.end();
    }

    public override int set_throttle(float arg0)
    {
        return NOT_SUPPORTED;
    }

    public override int set_axis_throttle(in Vector arg0)
    {
        return NOT_SUPPORTED;
    }

    public override int set_nudge_vec(in Vector arg0)
    {
        return NOT_SUPPORTED;
    }

    public override int set_strafe_dir(StrafeDir arg0)
    {
        return NOT_SUPPORTED;
    }

    public override FORMATION_RTYPE set_formation_leader(IObjRW? arg0)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE set_formation_offset(in Vector arg0)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE add_formation_follower(IObjRW? arg0)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE remove_formation_follower(IObjRW? arg0)
    {
        return NO_FORMATION;
    }

    public override int get_formation_follower_count()
    {
        return 0;
    }

    public override FORMATION_RTYPE set_follow_leader(IObjRW? arg0)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE set_follow_offset(in Vector arg0)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE add_follow_follower(IObjRW? arg0)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE remove_follow_follower(IObjRW? arg0)
    {
        return NO_FORMATION;
    }

    public override int fire_weapons(global::System.ReadOnlySpan<ushort> arg0, uint arg1, in Vector arg2, int arg3)
    {
        return NOT_SUPPORTED;
    }

    public override int jettison_cargo(ushort arg0, uint arg1, uint arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int tractor_objects(ushort arg0, StdVector<IObjRW?> arg1, int arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int tractor_single(ushort arg0, IObjRW? arg1, int arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int set_gun_target(ushort arg0, IObjRW? arg1, ushort arg2, int arg3)
    {
        return NOT_SUPPORTED;
    }

    public override int set_target(IObjRW? arg0, ushort arg1, int arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int toggle_item(ushort arg0, bool arg1, int arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int toggle_cruise(bool arg0, bool arg1, int arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int toggle_thrusters(bool arg0, int arg1)
    {
        return NOT_SUPPORTED;
    }

    public override int use_item(ushort arg0, uint arg1, int arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int request_event(uint arg0, uint arg1, uint arg2, uint arg3, IObjAffect.RequestCB? arg4)
    {
        return NOT_SUPPORTED;
    }

    public override int request_cancel(uint arg0, uint arg1, uint arg2)
    {
        return NOT_SUPPORTED;
    }

    public override int go_tradelane(IObjInspect? arg0, IObjInspect? arg1, bool arg2, float arg3)
    {
        return NOT_SUPPORTED;
    }

    public override int stop_tradelane()
    {
        return NOT_SUPPORTED;
    }

    public override int request_dock_cancel(uint arg0, uint arg1)
    {
        return NOT_SUPPORTED;
    }

    public override int instant_dock(uint arg0)
    {
        return NOT_SUPPORTED;
    }

    public override int send_message(uint arg0)
    {
        return NOT_SUPPORTED;
    }
}

public static partial class Globals
{
    public static int ExplosionThirds(Archetype.Explosion explosion, in Vector position, in Vector center, float radius)
    {
        float rangeSq = explosion.radius * explosion.radius;
        float distanceSq = (position - center).MagnitudeSquared() - radius * radius;
        if (distanceSq < 0.0f)
        {
            distanceSq = 0.0f;
        }

        if (distanceSq < rangeSq * (1.0f / 9.0f))
        {
            return 3;
        }
        if (distanceSq < rangeSq * (4.0f / 9.0f))
        {
            return 2;
        }
        if (distanceSq < rangeSq)
        {
            return 1;
        }
        return 0;
    }

    public static bool IsDamagingExplosion(Archetype.Explosion? explosion)
    {
        return explosion != null && explosion.radius > 0.0001 &&
            (explosion.impulse > 0.0001 || explosion.hullDamage > 0.0001 || explosion.energyDamage > 0.0001);
    }
}

internal static partial class GameObject_cpp
{
    internal const int NOT_SUPPORTED = -3;
    internal const FORMATION_RTYPE NO_FORMATION = (FORMATION_RTYPE)(-8);
}
