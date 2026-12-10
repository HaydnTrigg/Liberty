
namespace Liberty.Game.Common;
using static Liberty.Game.Common.IObjImpl_cpp;

public partial class IObjInspectImpl
{
    public IObjInspectImpl()
    {
        Watchable.Construct(this);
    }

    public override int get_toughness()
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj != null)
        {
            uint rank = 0;
            Reputation.Vibe.GetRank(eqobj.vibe, ref rank);
            return (int)rank;
        }
        return 0;
    }

    public override CObject? cobject()
    {
        return CBase_state.cobj;
    }

    public override ref readonly Vector get_position()
    {
        return ref CBase_state.cobj.get_position();
    }

    public override Vector get_velocity()
    {
        return CBase_state.cobj.get_velocity();
    }

    public override Vector get_angular_velocity()
    {
        return CBase_state.cobj.get_angular_velocity();
    }

    public override ref readonly Matrix3 get_orientation()
    {
        return ref CBase_state.cobj.get_orientation();
    }

    public override ref readonly Transform get_transform()
    {
        return ref CBase_state.cobj.get_transform();
    }

    public override int get_index()
    {
        return CBase_state.cobj.get_index();
    }

    public override uint get_id()
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        return simple != null ? simple.get_id() : 0;
    }

    public override int get_good_id(ref uint good)
    {
        CLoot? loot = CLoot.cast(CBase_state.cobj);
        if (loot != null)
        {
            good = Arch2Good(loot.contents_arch().get_id());
            return 0;
        }
        return -3;
    }

    public override int get_archetype_extents(ref Vector min, ref Vector max)
    {
        if (CBase_state.cobj.get_surface_extents(ref min, ref max))
        {
            return 0;
        }

        min.X = min.Y = min.Z = 0.0f;
        max.X = max.Y = max.Z = 0.0f;
        return -5;
    }

    public override int get_physical_radius(ref float radius, ref Vector center)
    {
        radius = CBase_state.cobj.get_physical_radius_r(ref center);
        return 0;
    }

    public override float get_mass()
    {
        return CBase_state.cobj.get_mass();
    }

    public override int get_status(ref float hit_pts)
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        if (simple == null)
        {
            return -3;
        }
        if (simple.get_type() != LANE_RING_TYPE)
        {
            hit_pts = simple.get_relative_health();
            if (hit_pts < 0.0f)
            {
                hit_pts = 0.0f;
            }
            return 0;
        }

        int result = -3;
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        CEquipTraverser traverser = new((int)CEquip.SHIELD_TYPE);
        for (CEquip? shield = eqobj.equipManager.Traverse(traverser); shield != null; shield = eqobj.equipManager.Traverse(traverser))
        {
            result = 0;
            if (!shield.IsFunctioning())
            {
                hit_pts = 0.0f;
                break;
            }
            hit_pts = 1.0f;
        }
        return result;
    }

    public override int get_status(ref float hit_pts, ref float max_hit_pts)
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        if (simple != null)
        {
            hit_pts = simple.get_hit_pts();
            max_hit_pts = simple.get_max_hit_pts();
            return 0;
        }
        return -3;
    }

    public override int get_shield_status(ref float health, ref bool online)
    {
        float shield = 0.0f;
        float max_shield = 0.0f;
        int result = get_shield_status(ref shield, ref max_shield, ref online);
        if (result == 0)
        {
            health = max_shield > 0.0f ? shield / max_shield : 0.0f;
        }
        return result;
    }

    public override int get_shield_status(ref float health, ref float max_health, ref bool online)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        health = 0.0f;
        max_health = 0.0f;
        online = false;
        CEquipTraverser traverser = new((int)CEquip.SHIELD_TYPE);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
        {
            health += equip.GetHitPoints();
            max_health += equip.GetMaxHitPoints();
            online = equip.IsFunctioning();
        }
        return 0;
    }

    public override int get_data(ref object? data)
    {
        data = null;
        return -3;
    }

    public override float get_time_to_accelerate(float from, float to, float drag, IObject.ThrustEquipType thrust)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_time_to_accelerate(from, to, drag, thrust) : -1.0f;
    }

    public override float get_distance_travelled(float from, float to, float drag, IObject.ThrustEquipType thrust)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_distance_travelled(from, to, drag, thrust) : -1.0f;
    }

    public override float get_initial_speed_to_coast_distance(float distance, bool cruise)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_initial_speed_to_coast_distance(distance, cruise) : -1.0f;
    }

    public override float get_projected_throttle(float speed, IObject.ThrustEquipType thrust)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_projected_throttle(speed, thrust) : -1.0f;
    }

    public override float get_speed(float throttle, IObject.ThrustEquipType thrust)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_speed(throttle, thrust) : -1.0f;
    }

    public override float get_time_to_accelerate_angularly(float a, float b, float c, float d)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_time_to_accelerate_angularly(a, b, c, d) : -1.0f;
    }

    public override float get_angular_distance_travelled(float a, float b, float c, float d)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_angular_distance_travelled(a, b, c, d) : -1.0f;
    }

    public override float get_time_to_accelerate_angularly(float a, float b, float c)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_time_to_accelerate_angularly(a, b, c) : -1.0f;
    }

    public override float get_angular_distance_travelled(float a, float b, float c)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_angular_distance_travelled(a, b, c) : -1.0f;
    }

    public override float get_projected_axis_throttle_XY(float a)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_projected_axis_throttle_XY(a) : -1.0f;
    }

    public override float get_projected_axis_throttle_Z(float a)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_projected_axis_throttle_Z(a) : -1.0f;
    }

    public override float get_angular_speed_XY(float a, float b)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_angular_speed_XY(a, b) : -1.0f;
    }

    public override float get_angular_speed_Z(float a)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_angular_speed_Z(a) : -1.0f;
    }

    public override float get_max_bank_angle()
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_max_bank_angle() : 0.0f;
    }

    public override int get_throttle(ref float throttle)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            throttle = ship.get_throttle();
            return 0;
        }
        return -3;
    }

    public override int get_axis_throttle(ref Vector throttle)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            throttle = ship.get_axis_throttle();
            return 0;
        }
        return -3;
    }

    public override int get_nudge_vec(ref Vector nudge)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            nudge = ship.get_nudge_vec();
            return 0;
        }
        return -3;
    }

    public override int get_strafe_dir(ref StrafeDir direction)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            direction = ship.get_strafe_dir();
            return 0;
        }
        return -3;
    }

    public override int is_cruise_active(ref bool active)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            active = ship.is_cruise_active();
            return 0;
        }
        return -3;
    }

    public override int is_cruise_active(ref bool active, ref bool charging)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship == null)
        {
            return -3;
        }

        CEEngine? engine = CEEngine.cast(ship.equipManager.FindFirst(CEquip.ENGINE_TYPE));
        if (engine == null)
        {
            return -3;
        }

        active = engine.IsCruiseEngaged();
        charging = active ? engine.GetCruiseChargeTimeElapsed() < engine.GetCruiseChargeTime() : false;
        return 0;
    }

    public override int are_thrusters_active(ref bool active)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            active = ship.any_thrusters_on();
            return 0;
        }
        return -3;
    }

    public override int get_attitude_towards(ref float attitude, IObjInspect? other)
    {
        if (other == null)
        {
            return -4;
        }

        CEqObj? them = CEqObj.cast(other.cobject());
        CEqObj? me = CEqObj.cast(CBase_state.cobj);
        if (them != null && me != null)
        {
            attitude = me.attitude_towards(them);
            return 0;
        }
        return -3;
    }

    public override int get_attitude_towards_symmetrical(ref float attitude, IObjInspect? other, ref float other_attitude)
    {
        if (other == null)
        {
            return -4;
        }

        CEqObj? them = CEqObj.cast(other.cobject());
        CEqObj? me = CEqObj.cast(CBase_state.cobj);
        if (them != null && me != null)
        {
            me.attitude_towards_symmetrical(ref attitude, them, ref other_attitude);
            return 0;
        }
        return -3;
    }

    public override int get_reputation(ref float feeling, uint group)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj != null)
        {
            return Reputation.Vibe.GetGroupFeelingsTowards(eqobj.vibe, group, ref feeling) != 0 ? -4 : 0;
        }
        return -3;
    }

    public override int get_target(ref IObjRW? target)
    {
        switch (CBase_state.cobj.objectClass)
        {
            case CObject.Class.CGUIDED_OBJECT:
                target = ((CGuided)CBase_state.cobj).get_target();
                return 0;
            case CObject.Class.CSHIP_OBJECT:
                target = ((CShip)CBase_state.cobj).get_target();
                return 0;
            default:
                return -3;
        }
    }

    public override int get_rank(ref uint rank)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        uint value = 0;
        if (Reputation.Vibe.GetRank(eqobj.get_vibe(), ref value) != 0)
        {
            return -2;
        }
        rank = value;
        return 0;
    }

    public override int get_affiliation(ref uint group)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        uint value = 0;
        if (Reputation.Vibe.GetAffiliation(eqobj.get_vibe(), ref value, false) != 0)
        {
            return -2;
        }
        group = value;
        return 0;
    }

    public override int get_type(ref uint type)
    {
        type = 0;
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        if (simple != null)
        {
            type = simple.get_type();
            return 0;
        }
        return -3;
    }

    public override int get_base(ref uint @base)
    {
        CSolar? solar = CSolar.cast(CBase_state.cobj);
        if (solar != null)
        {
            @base = solar.get_base();
            return 0;
        }
        return -3;
    }

    public override int get_dock_target(ref uint target)
    {
        CSolar? solar = CSolar.cast(CBase_state.cobj);
        if (solar != null)
        {
            target = solar.get_dock_target();
            return 0;
        }
        return -3;
    }

    public override int get_zone_props(ref uint properties)
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        if (simple == null)
        {
            return -3;
        }

        Universe.IZone? zone = simple.currentDamageZone;
        if (zone != null)
        {
            properties = zone.get_properties();
            return 0;
        }
        properties = 0;
        return -2;
    }

    public override float get_scanner_interference()
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        return simple != null ? simple.get_scanner_interference() : 0.0f;
    }

    public override int get_power(ref float power)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj != null)
        {
            power = eqobj.get_power();
            return 0;
        }
        return -3;
    }

    public override bool is_dying()
    {
        return false;
    }

    public override bool is_player()
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.is_player() : false;
    }

    public override int get_hardpoint(string? name, ref Vector position, ref Matrix3 orientation)
    {
        return HardpointPosition(CBase_state.cobj.get_index(), name, ref position, ref orientation) ? 0 : -2;
    }

    private int find_equipment(ref CEquip? equipment, ushort id)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        equipment = eqobj.equipManager.FindByID(id);
        return equipment != null && !equipment.IsDestroyed() ? 0 : -2;
    }

    public override int find_equipment(global::System.Span<ushort> ids, uint max_ids, uint types)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        uint count = 0;
        CEquipTraverser traverser = new((int)types);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null && count < max_ids;
            equip = eqobj.equipManager.Traverse(traverser))
        {
            ids[(int)count++] = equip.GetID();
        }
        if (count < max_ids)
        {
            ids[(int)count] = SUBOBJ_ID_NONE;
        }
        return 0;
    }

    public override int get_equipment_status(EquipStatus status, ushort id)
    {
        CEquip? equip = null;
        int result = find_equipment(ref equip, id);
        if (result == 0)
        {
            equip.GetStatus(status);
        }
        return result;
    }

    public override int get_tgt_lead_fire_pos(ushort gun, ref Vector position)
    {
        CEquip? equip = null;
        int result = find_equipment(ref equip, gun);
        if (result != 0)
        {
            return result;
        }
        if (equip.GetType() != CEquip.GUN_TYPE)
        {
            return -3;
        }
        return ((CEGun)equip).ComputeTgtLeadPosition(ref position) ? 0 : -1;
    }

    public override int is_pointing_at(ref bool pointing, ushort gun, float tolerance)
    {
        CEquip? equip = null;
        int result = find_equipment(ref equip, gun);
        if (result != 0)
        {
            return result;
        }
        if (equip.GetType() != CEquip.GUN_TYPE)
        {
            return -3;
        }
        pointing = ((CEGun)equip).CanSeeTargetObject(tolerance);
        return 0;
    }

    public override int can_point_at(ref bool can, ushort gun, in Vector position, float tolerance)
    {
        CEquip? equip = null;
        int result = find_equipment(ref equip, gun);
        if (result != 0)
        {
            return result;
        }
        if (equip.GetType() != CEquip.GUN_TYPE)
        {
            return -3;
        }
        can = ((CEGun)equip).CanPointAt(position, tolerance);
        return 0;
    }

    public override int get_subtarget(ref ushort sub_obj)
    {
        switch (CBase_state.cobj.objectClass)
        {
            case CObject.Class.CGUIDED_OBJECT:
                sub_obj = ((CGuided)CBase_state.cobj).get_sub_target();
                return 0;
            case CObject.Class.CSHIP_OBJECT:
                sub_obj = ((CShip)CBase_state.cobj).get_sub_target();
                return 0;
            default:
                return -3;
        }
    }

    public override int get_subtarget_center_of_mass(ref Vector center)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        ushort sub_obj = 0;
        if (ship == null || get_subtarget(ref sub_obj) != 0)
        {
            return -3;
        }
        if (sub_obj == SUBOBJ_ID_NONE)
        {
            return -1;
        }

        IObjRW? target = ship.get_target();
        return target != null ? target.get_sub_obj_center_of_mass(sub_obj, ref center) : -5;
    }

    public override int get_formation_offset(ref Vector offset)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            offset = ship.formationOffset;
            return 0;
        }
        return -3;
    }

    public override int get_formation_leader(ref IObjRW? leader)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            leader = (IObjRW?)ship.formationLeader.watched;
            return 0;
        }
        return -3;
    }

    public override int get_hold_left(ref float volume)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            volume = ship.get_cargo_hold_remaining();
            return 0;
        }
        return -3;
    }

    public override Vector get_center_of_mass()
    {
        return CBase_state.cobj.get_center_of_mass();
    }

    public override int get_sub_obj_center_of_mass(ushort sub_obj, ref Vector center)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj != null)
        {
            return eqobj.get_sub_obj_center_of_mass(sub_obj, ref center) ? 0 : -2;
        }
        return -3;
    }

    public override bool is_targetable()
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        return simple != null ? simple.is_targetable() : false;
    }

    public override int get_scanlist(ref ScanList? list, uint types, bool all)
    {
        list = null;

        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }
        CEScanner? scanner = (CEScanner?)eqobj.equipManager.FindFirst(CEquip.SCANNER_TYPE);
        if (scanner == null)
        {
            return -2;
        }

        if (!all)
        {
            scanner.clear_cache();
        }
        scanner.scan_for_types(types);
        list = scanner.scanList;
        return 0;
    }

    public override int get_equipment_val(EquipmentVal value, ushort id, EquipmentValType type, float time)
    {
        CEquip? equip = null;
        int result = find_equipment(ref equip, id);
        if (result != 0)
        {
            return result;
        }

        result = -3;
        int kind = (int)type;
        switch (equip.GetType())
        {
            case CEquip.GUN_TYPE:
            {
                CEGun gun = (CEGun)equip;
                result = 0;
                switch (kind)
                {
                    case 0:
                        value.f = gun.GetPowerDrawPerFire();
                        break;
                    case 1:
                        value.f = gun.GetProjectilesPerFire() * gun.MunitionArch().hullDamage;
                        break;
                    case 2:
                        value.f = gun.GunArch().refireDelay;
                        break;
                    case 3:
                        value.i = gun.GetAmmoCount();
                        break;
                    case 5:
                        value.f = gun.GetMunitionRange();
                        break;
                    case 6:
                        if (gun.MunitionArch().cruiseDisruptor == true)
                        {
                            value.i = 3;
                        }
                        else if (gun.MunitionArch().hpType == HP_TORPEDO)
                        {
                            value.i = 2;
                        }
                        else
                        {
                            value.i = gun.MunitionArch().seeker != Archetype.Munition.SeekerType.None ? 1 : 0;
                        }
                        break;
                    case 8:
                        value.f = gun.GunArch().muzzleVelocity;
                        break;
                    case 9:
                        value.b = gun.GunArch().autoTurret;
                        break;
                    case 10:
                        value.b = gun.MunitionArch().seeker != Archetype.Munition.SeekerType.None;
                        break;
                    case 11:
                    {
                        CSimple? target = null;
                        ushort sub_obj = 0;
                        gun.GetTarget(ref target, ref sub_obj);
                        value.u = target != null ? target.get_id() : 0;
                        break;
                    }
                    default:
                        result = -3;
                        break;
                }
                break;
            }

            case CEquip.THRUSTER_TYPE:
                if (kind == 0)
                {
                    value.f = ((CEThruster)equip).GetPowerDraw();
                    result = 0;
                }
                break;

            case CEquip.ENGINE_TYPE:
                if (kind == 0)
                {
                    float throttle = global::System.Math.Max(-1.0f, global::System.Math.Min(1.0f, time));
                    if (throttle != time)
                    {
                        return -4;
                    }
                    value.f = ((CEEngine)equip).GetPowerDraw(throttle);
                    result = 0;
                }
                break;

            case CEquip.POWER_TYPE:
                if (kind == 0)
                {
                    value.f = ((CEPower)equip).GetChargeRate();
                    result = 0;
                }
                else if (kind == 4)
                {
                    value.f = ((CEPower)equip).GetCapacity();
                    result = 0;
                }
                break;

            case CEquip.SCANNER_TYPE:
                if (kind == 5)
                {
                    value.f = ((CEScanner)equip).GetRadarRange();
                    result = 0;
                }
                else if (kind == 7)
                {
                    value.f = ((CEScanner)equip).ScannerArch().cargoScanRange;
                    result = 0;
                }
                break;

            case CEquip.TRACTOR_TYPE:
                if (kind == 5)
                {
                    value.f = ((CETractor)equip).GetRange();
                    result = 0;
                }
                break;
        }
        return result;
    }

    public override bool has_dock_hardpoints()
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return false;
        }

        foreach (Archetype.DockHardpointInfo dock in eqobj.eqobjarch().dockInfo)
        {
            if (dock.type == (int)TERMINAL_BERTH || dock.type == (int)TERMINAL_RING || dock.type == (int)TERMINAL_JUMP)
            {
                return true;
            }
        }
        return false;
    }

    public override int get_dock_hardpoints(int index, ref TERMINAL_TYPE type, ref Transform dock, ref Transform approach1, ref Transform approach2, ref float radius)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -5;
        }

        Archetype.EqObj? arch = eqobj.eqobjarch();
        if (!arch.dock_terminal_valid(index))
        {
            return -4;
        }

        Archetype.DockHardpointInfo info = arch.dockInfo[index];
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref type))
        {
            type = (TERMINAL_TYPE)info.type;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref radius))
        {
            radius = info.radius;
        }

        string hardpoint = info.hardpoint.get_string();
        if (get_hardpoint(hardpoint, ref dock.Translation, ref dock.Orientation) != 0 ||
            hardpoint.IndexOf("hpdockmount", global::System.StringComparison.Ordinal) < 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Common/IObjImpl.cpp", 982,
                "station hardpoint in file must be misnamed");
            return -5;
        }

        int result = 0;
        char letter = CRuntime.CharAt(hardpoint, hardpoint.Length - 1);
        string name;

        name = Text.Fit(CFormat.Sprintf("%s%c01", "hpdockpoint", letter), 64 - 1);
        if (get_hardpoint(name, ref approach1.Translation, ref approach1.Orientation) != 0)
        {
            result = -2;
            approach1 = dock;
        }

        name = Text.Fit(CFormat.Sprintf("%s%c02", "hpdockpoint", letter), 64 - 1);
        if (get_hardpoint(name, ref approach2.Translation, ref approach2.Orientation) != 0)
        {
            result = -2;
            approach2 = dock;
        }
        return result;
    }

    public override int enumerate_subtargets(IObjInspect.SubtargetEnumerator? enumerator)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        CEquipTraverser traverser = new((int)CEquip.ATTACHED_TYPES);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
        {
            if (!enumerator.equipment(equip.GetID(), equip.GetType()))
            {
                break;
            }
        }

        CArchGrpTraverser groups = new();
        for (CArchGroup? group = eqobj.archGroupManager.Traverse(groups); group != null; group = eqobj.archGroupManager.Traverse(groups))
        {
            if (!enumerator.collision_group(group.group.id, group.GetCollisionGroupType()))
            {
                break;
            }
        }
        return 0;
    }

    public override int enumerate_cargo(IObjInspect.CargoEnumerator? enumerator)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        CEquipTraverser traverser = new((int)CEquip.CARGO_TYPE);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
        {
            if (!enumerator.cargo(equip.GetID(), equip.EquipArch(), ((CECargo)equip).GetCount()))
            {
                break;
            }
        }
        return 0;
    }

    public override int scan_cargo(IObjRW? scanner_target, EquipDescVector cargo)
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -3;
        }

        CEScanner? scanner = (CEScanner?)eqobj.equipManager.FindFirst(CEquip.SCANNER_TYPE);
        CEqObj? other = CEqObj.cast(scanner_target.cobject());
        if (scanner != null && other != null && (int)scanner.ScanCargo(other) == 2)
        {
            cargo.equip.CopyFromDeep(scanner.scannedCargo);
            return 0;
        }
        return -3;
    }

    public override int get_lane_direction(in Transform transform, ref bool forward)
    {
        CSolar? solar = CSolar.cast(CBase_state.cobj);
        if (solar == null || !solar.is_lane_ring())
        {
            return -4;
        }

        float radius = 0;
        Vector center = default;
        if (get_physical_radius(ref radius, ref center) != 0)
        {
            center = get_position();
        }
        forward = Vector.Dot(center - transform.Translation, get_orientation().GetK()) < 0.0f;
        return 0;
    }

    public override int get_ring_side(in Transform transform, ref bool side)
    {
        CSolar? solar = CSolar.cast(CBase_state.cobj);
        if (solar == null || !solar.is_lane_ring())
        {
            return -4;
        }

        Vector axis = get_orientation().GetK();
        side = Vector.Dot(transform.Translation - get_position(), axis) > 0.0f;
        return 0;
    }

    public override int traverse_rings(ref uint ring, bool forward)
    {
        CSolar? solar = CSolar.cast(CBase_state.cobj);
        if (solar == null || !solar.is_lane_ring())
        {
            return -4;
        }

        ring = forward ? solar.nextRing : solar.prevRing;
        return (ring & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public override int is_using_tradelane(ref bool using_lane)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        using_lane = ship != null ? ship.is_using_tradelane() : false;
        return 0;
    }

    public override int get_lane_start(IObjInspect? lane, ref IObjInspect? start, ref Vector position, ref Vector direction)
    {
        CSimple? simple = CSimple.cast(CBase_state.cobj);
        if (simple == null)
        {
            return -3;
        }
        return Globals.get_lane_start(this, lane, ref start, ref position, ref direction, simple.objectDB);
    }

    public override int get_follow_offset(ref Vector offset)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            offset = ship.get_follow_offset();
        }
        return 0;
    }

    public override int get_follow_leader(ref IObjRW? leader)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        if (ship != null)
        {
            leader = ship.get_follow_leader();
        }
        return 0;
    }

    public override bool generate_follow_offset(IObjInspect? leader, ref Transform offset)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.generate_follow_offset(leader, ref offset) : false;
    }

    public override int get_behavior_id()
    {
        CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
        if (eqobj == null)
        {
            return -1;
        }

        IBehaviorManager? manager = eqobj.get_behavior_interface();
        if (manager != null)
        {
            return manager.behaviorID;
        }
        return eqobj.behaviorID.ToInt();
    }

    public override int get_formation_followers(global::System.Span<IObjRW?> followers, uint max_followers)
    {
        CShip? ship = CShip.cast(CBase_state.cobj);
        return ship != null ? ship.get_formation_followers(followers, max_followers) : 0;
    }

    public override int get_atmosphere_range(ref float range)
    {
        CSolar? solar = CSolar.cast(CBase_state.cobj);
        if (solar != null)
        {
            range = solar.get_atmosphere_range();
            return 0;
        }
        return -3;
    }
}

internal static partial class IObjImpl_cpp
{
    internal const uint LANE_RING_TYPE = 0x80;
}
