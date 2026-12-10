
namespace Liberty.Game.Server;
using static Liberty.Game.Server.CounterMeasure_cpp;

public partial class CounterMeasure
{
    public override uint get_object_type()
    {
        return OBJ_COUNTERMEASURE;
    }

    public override bool instantiate_cobject(Archetype.Root? archetype)
    {
        CBase_state.cobj = CObject.Alloc(CObject.Class.CCOUNTERMEASURE_OBJECT);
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

        CCounterMeasure? counterMeasure = CObjectCast<CCounterMeasure>(CBase_state.cobj);
        counterMeasure.update(delta, CObject.UPDATE_DEFAULT);
        if (!counterMeasure.is_alive())
        {
            object_destroyed(VANISH, 0);
        }
        return !is_dead();
    }

    public void start()
    {
        Archetype.CounterMeasure archetype = (Archetype.CounterMeasure)CBase_state.cobj.get_archetype();
        CObject?[] objects = new CObject?[MAX_MISSILES];
        int count = PhySys.FindSphereCollisions(starSystem.get_id(), get_position(), archetype.range, objects);
        for (int i = 0; i < count; i++)
        {
            CGuided? guided = CObjectCast<CGuided>(objects[i]);
            if (guided == null || guided.get_owner() == CObjectCast<CCounterMeasure>(CBase_state.cobj).get_owner())
            {
                continue;
            }

            GameObject? missile = starSystem.find(guided.get_id());
            if (missile != null)
            {
                int chance = 100 * CRuntime.rand() / 0x8000;
                if (chance <= archetype.diversionPctg)
                {
                    missile.set_target(this, SUBOBJ_ID_NONE, 0);
                }
            }
        }
    }

    public override bool object_destroyed(DestroyType type, uint killer)
    {
        base.object_destroyed(type, killer);

        Archetype.Root? archetype = CBase_state.cobj.get_archetype();
        if (type == FUSE && !archetype.explosionArch.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.explosionArch);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent();
                @event.projectileID = get_id();
                @event.attackerID = CObjectCast<CProjectile>(CBase_state.cobj).get_owner();
                @event.cause = DC_EXPLOSION;
                @event.position = get_position();
                @event.explosion = explosion;
                starSystem.explosion(@event);
            }
        }
        return true;
    }

    public override void process_damage_hit(in DamageHit arg0, DamageList damage)
    {
        damage.set_destroyed(true);
    }

    public override void process_munition_impact(MunitionImpact arg0, DamageList damage)
    {
        damage.set_destroyed(true);
    }
}

internal static partial class CounterMeasure_cpp
{
    internal const int MAX_MISSILES = 30;
}
