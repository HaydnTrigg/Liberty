
namespace Liberty.Game.Server;
using static Liberty.Game.Server.ServerFuseAction_cpp;

public partial class ServerFuseAction
{
    protected internal GameObject? FindInOwnerSystem(uint id)
    {
        if (owner == null || owner.starSystem == null)
        {
            return null;
        }
        return owner.starSystem.find(id, OBJ_SHIPS);
    }

    protected internal uint GetInflictorPlayer(uint id)
    {
        GameObject? inflictor = FindInOwnerSystem(id);
        return inflictor != null ? inflictor.csimple().GetOwnerPlayer() : 0;
    }
}

public partial class DestroyRootAction
{
    public override FuseAction? Clone()
    {
        DestroyRootAction action = new DestroyRootAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            ReadFuseActionValue(ini);
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            owner.object_destroyed(FUSE, @object);
        }
        base.Trigger(@object, sub_obj);
    }
}

public partial class DamageRootAction
{
    public override FuseAction? Clone()
    {
        DamageRootAction action = new DamageRootAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("damage_type"))
            {
                relative = IsRelative(ini.get_value_string(), true);
            }
            else if (ini.is_value("hitpoints"))
            {
                hitpoints = ini.get_value_int(0);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
            owner.damage_root((float)hitpoints, relative, damage);
            owner.apply_damage_list(damage);
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(DamageRootAction other)
    {
        base.CopyArchProperties(other);
        hitpoints = other.hitpoints;
        relative = other.relative;
    }
}

public partial class DestroyGroupAction
{
    public override FuseAction? Clone()
    {
        DestroyGroupAction action = new DestroyGroupAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("group_name"))
            {
                groupName = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("fate"))
            {
                ReadFate(ini.get_value_string(), ref fate, false);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            if (CRuntime.StrICmp(groupName, RandomName()) == 0)
            {
                CEqObj? eqobj = owner.ceqobj();
                int living = eqobj.archGroupManager.NumLiving();
                if (living > 0)
                {
                    int pick = CRuntime.rand() * living / (CRuntime.RAND_MAX + 1);
                    int count = 0;
                    CArchGrpTraverser traverser = new CArchGrpTraverser();
                    for (CArchGroup? group = eqobj.archGroupManager.Traverse(traverser); group != null;
                        group = eqobj.archGroupManager.Traverse(traverser))
                    {
                        if (group.state != 2 && group.state != 3 && ++count == pick)
                        {
                            groupName = group.Name();
                            break;
                        }
                    }
                }
                else
                {
                    groupName.clear();
                }
            }

            if (CRuntime.CharAt(groupName.value, 0) != 0)
            {
                DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
                owner.destroy_group(groupName, fate, damage);
                owner.apply_damage_list(damage);
            }
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(DestroyGroupAction other)
    {
        base.CopyArchProperties(other);
        groupName = other.groupName;
        fate = other.fate;
    }
}

public partial class DamageGroupAction
{
    public override FuseAction? Clone()
    {
        DamageGroupAction action = new DamageGroupAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("group_name"))
            {
                groupName = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("damage_type"))
            {
                relative = IsRelative(ini.get_value_string(), false);
            }
            else if (ini.is_value("hitpoints"))
            {
                hitpoints = ini.get_value_int(0);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
            owner.damage_group(groupName, (float)hitpoints, relative, damage);
            owner.apply_damage_list(damage);
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(DamageGroupAction other)
    {
        base.CopyArchProperties(other);
        groupName = other.groupName;
        hitpoints = other.hitpoints;
        relative = other.relative;
    }
}

public partial class DestroyHardpointAttachmentAction
{
    public override FuseAction? Clone()
    {
        DestroyHardpointAttachmentAction action = new DestroyHardpointAttachmentAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("hardpoint"))
            {
                hardpoint = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("fate"))
            {
                ReadFate(ini.get_value_string(), ref fate, true);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            if (CRuntime.StrICmp(hardpoint, RandomName()) == 0)
            {
                CEqObj? eqobj = owner.ceqobj();
                int count = 0;
                CEquipTraverser traverser = new CEquipTraverser((int)EQUIP_ATTACHED);
                for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null;
                    equip = eqobj.equipManager.Traverse(traverser))
                {
                    if (!equip.IsDestroyed())
                    {
                        count++;
                    }
                }

                if (count != 0)
                {
                    int pick = CRuntime.rand() * count / (CRuntime.RAND_MAX + 1);
                    count = 0;
                    traverser.Restart();
                    for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null;
                        equip = eqobj.equipManager.Traverse(traverser))
                    {
                        if (++count == pick)
                        {
                            hardpoint = ((CExternalEquip)equip).GetParentHPName();
                            break;
                        }
                    }
                }
                else
                {
                    hardpoint.clear();
                }
            }

            if (CRuntime.CharAt(hardpoint.value, 0) != 0)
            {
                DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
                owner.destroy_hp_attachment(hardpoint, fate, damage);
                owner.apply_damage_list(damage);
            }
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(DestroyHardpointAttachmentAction other)
    {
        base.CopyArchProperties(other);
        hardpoint = other.hardpoint;
        fate = other.fate;
    }
}

public partial class DamageHardpointAttachmentAction
{
    public override FuseAction? Clone()
    {
        DamageHardpointAttachmentAction action = new DamageHardpointAttachmentAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("hardpoint"))
            {
                hardpoint = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("damage_type"))
            {
                relative = IsRelative(ini.get_value_string(), false);
            }
            else if (ini.is_value("hitpoints"))
            {
                hitpoints = ini.get_value_int(0);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
            owner.damage_hp_attachment(hardpoint, (float)hitpoints, relative, damage);
            owner.apply_damage_list(damage);
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(DamageHardpointAttachmentAction other)
    {
        base.CopyArchProperties(other);
        hardpoint = other.hardpoint;
        hitpoints = other.hitpoints;
        relative = other.relative;
    }
}

public partial class IgniteFuseAction
{
    public override FuseAction? Clone()
    {
        IgniteFuseAction action = new IgniteFuseAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("fuse"))
            {
                fuse.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("fuse_t"))
            {
                fuseT = ini.get_value_float(0);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            owner.light_fuse(@object, fuse, sub_obj, fuseT, -1.0f);
        }
        base.Trigger(@object, sub_obj);
    }

    public override void UnTrigger(ushort sub_obj)
    {
        base.UnTrigger(sub_obj);
        triggered = false;
        owner.unlight_fuse(fuse, sub_obj, fuseT);
    }

    protected internal void CopyArchProperties(IgniteFuseAction other)
    {
        base.CopyArchProperties(other);
        fuse = other.fuse;
        fuseT = other.fuseT;
    }
}

public partial class ImpulseAction
{
    public override FuseAction? Clone()
    {
        ImpulseAction action = new ImpulseAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("hardpoint"))
            {
                hardpoint = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("force"))
            {
                force = ini.get_value_float(0);
            }
            else if (ini.is_value("radius"))
            {
                radius = ini.get_value_float(0);
            }
            else if (ini.is_value("damage"))
            {
                damage = ini.get_value_float(0);
            }
            else if (ini.is_value("pos_offset"))
            {
                float z = ini.get_value_float(2);
                float y = ini.get_value_float(1);
                float x = ini.get_value_float(0);
                posOffset = new Vector(x, y, z);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            GameObject? found = null;
            StarSystem? system = null;
            int parent = -1;
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            if (FindObject(owner.get_id(), ref found, ref system) && system != null &&
                FindHardpoint_PS(owner.get_index(), hardpoint, ref parent, ref info))
            {
                HardpointToWorld(owner.get_index(), ref info);
                Vector position = Matrix3.TransposeMultiply(info.Orientation, posOffset) + info.Point;

                Archetype.Explosion explosion = new Archetype.Explosion(new ID_String("FuseImpulse"));
                explosion.radius = radius;
                explosion.impulse = force;
                explosion.hullDamage = damage;

                ExplosionDamageEvent @event = new ExplosionDamageEvent();
                @event.attackerID = owner.get_id();
                @event.projectileID = owner.get_id();
                @event.cause = DC_FUSE;
                @event.position = position;
                @event.explosion = explosion;
                system.explosion(@event);
            }
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(ImpulseAction other)
    {
        base.CopyArchProperties(other);
        hardpoint = other.hardpoint;
        force = other.force;
        radius = other.radius;
        damage = other.damage;
        posOffset = other.posOffset;
    }
}

public partial class TumbleAction
{
    public override FuseAction? Clone()
    {
        TumbleAction action = new TumbleAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.is_value("ang_drag_scale"))
            {
                angDragScale = ini.get_value_float(0);
            }
            else if (ini.is_value("turn_throttle_x"))
            {
                turnThrottleLow.X = ini.get_value_float(0);
                turnThrottleHigh.X = ini.get_value_float(1);
            }
            else if (ini.is_value("turn_throttle_y"))
            {
                turnThrottleLow.Y = ini.get_value_float(0);
                turnThrottleHigh.Y = ini.get_value_float(1);
            }
            else if (ini.is_value("turn_throttle_z"))
            {
                turnThrottleLow.Z = ini.get_value_float(0);
                turnThrottleHigh.Z = ini.get_value_float(1);
            }
            else if (ini.is_value("throttle"))
            {
                throttleLow = ini.get_value_float(0);
                throttleHigh = ini.get_value_float(1);
            }
            else if (ini.is_value("engine_kill"))
            {
                engineKill = ini.get_value_bool(0);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            CShip? ship = CObjectCast<CShip>(owner);
            if (owner.csimple().GetOwnerPlayer() == 0 && ship != null)
            {
                CEqObj? eqobj = owner.ceqobj();
                if (eqobj.get_behavior_interface() == null)
                {
                    ship.angularDragFactor = angDragScale;

                    Vector turn = default;
                    turn.X = RandomRange(turnThrottleLow.X, turnThrottleHigh.X);
                    turn.Y = RandomRange(turnThrottleLow.Y, turnThrottleHigh.Y);
                    turn.Z = RandomRange(turnThrottleLow.Z, turnThrottleHigh.Z);
                    owner.set_axis_throttle(owner.get_transform().Rotate(turn));
                    owner.set_throttle(RandomRange(throttleLow, throttleHigh));

                    if (engineKill)
                    {
                        CEquipTraverser traverser = new CEquipTraverser((int)EQUIP_ENGINE);
                        CEquip? engine;
                        while ((engine = eqobj.equipManager.Traverse(traverser)) != null)
                        {
                            owner.toggle_item(engine.GetID(), false, 0);
                        }
                    }
                }
            }
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(TumbleAction other)
    {
        base.CopyArchProperties(other);
        angDragScale = other.angDragScale;
        throttleLow = other.throttleLow;
        throttleHigh = other.throttleHigh;
        engineKill = other.engineKill;
    }
}

public partial class MakeInvincibleAction
{
    public override FuseAction? Clone()
    {
        MakeInvincibleAction action = new MakeInvincibleAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (!ReadFuseActionValue(ini) && ini.is_value("turn_on"))
            {
                turnOn = ini.get_value_bool(0);
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            Invulnerability invulnerability = default;
            invulnerability.id = 4;
            invulnerability.invulnerable = turnOn;
            invulnerability.playerProof = turnOn;
            invulnerability.maxHitPtsLoss = turnOn ? 0.0f : 1.0f;
            owner.set_invulnerability(invulnerability);
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(MakeInvincibleAction other)
    {
        base.CopyArchProperties(other);
        turnOn = other.turnOn;
    }
}

public partial class DumpCargoAction
{
    public override FuseAction? Clone()
    {
        DumpCargoAction action = new DumpCargoAction();
        action.CopyArchProperties(this);
        return action;
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (!ReadFuseActionValue(ini) && ini.is_value("origin_hardpoint"))
            {
                originHardpoint = new CacheString(ini.get_value_string(0));
            }
        }
        return true;
    }

    public override void Trigger(uint @object, ushort sub_obj)
    {
        if (!IsTriggered())
        {
            DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
            owner.dump_cargo(originHardpoint, damage);
            owner.apply_damage_list(damage);
        }
        base.Trigger(@object, sub_obj);
    }

    protected internal void CopyArchProperties(DumpCargoAction other)
    {
        base.CopyArchProperties(other);
        originHardpoint = other.originHardpoint;
    }
}

internal static partial class ServerFuseAction_cpp
{
    internal static CacheString RandomName_random;
    internal static bool RandomName_random_guard;

    internal static ref readonly CacheString RandomName()
    {
        if (!RandomName_random_guard)
        {
            RandomName_random = new("random");
            RandomName_random_guard = true;
        }
        return ref RandomName_random;
    }

    internal static DamageList FuseDamage(uint inflictor, uint inflictor_player)
    {
        DamageList damage = new DamageList();
        damage.set_cause(DC_FUSE);
        damage.set_inflictor_id(inflictor);
        damage.set_inflictor_owner_player(inflictor_player);
        return damage;
    }

    internal static float RandomRange(float low, float high)
    {
        int r = CRuntime.rand();
        return low + (high - low) * (r / 32768.0f);
    }

    internal static bool IsRelative(string? value, bool ignore_case)
    {
        return (ignore_case ? CRuntime.StrICmp(value, "absolute") : string.CompareOrdinal(value, "absolute")) != 0;
    }

    internal static void ReadFate(string? value, ref DamageEntry.SubObjFate fate, bool loot)
    {
        if (string.CompareOrdinal(value, "debris") == 0)
        {
            fate = DamageEntry.SubObjFate.SOF_DEBRIS;
        }
        else if (string.CompareOrdinal(value, "disappear") == 0)
        {
            fate = DamageEntry.SubObjFate.SOF_DISAPPEAR;
        }
        else if (loot && string.CompareOrdinal(value, "loot") == 0)
        {
            fate = DamageEntry.SubObjFate.SOF_LOOT_SILENT;
        }
    }
}
