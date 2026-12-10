
namespace Liberty.Game.Server;
using static Liberty.Game.Server.Loot_cpp;

public partial class Loot
{
    public override uint get_object_type()
    {
        return OBJ_LOOT;
    }

    public override bool instantiate_cobject(Archetype.Root? archetype)
    {
        CBase_state.cobj = CObject.Alloc(CObject.Class.CLOOT_OBJECT);
        CBase_state.cobj.open(archetype);
        ((CBase)this).advise(true);
        archetype.create_instance(CBase_state.cobj);
        DALib.Engine.UpdateInstance(CBase_state.cobj.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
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

        CBase_state.cobj.update(delta, csimple().GetOwnerPlayer() == 0 ? CObject.UPDATE_DEFAULT : CObject.UPDATE_DUMB);
        update_decay(delta);
        if (is_dead())
        {
            return false;
        }

        if (!is_invulnerable())
        {
            checkTimer += delta;
            lifeLeft -= delta;
            if (checkTimer > LOOT_CHECK_TIME)
            {
                float radiusSq = LOOT_UNSEEN_RADIUS * LOOT_UNSEEN_RADIUS;
                IObjDB.Iterator it = new IObjDB.Iterator();
                it.node = null;
                it.list = null;
                it.types = OBJ_SHIPS;
                for (IObjRW? @object = starSystem.traverse(it); @object != null; @object = starSystem.traverse(it))
                {
                    if (@object.is_player() && (@object.get_position() - get_position()).MagnitudeSquared() < radiusSq)
                    {
                        lifeLeft = LOOT_UNSEEN_LIFE_TIME;
                    }
                }

                if (lifeLeft < 0.0f)
                {
                    object_destroyed(VANISH, get_id());
                }
                else
                {
                    checkTimer = 0.0f;
                }
            }
        }
        return !is_dead();
    }

    public override bool object_destroyed(DestroyType type, uint killer)
    {
        ObjectDestroyedMessage message = new ObjectDestroyedMessage();
        message.@object = get_id();
        message.killer = killer;
        message.system = starSystem.get_id();
        message.type = (uint)type;
        message.ownerPlayer = 0;
        message.position = get_position();
        SendControllerMessage((int)CONTROLLER_MSG_OBJECT_DESTROYED, message);

        base.object_destroyed(type, killer);
        if (type == FUSE)
        {
            explode();
            drop_contents();
        }
        return true;
    }

    public override void apply_damage_list(DamageList damage)
    {
        if (in_damage_callback())
        {
            SERVER_ERROR("Server/Space/Loot.cpp", 127, "ID(0x%X) Arch(%s): Tried to apply damage of type %s within another damage callback.", get_id(),
                CBase_state.cobj.get_archetype().archID.get_string(), DamageList.DmgCauseToString(damage.get_cause()));
        }

        set_damage_callback(true);

        if (!damage.damageEntries.empty())
        {
            CLoot? loot = CObjectCast<CLoot>(CBase_state.cobj);
            foreach (ref var entry in damage.damageEntries)
            {
                if (entry.subObj == SUBOBJ_ID_ROOT)
                {
                    apply_damage_entry(entry);
                }
                else if (entry.health > 0.0f)
                {
                    loot.set_contents_hit_pts(entry.health);
                }
                else
                {
                    loot.set_units(loot.get_units() - 1);
                    loot.set_contents_hit_pts(loot.contents_arch().hitPoints);
                }
            }
            starSystem.damage_applied(this, damage);
        }

        if (damage.is_destroyed() && !ignores_damage(damage) && !is_dead())
        {
            object_destroyed(FUSE, damage.get_inflictor_id());
        }

        set_damage_callback(false);
    }

    public bool update_decay(float delta)
    {
        CLoot? loot = CObjectCast<CLoot>(CBase_state.cobj);
        Archetype.Equipment? contents = loot.contents_arch();
        if (contents.get_class_type() != Archetype.AClassType.COMMODITY)
        {
            return true;
        }

        float loss = ((Archetype.Commodity)contents).get_decay_per_second() * delta;
        if (loss <= 0.0f)
        {
            return true;
        }

        decay += loss;
        if (decay > contents.hitPoints)
        {
            if (loot.get_units() == 1)
            {
                object_destroyed(FUSE, get_id());
                return false;
            }

            {
                DamageList damage = new DamageList();
                damage.set_cause(DC_DECAY);
                damage.add_damage_entry(SUBOBJ_ID_POWER, 0.0f, DamageEntry.SubObjFate.SOF_ALIVE);
                apply_damage_list(damage);
            }
            decay -= contents.hitPoints;
        }
        return true;
    }

    public void explode()
    {
        Archetype.Root? archetype = CBase_state.cobj.get_archetype();
        if (archetype.explosionArch.IsEmpty())
        {
            return;
        }

        Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.explosionArch);
        if (IsDamagingExplosion(explosion))
        {
            ExplosionDamageEvent @event = new ExplosionDamageEvent();
            @event.projectileID = get_id();
            @event.cause = DC_EXPLOSION;
            @event.position = get_position();
            @event.explosion = explosion;
            starSystem.explosion(@event);
        }
    }

    public void drop_contents()
    {
        CLoot? loot = CObjectCast<CLoot>(CBase_state.cobj);
        if (loot.get_archetype().get_class_type() != Archetype.AClassType.CARGO_POD)
        {
            return;
        }

        uint units = loot.get_units();
        uint perLoot = loot.contents_arch().unitsPerContainer;
        if (units <= perLoot)
        {
            return;
        }

        StdVector<LootLaunch> drops = new StdVector<LootLaunch>(() => new LootLaunch());
        CFLIDMaker? ids = CFLIDMaker.GetInstance();
        for (int count = 0; units > 0 && count < MAX_DROPPED; count++)
        {
            LootLaunch launch = drops.emplace_back();
            launch.id = ids.AllocateObjectID();
            launch.contents = loot.contents_arch();
            launch.contentsHitPts = loot.get_contents_hit_pts();
            launch.units = units > perLoot ? perLoot : units;
            launch.crate = launch.contents.get_loot_appearance();
            launch.hitPts = launch.crate.hitPoints;
            launch.position = get_position();
            launch.orientation = get_orientation();

            launch.velocity = get_velocity();
            double speed = Globals.RandomFraction();
            launch.velocity += random_on_unit_sphere() * (float)(speed + speed) * LOOT_DROP_SPEED;

            Vector spinI = launch.orientation.GetI() * (float)(Globals.RandomFraction() * 0.8 - 0.4);
            launch.angularVelocity = launch.orientation.GetK() * (float)(Globals.RandomFraction() * 0.8 - 0.4) + spinI;

            units -= launch.units;
        }

        if (!drops.empty())
        {
            starSystem.create_loot(get_id(), LOOT_DROPPED, drops.data(), (uint)drops.size());
        }
    }
}

internal static partial class Loot_cpp
{
    internal const float LOOT_CHECK_TIME = 3.0f;
    internal const float LOOT_DROP_SPEED = 10.0f;

    internal const int MAX_DROPPED = 5;
}
