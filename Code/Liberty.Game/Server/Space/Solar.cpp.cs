
namespace Liberty.Game.Server;
using static Liberty.Game.Server.Solar_cpp;

public partial class Solar
{
    public Solar()
    {
    }

    protected override void Destruct()
    {
        base.kill();
        base.Destruct();
    }

    public bool attach_cobject(CSolar? solar)
    {
        CBase_state.cobj = solar;
        solar.AddRef();
        ((CBase)this).advise(true);
        return CBase_state.cobj != null;
    }

    public override bool instantiate_cobject(Archetype.Root? archetype)
    {
        CBase_state.cobj = CObject.Alloc(CObject.Class.CSOLAR_OBJECT);
        archetype.create_instance(CBase_state.cobj);
        DALib.Engine.UpdateInstance(CBase_state.cobj.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        CBase_state.cobj.open(archetype);
        ((CBase)this).advise(true);
        return CBase_state.cobj != null;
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

        CObjectCast<CSolar>(CBase_state.cobj).update(delta, CObject.UPDATE_DEFAULT);
        return true;
    }

    public override bool object_destroyed(DestroyType type, uint killer)
    {
        if (!base.object_destroyed(type, killer))
        {
            return false;
        }
        starSystem.remove_solar(this);
        return true;
    }

    public override void process_damage_hit(in DamageHit hit, DamageList damage)
    {
        if (IsDestructible(this) || hit.subObj != SUBOBJ_ID_ROOT)
        {
            base.process_damage_hit(hit, damage);
        }
    }

    public override void process_munition_impact(MunitionImpact impact, DamageList damage)
    {
        if (IsDestructible(this) || impact.subObj != SUBOBJ_ID_ROOT)
        {
            base.process_munition_impact(impact, damage);
            return;
        }

        ReportHit(this, damage);
        damage_energy(impact.munition.energyDamage, damage);
    }

    public override void process_explosion_damage_hull(ExplosionDamageEvent explosion, DamageList damage)
    {
        if (IsDestructible(this))
        {
            base.process_explosion_damage_hull(explosion, damage);
            return;
        }
        ReportHit(this, damage);
    }

    public void get_arrival_point(GameObject? arg0, ref Vector position, ref Matrix3 orientation)
    {
        uint type = get_object_type();
        if ((type & OBJ_JUMP_GATE) != 0 || (type & OBJ_JUMP_HOLE) != 0)
        {
            ref readonly Transform transform = ref get_transform();
            float angle = (float)(CRuntime.rand() * (1.0f / 32768.0f) * (2.0 * MathConstants.Pi));
            Vector offset = new Vector((float)(global::System.Math.Cos(angle) * 500.0), (float)(global::System.Math.Sin(angle) * 500.0), -350.0f);
            position = transform * offset;
            orientation = transform.Orientation;
        }
        else if ((type & OBJ_AIRLOCK_GATE) != 0)
        {
            position = get_position();
            orientation = get_orientation();
            orientation.YRotateLeft(MathConstants.Pi);
        }
        else
        {
            SERVER_ERROR("Server/Space/Solar.cpp", 164, "%s", "Invalid type in ChooseSystemArrivalLocation()");
            position = new Vector(35000.0f, 0.0f, 35000.0f);
            orientation = Matrix3.Identity;
        }
    }
}

internal static partial class Solar_cpp
{
    internal static void ReportHit(Solar? solar, DamageList damage)
    {
        DamageMessage message = new DamageMessage();
        message.system = solar.starSystem.get_id();
        message.inflictor = damage.get_inflictor_id();
        message.@object = solar.get_id();
        message.cause = (uint)damage.get_cause();
        message.relativeHealth = 1.0f;
        SendControllerMessage((int)CONTROLLER_MSG_DAMAGE, message);

        IBehaviorManager? behavior = solar.ceqobj().get_behavior_interface();
        if (behavior != null)
        {
            DamageEvent notice = new DamageEvent();
            notice.system = message.system;
            notice.inflictor = message.inflictor;
            notice.ship = message.@object;
            notice.type = (int)message.cause;

            BehaviorEvent hit = new BehaviorEvent();
            hit.type = 0;
            hit.data = notice;
            behavior.receive(hit);
        }
    }

    internal static bool IsDestructible(Solar? solar)
    {
        return CObjectCast<CSolar>(solar.CBase_state.cobj).destructible;
    }
}
