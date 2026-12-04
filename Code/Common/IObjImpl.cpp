#include <stdio.h>
#include <string.h>

#include <algorithm>

#include "Archetype.h"
#include "CArchGroup.h"
#include "CArchGrpTraverser.h"
#include "CECargo.h"
#include "CEEngine.h"
#include "CEGun.h"
#include "CEPower.h"
#include "CEScanner.h"
#include "CETractor.h"
#include "CEThruster.h"
#include "CEqObj.h"
#include "CEquipTraverser.h"
#include "CGuided.h"
#include "CLoot.h"
#include "CShip.h"
#include "CSimple.h"
#include "CSolar.h"
#include "Common.h"
#include "IBehaviorManager.h"
#include "IObjInspectImpl.h"
#include "LaneAction.h"
#include "Reputation.h"
#include "Universe.h"

/*
 * IObjImpl.cpp
 *
 * IObjInspectImpl: the read side of an object's IObjRW, answered from its
 * CObject. Most answers are an error code: 0 done, -3 the object is not of
 * the kind that has the value, -2 / -4 / -5 as each function says.
 */

namespace
{
	// The object type of a trade lane ring.
	const unsigned int LANE_RING_TYPE = 0x80;
}

IObjInspectImpl::IObjInspectImpl()
{
}

// The rank of the object's reputation (0 for an object without one).
int IObjInspectImpl::get_toughness() const
{
	if (CEqObj* eqobj = CEqObj::cast(cobj))
	{
		unsigned int rank;
		Reputation::Vibe::GetRank(eqobj->vibe, rank);
		return rank;
	}
	return 0;
}

const CObject* IObjInspectImpl::cobject() const
{
	return cobj;
}

const Vector& IObjInspectImpl::get_position() const
{
	return cobj->get_position();
}

Vector IObjInspectImpl::get_velocity() const
{
	return cobj->get_velocity();
}

Vector IObjInspectImpl::get_angular_velocity() const
{
	return cobj->get_angular_velocity();
}

const Matrix& IObjInspectImpl::get_orientation() const
{
	return cobj->get_orientation();
}

const Transform& IObjInspectImpl::get_transform() const
{
	return cobj->get_transform();
}

INSTANCE_INDEX IObjInspectImpl::get_index() const
{
	return cobj->get_index();
}

// (0 for an object that is not a CSimple; the shipped code did not check.)
const unsigned int IObjInspectImpl::get_id() const
{
	const CSimple* simple = CSimple::cast(cobj);
	return simple ? simple->get_id() : 0;
}

// The good a loot holds (-3 for anything but loot).
int IObjInspectImpl::get_good_id(unsigned int& good) const
{
	if (CLoot* loot = CLoot::cast(cobj))
	{
		good = Arch2Good(loot->contents_arch()->get_id());
		return 0;
	}
	return -3;
}

// The extents of the object's surface; zero and -5 if it has none.
int IObjInspectImpl::get_archetype_extents(Vector& min, Vector& max) const
{
	if (cobj->get_surface_extents(min, max))
	{
		return 0;
	}

	min.x = min.y = min.z = 0.0f;
	max.x = max.y = max.z = 0.0f;
	return -5;
}

int IObjInspectImpl::get_physical_radius(float& radius, Vector& center) const
{
	radius = cobj->get_physical_radius_r(center);
	return 0;
}

float IObjInspectImpl::get_mass() const
{
	return cobj->get_mass();
}

// The relative health (not below 0); for a lane ring whether its shields
// work - 1 while every one does, 0 after the first that does not (-3 without
// one; -3 for an object that is not a CSimple - the shipped code did not
// check).
int IObjInspectImpl::get_status(float& hit_pts) const
{
	CSimple* simple = CSimple::cast(cobj);
	if (!simple)
	{
		return -3;
	}
	if (simple->get_type() != LANE_RING_TYPE)
	{
		hit_pts = simple->get_relative_health();
		if (hit_pts < 0.0f)
		{
			hit_pts = 0.0f;
		}
		return 0;
	}

	int result = -3;
	const CEqObj* eqobj = CEqObj::cast(cobj);
	CEquipTraverser traverser(CEquip::SHIELD_TYPE);
	for (const CEquip* shield = eqobj->equipManager.Traverse(traverser); shield; shield = eqobj->equipManager.Traverse(traverser))
	{
		result = 0;
		if (!shield->IsFunctioning())
		{
			hit_pts = 0.0f;
			break;
		}
		hit_pts = 1.0f;
	}
	return result;
}

int IObjInspectImpl::get_status(float& hit_pts, float& max_hit_pts) const
{
	if (CSimple* simple = CSimple::cast(cobj))
	{
		hit_pts = simple->get_hit_pts();
		max_hit_pts = simple->get_max_hit_pts();
		return 0;
	}
	return -3;
}

// The shields' strength as a fraction of their maximum (0 without a
// maximum).
int IObjInspectImpl::get_shield_status(float& health, bool& online) const
{
	float shield = 0.0f;
	float max_shield = 0.0f;
	const int result = get_shield_status(shield, max_shield, online);
	if (result == 0)
	{
		health = max_shield > 0.0f ? shield / max_shield : 0.0f;
	}
	return result;
}

// The sums of the shields' hit points and maximum hit points; 'online' is
// the last shield's IsFunctioning (-3 for an object without equipment).
int IObjInspectImpl::get_shield_status(float& health, float& max_health, bool& online) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	health = 0.0f;
	max_health = 0.0f;
	online = false;
	CEquipTraverser traverser(CEquip::SHIELD_TYPE);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip; equip = eqobj->equipManager.Traverse(traverser))
	{
		health += equip->GetHitPoints();
		max_health += equip->GetMaxHitPoints();
		online = equip->IsFunctioning();
	}
	return 0;
}

int IObjInspectImpl::get_data(const void*& data) const
{
	data = nullptr;
	return -3;
}

// The ship's movement figures; -1 for an object that is not a ship.

float IObjInspectImpl::get_time_to_accelerate(float from, float to, float drag, IObject::ThrustEquipType thrust) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_time_to_accelerate(from, to, drag, thrust) : -1.0f;
}

float IObjInspectImpl::get_distance_travelled(float from, float to, float drag, IObject::ThrustEquipType thrust) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_distance_travelled(from, to, drag, thrust) : -1.0f;
}

float IObjInspectImpl::get_initial_speed_to_coast_distance(float distance, bool cruise) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_initial_speed_to_coast_distance(distance, cruise) : -1.0f;
}

float IObjInspectImpl::get_projected_throttle(float speed, IObject::ThrustEquipType thrust) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_projected_throttle(speed, thrust) : -1.0f;
}

float IObjInspectImpl::get_speed(float throttle, IObject::ThrustEquipType thrust) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_speed(throttle, thrust) : -1.0f;
}

float IObjInspectImpl::get_time_to_accelerate_angularly(float a, float b, float c, float d) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_time_to_accelerate_angularly(a, b, c, d) : -1.0f;
}

float IObjInspectImpl::get_angular_distance_travelled(float a, float b, float c, float d) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_angular_distance_travelled(a, b, c, d) : -1.0f;
}

float IObjInspectImpl::get_time_to_accelerate_angularly(float a, float b, float c) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_time_to_accelerate_angularly(a, b, c) : -1.0f;
}

float IObjInspectImpl::get_angular_distance_travelled(float a, float b, float c) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_angular_distance_travelled(a, b, c) : -1.0f;
}

float IObjInspectImpl::get_projected_axis_throttle_XY(float a) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_projected_axis_throttle_XY(a) : -1.0f;
}

float IObjInspectImpl::get_projected_axis_throttle_Z(float a) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_projected_axis_throttle_Z(a) : -1.0f;
}

float IObjInspectImpl::get_angular_speed_XY(float a, float b) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_angular_speed_XY(a, b) : -1.0f;
}

float IObjInspectImpl::get_angular_speed_Z(float a) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_angular_speed_Z(a) : -1.0f;
}

// (0 for an object that is not a ship.)
float IObjInspectImpl::get_max_bank_angle() const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_max_bank_angle() : 0.0f;
}

int IObjInspectImpl::get_throttle(float& throttle) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		throttle = ship->get_throttle();
		return 0;
	}
	return -3;
}

int IObjInspectImpl::get_axis_throttle(Vector& throttle) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		throttle = ship->get_axis_throttle();
		return 0;
	}
	return -3;
}

int IObjInspectImpl::get_nudge_vec(Vector& nudge) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		nudge = ship->get_nudge_vec();
		return 0;
	}
	return -3;
}

int IObjInspectImpl::get_strafe_dir(StrafeDir& direction) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		direction = ship->get_strafe_dir();
		return 0;
	}
	return -3;
}

int IObjInspectImpl::is_cruise_active(bool& active) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		active = ship->is_cruise_active();
		return 0;
	}
	return -3;
}

// Whether the ship's engine cruises, and whether the cruise is still
// charging (-3 for an object that is not a ship or a ship without an
// engine).
int IObjInspectImpl::is_cruise_active(bool& active, bool& charging) const
{
	const CShip* ship = CShip::cast(cobj);
	if (!ship)
	{
		return -3;
	}

	const CEEngine* engine = CEEngine::cast(ship->equipManager.FindFirst(CEquip::ENGINE_TYPE));
	if (!engine)
	{
		return -3;
	}

	active = engine->IsCruiseEngaged();
	charging = active ? engine->GetCruiseChargeTimeElapsed() < engine->GetCruiseChargeTime() : false;
	return 0;
}

int IObjInspectImpl::are_thrusters_active(bool& active) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		active = ship->any_thrusters_on();
		return 0;
	}
	return -3;
}

// -4 without another object, -3 unless both objects are CEqObjs.
int IObjInspectImpl::get_attitude_towards(float& attitude, const IObjInspect* other) const
{
	if (!other)
	{
		return -4;
	}

	const CEqObj* them = CEqObj::cast(const_cast<CObject*>(other->cobject()));
	const CEqObj* me = CEqObj::cast(cobj);
	if (them && me)
	{
		attitude = me->attitude_towards(them);
		return 0;
	}
	return -3;
}

int IObjInspectImpl::get_attitude_towards_symmetrical(float& attitude, const IObjInspect* other, float& other_attitude) const
{
	if (!other)
	{
		return -4;
	}

	const CEqObj* them = CEqObj::cast(const_cast<CObject*>(other->cobject()));
	const CEqObj* me = CEqObj::cast(cobj);
	if (them && me)
	{
		me->attitude_towards_symmetrical(attitude, them, other_attitude);
		return 0;
	}
	return -3;
}

// -3 for an object without a reputation, -4 when the feelings cannot be had.
int IObjInspectImpl::get_reputation(float& feeling, const unsigned int& group) const
{
	if (const CEqObj* eqobj = CEqObj::cast(cobj))
	{
		return Reputation::Vibe::GetGroupFeelingsTowards(eqobj->vibe, group, feeling) ? -4 : 0;
	}
	return -3;
}

// -3 for an object that is neither a ship nor a guided munition.
int IObjInspectImpl::get_target(IObjRW*& target) const
{
	switch (cobj->objectClass)
	{
	case CObject::CGUIDED_OBJECT:
		target = static_cast<CGuided*>(cobj)->get_target();
		return 0;
	case CObject::CSHIP_OBJECT:
		target = static_cast<CShip*>(cobj)->get_target();
		return 0;
	default:
		return -3;
	}
}

// -3 for an object without a reputation, -2 when it has no rank.
int IObjInspectImpl::get_rank(unsigned int& rank) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	unsigned int value;
	if (Reputation::Vibe::GetRank(eqobj->get_vibe(), value) != 0)
	{
		return -2;
	}
	rank = value;
	return 0;
}

int IObjInspectImpl::get_affiliation(unsigned int& group) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	unsigned int value;
	if (Reputation::Vibe::GetAffiliation(eqobj->get_vibe(), value, false) != 0)
	{
		return -2;
	}
	group = value;
	return 0;
}

int IObjInspectImpl::get_type(unsigned int& type) const
{
	type = 0;
	if (CSimple* simple = CSimple::cast(cobj))
	{
		type = simple->get_type();
		return 0;
	}
	return -3;
}

// The base a solar is (0 for none).
int IObjInspectImpl::get_base(unsigned int& base) const
{
	if (CSolar* solar = CSolar::cast(cobj))
	{
		base = solar->get_base();
		return 0;
	}
	return -3;
}

int IObjInspectImpl::get_dock_target(unsigned int& target) const
{
	if (CSolar* solar = CSolar::cast(cobj))
	{
		target = solar->get_dock_target();
		return 0;
	}
	return -3;
}

// The properties of the zone the object is in (-2 and none outside a zone).
int IObjInspectImpl::get_zone_props(unsigned long& properties) const
{
	CSimple* simple = CSimple::cast(cobj);
	if (!simple)
	{
		return -3;
	}

	if (const Universe::IZone* zone = simple->currentDamageZone)
	{
		properties = zone->get_properties();
		return 0;
	}
	properties = 0;
	return -2;
}

float IObjInspectImpl::get_scanner_interference() const
{
	CSimple* simple = CSimple::cast(cobj);
	return simple ? simple->get_scanner_interference() : 0.0f;
}

int IObjInspectImpl::get_power(float& power) const
{
	if (CEqObj* eqobj = CEqObj::cast(cobj))
	{
		power = eqobj->get_power();
		return 0;
	}
	return -3;
}

bool IObjInspectImpl::is_dying() const
{
	return false;
}

bool IObjInspectImpl::is_player() const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->is_player() : false;
}

// A hardpoint of the object's model (-2 without it).
int IObjInspectImpl::get_hardpoint(const char* name, Vector* position, Matrix* orientation) const
{
	return HardpointPosition(cobj->get_index(), name, position, orientation) ? 0 : -2;
}

// -3 for an object without equipment, -2 when there is no such equipment or
// it is destroyed.
int IObjInspectImpl::find_equipment(const CEquip*& equipment, const unsigned short& id) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	equipment = eqobj->equipManager.FindByID(id);
	return equipment && !equipment->IsDestroyed() ? 0 : -2;
}

// The ids of the object's equipment of the classes, at most max_ids of them;
// SUBOBJ_ID_NONE after the last while there is room (-3 for an object
// without equipment).
int IObjInspectImpl::find_equipment(unsigned short* const ids, unsigned int max_ids, unsigned int types) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	unsigned int count = 0;
	CEquipTraverser traverser(types);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip && count < max_ids;
		equip = eqobj->equipManager.Traverse(traverser))
	{
		ids[count++] = equip->GetID();
	}
	if (count < max_ids)
	{
		ids[count] = SUBOBJ_ID_NONE;
	}
	return 0;
}

int IObjInspectImpl::get_equipment_status(EquipStatus& status, const unsigned short& id) const
{
	const CEquip* equip;
	const int result = find_equipment(equip, id);
	if (result == 0)
	{
		equip->GetStatus(status);
	}
	return result;
}

// Where the gun has to aim to hit its target (-1 when it cannot be had, -3
// for equipment that is not a gun).
int IObjInspectImpl::get_tgt_lead_fire_pos(const unsigned short& gun, Vector& position) const
{
	const CEquip* equip;
	const int result = find_equipment(equip, gun);
	if (result != 0)
	{
		return result;
	}
	if (equip->GetType() != CEquip::GUN_TYPE)
	{
		return -3;
	}
	return static_cast<const CEGun*>(equip)->ComputeTgtLeadPosition(position) ? 0 : -1;
}

// Whether the gun points at its target within the tolerance.
int IObjInspectImpl::is_pointing_at(bool& pointing, const unsigned short& gun, float tolerance) const
{
	const CEquip* equip;
	const int result = find_equipment(equip, gun);
	if (result != 0)
	{
		return result;
	}
	if (equip->GetType() != CEquip::GUN_TYPE)
	{
		return -3;
	}
	pointing = static_cast<const CEGun*>(equip)->CanSeeTargetObject(tolerance);
	return 0;
}

// Whether the gun can turn to the point.
int IObjInspectImpl::can_point_at(bool& can, const unsigned short& gun, const Vector& position, float tolerance) const
{
	const CEquip* equip;
	const int result = find_equipment(equip, gun);
	if (result != 0)
	{
		return result;
	}
	if (equip->GetType() != CEquip::GUN_TYPE)
	{
		return -3;
	}
	can = static_cast<const CEGun*>(equip)->CanPointAt(position, tolerance);
	return 0;
}

int IObjInspectImpl::get_subtarget(unsigned short& sub_obj) const
{
	switch (cobj->objectClass)
	{
	case CObject::CGUIDED_OBJECT:
		sub_obj = static_cast<CGuided*>(cobj)->get_sub_target();
		return 0;
	case CObject::CSHIP_OBJECT:
		sub_obj = static_cast<CShip*>(cobj)->get_sub_target();
		return 0;
	default:
		return -3;
	}
}

// The centre of mass of the ship's sub-target (-3 for an object that is not
// a ship, -1 for no sub-target, -5 without a target).
int IObjInspectImpl::get_subtarget_center_of_mass(Vector& center) const
{
	CShip* ship = CShip::cast(cobj);
	unsigned short sub_obj;
	if (!ship || get_subtarget(sub_obj) != 0)
	{
		return -3;
	}
	if (sub_obj == SUBOBJ_ID_NONE)
	{
		return -1;
	}

	IObjRW* target = ship->get_target();
	return target ? target->get_sub_obj_center_of_mass(sub_obj, center) : -5;
}

int IObjInspectImpl::get_formation_offset(Vector& offset) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		offset = ship->formationOffset;
		return 0;
	}
	return -3;
}

int IObjInspectImpl::get_formation_leader(IObjRW*& leader) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		leader = const_cast<IObjRW*>(static_cast<const IObjRW*>(ship->formationLeader.watched));
		return 0;
	}
	return -3;
}

int IObjInspectImpl::get_hold_left(float& volume) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		volume = ship->get_cargo_hold_remaining();
		return 0;
	}
	return -3;
}

Vector IObjInspectImpl::get_center_of_mass() const
{
	return cobj->get_center_of_mass();
}

// -2 for a sub-object the object does not have.
int IObjInspectImpl::get_sub_obj_center_of_mass(unsigned short sub_obj, Vector& center) const
{
	if (CEqObj* eqobj = CEqObj::cast(cobj))
	{
		return eqobj->get_sub_obj_center_of_mass(sub_obj, center) ? 0 : -2;
	}
	return -3;
}

bool IObjInspectImpl::is_targetable() const
{
	CSimple* simple = CSimple::cast(cobj);
	return simple ? simple->is_targetable() : false;
}

// The scanner's list of the objects of the types around (-2 without a
// scanner); the scan is refreshed, from scratch unless 'all' asks for the
// cached one. (-3 for an object without equipment; the shipped code did not
// check.)
int IObjInspectImpl::get_scanlist(const ScanList*& list, unsigned int types, bool all) const
{
	list = nullptr;

	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}
	CEScanner* scanner = static_cast<CEScanner*>(const_cast<CEquip*>(eqobj->equipManager.FindFirst(CEquip::SCANNER_TYPE)));
	if (!scanner)
	{
		return -2;
	}

	if (!all)
	{
		scanner->clear_cache();
	}
	scanner->scan_for_types(types);
	list = &scanner->scanList;
	return 0;
}

// One figure of a piece of equipment, by its class and the value type (-3 for
// a figure the class does not have). Guns: 0 the power per shot, 1 the hull
// damage per shot, 2 the refire delay, 3 the ammunition, 5 the range, 6 the
// kind of munition (3 cruise disruptor, 2 torpedo, 1 seeking, 0 dumb), 8 the
// muzzle velocity, 9 auto turret, 10 seeking, 11 the target's id. Thrusters:
// 0 the power draw. Engines: 0 the power draw at the throttle in 'time' (-4
// outside -1 - 1). Power plants: 0 the charge rate, 4 the capacity. Scanners:
// 5 the radar range, 7 the cargo scan range. Tractors: 5 the range.
int IObjInspectImpl::get_equipment_val(EquipmentVal& value, const unsigned short& id, EquipmentValType type, float time) const
{
	const CEquip* equip;
	int result = find_equipment(equip, id);
	if (result != 0)
	{
		return result;
	}

	result = -3;
	const int kind = static_cast<int>(type);
	switch (equip->GetType())
	{
	case CEquip::GUN_TYPE:
	{
		const CEGun* gun = static_cast<const CEGun*>(equip);
		result = 0;
		switch (kind)
		{
		case 0:
			value.f = gun->GetPowerDrawPerFire();
			break;
		case 1:
			value.f = gun->GetProjectilesPerFire() * gun->MunitionArch()->hullDamage;
			break;
		case 2:
			value.f = gun->GunArch()->refireDelay;
			break;
		case 3:
			value.i = gun->GetAmmoCount();
			break;
		case 5:
			value.f = gun->GetMunitionRange();
			break;
		case 6:
			if (gun->MunitionArch()->cruiseDisruptor == true)
			{
				value.i = 3;
			}
			else if (gun->MunitionArch()->hpType == HP_TORPEDO)
			{
				value.i = 2;
			}
			else
			{
				value.i = gun->MunitionArch()->seeker != Archetype::Munition::SeekerType::None;
			}
			break;
		case 8:
			value.f = gun->GunArch()->muzzleVelocity;
			break;
		case 9:
			value.b = gun->GunArch()->autoTurret;
			break;
		case 10:
			value.b = gun->MunitionArch()->seeker != Archetype::Munition::SeekerType::None;
			break;
		case 11:
		{
			CSimple* target;
			unsigned short sub_obj;
			gun->GetTarget(target, sub_obj);
			value.u = target ? target->get_id() : 0;
			break;
		}
		default:
			result = -3;
			break;
		}
		break;
	}

	case CEquip::THRUSTER_TYPE:
		if (kind == 0)
		{
			value.f = static_cast<const CEThruster*>(equip)->GetPowerDraw();
			result = 0;
		}
		break;

	case CEquip::ENGINE_TYPE:
		if (kind == 0)
		{
			const float throttle = (std::max)(-1.0f, (std::min)(1.0f, time));
			if (throttle != time)
			{
				return -4;
			}
			value.f = static_cast<const CEEngine*>(equip)->GetPowerDraw(throttle);
			result = 0;
		}
		break;

	case CEquip::POWER_TYPE:
		if (kind == 0)
		{
			value.f = static_cast<const CEPower*>(equip)->GetChargeRate();
			result = 0;
		}
		else if (kind == 4)
		{
			value.f = static_cast<const CEPower*>(equip)->GetCapacity();
			result = 0;
		}
		break;

	case CEquip::SCANNER_TYPE:
		if (kind == 5)
		{
			value.f = static_cast<const CEScanner*>(equip)->GetRadarRange();
			result = 0;
		}
		else if (kind == 7)
		{
			value.f = static_cast<const CEScanner*>(equip)->ScannerArch()->cargoScanRange;
			result = 0;
		}
		break;

	case CEquip::TRACTOR_TYPE:
		if (kind == 5)
		{
			value.f = static_cast<const CETractor*>(equip)->GetRange();
			result = 0;
		}
		break;
	}
	return result;
}

// Whether one of the archetype's docks is a berth, a docking ring's bay or a
// jump gate / hole (false for an object without equipment).
bool IObjInspectImpl::has_dock_hardpoints() const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return false;
	}

	for (const Archetype::DockHardpointInfo& dock : eqobj->eqobjarch()->dockInfo)
	{
		if (dock.type == TERMINAL_BERTH || dock.type == TERMINAL_RING || dock.type == TERMINAL_JUMP)
		{
			return true;
		}
	}
	return false;
}

// A dock of the object: its type, radius and hardpoint, and the two dock
// points in front of it (hpdockpoint<letter>01 / 02, the letter is the last
// one of the dock's hpdockmount<letter>; -2 when one is missing, the
// hardpoint is taken for it). -5 for an object without equipment or a dock
// hardpoint the model does not have or that is not an hpdockmount, -4 for no
// such dock.
int IObjInspectImpl::get_dock_hardpoints(int index, TERMINAL_TYPE* type, Transform* dock, Transform* approach1,
	Transform* approach2, float* radius) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -5;
	}

	const Archetype::EqObj* arch = eqobj->eqobjarch();
	if (!arch->dock_terminal_valid(index))
	{
		return -4;
	}

	const Archetype::DockHardpointInfo& info = arch->dockInfo[index];
	if (type)
	{
		*type = static_cast<TERMINAL_TYPE>(info.type);
	}
	if (radius)
	{
		*radius = info.radius;
	}

	const char* hardpoint = info.hardpoint.get_string();
	if (get_hardpoint(hardpoint, &dock->translation, dock) != 0 || !strstr(hardpoint, "hpdockmount"))
	{
		GENERAL_WARNING("station hardpoint in file must be misnamed");
		return -5;
	}

	int result = 0;
	const char letter = hardpoint[strlen(hardpoint) - 1];
	char name[64];

	sprintf(name, "%s%c01", "hpdockpoint", letter);
	if (get_hardpoint(name, &approach1->translation, approach1) != 0)
	{
		result = -2;
		*approach1 = *dock;
	}

	sprintf(name, "%s%c02", "hpdockpoint", letter);
	if (get_hardpoint(name, &approach2->translation, approach2) != 0)
	{
		result = -2;
		*approach2 = *dock;
	}
	return result;
}

// Hands the enumerator every attached piece of equipment, then every
// collision group, while it returns true (-3 for an object without
// equipment).
int IObjInspectImpl::enumerate_subtargets(SubtargetEnumerator* enumerator) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	CEquipTraverser traverser(CEquip::ATTACHED_TYPES);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip; equip = eqobj->equipManager.Traverse(traverser))
	{
		if (!enumerator->equipment(equip->GetID(), equip->GetType()))
		{
			break;
		}
	}

	CArchGrpTraverser groups;
	for (const CArchGroup* group = eqobj->archGroupManager.Traverse(groups); group; group = eqobj->archGroupManager.Traverse(groups))
	{
		if (!enumerator->collision_group(group->group->id, group->GetCollisionGroupType()))
		{
			break;
		}
	}
	return 0;
}

// Hands the enumerator every cargo item while it returns true (-3 for an
// object without equipment).
int IObjInspectImpl::enumerate_cargo(CargoEnumerator* enumerator) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	CEquipTraverser traverser(CEquip::CARGO_TYPE);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip; equip = eqobj->equipManager.Traverse(traverser))
	{
		if (!enumerator->cargo(equip->GetID(), equip->EquipArch(), static_cast<const CECargo*>(equip)->GetCount()))
		{
			break;
		}
	}
	return 0;
}

// The cargo of the target, scanned by the object's scanner (-3 without a
// scanner, for a target without equipment or a scan that does not succeed).
int IObjInspectImpl::scan_cargo(IObjRW* scanner_target, EquipDescVector& cargo) const
{
	const CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -3;
	}

	CEScanner* scanner = static_cast<CEScanner*>(const_cast<CEquip*>(eqobj->equipManager.FindFirst(CEquip::SCANNER_TYPE)));
	CEqObj* other = CEqObj::cast(const_cast<CObject*>(scanner_target->cobject()));
	if (scanner && other && scanner->ScanCargo(other) == 2)
	{
		cargo.equip = scanner->scannedCargo;
		return 0;
	}
	return -3;
}

// For a lane ring (-4 for anything else): whether the ring's centre (its
// physical centre, else its position) lies behind the transform along the
// ring's z axis.
int IObjInspectImpl::get_lane_direction(const Transform& transform, bool* forward) const
{
	CSolar* solar = CSolar::cast(cobj);
	if (!solar || !solar->is_lane_ring())
	{
		return -4;
	}

	float radius;
	Vector center;
	if (get_physical_radius(radius, center) != 0)
	{
		center = get_position();
	}
	*forward = dot_product(center - transform.get_position(), get_orientation().get_k()) < 0.0f;
	return 0;
}

// For a lane ring (-4 for anything else): whether the transform lies in
// front of the ring.
int IObjInspectImpl::get_ring_side(const Transform& transform, bool* side) const
{
	CSolar* solar = CSolar::cast(cobj);
	if (!solar || !solar->is_lane_ring())
	{
		return -4;
	}

	const Vector axis = get_orientation().get_k();
	*side = dot_product(transform.get_position() - get_position(), axis) > 0.0f;
	return 0;
}

// The next or previous ring of a lane ring (-4 for anything else, -2 at the
// end of the lane).
int IObjInspectImpl::traverse_rings(unsigned int& ring, bool forward) const
{
	CSolar* solar = CSolar::cast(cobj);
	if (!solar || !solar->is_lane_ring())
	{
		return -4;
	}

	ring = forward ? solar->nextRing : solar->prevRing;
	return (ring & 0x3FFFFFFF) ? 0 : -2;
}

// (False for an object that is not a ship.)
int IObjInspectImpl::is_using_tradelane(bool* using_lane) const
{
	CShip* ship = CShip::cast(cobj);
	*using_lane = ship ? ship->is_using_tradelane() : false;
	return 0;
}

// Where the object enters the trade lane at the ring (with the system's
// object database). (-3 for an object that is not a CSimple; the shipped code
// did not check.)
int IObjInspectImpl::get_lane_start(const IObjInspect* lane, const IObjInspect*& start, Vector& position, Vector& direction) const
{
	const CSimple* simple = CSimple::cast(cobj);
	if (!simple)
	{
		return -3;
	}
	return ::get_lane_start(this, lane, start, position, direction, simple->objectDB);
}

// (The offset stays as it is for an object that is not a ship.)
int IObjInspectImpl::get_follow_offset(Vector& offset) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		offset = ship->get_follow_offset();
	}
	return 0;
}

// (The leader stays as it is for an object that is not a ship.)
int IObjInspectImpl::get_follow_leader(IObjRW*& leader) const
{
	if (CShip* ship = CShip::cast(cobj))
	{
		leader = ship->get_follow_leader();
	}
	return 0;
}

bool IObjInspectImpl::generate_follow_offset(const IObjInspect* leader, Transform& offset) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->generate_follow_offset(leader, offset) : false;
}

// The type of the current behaviour; without a behaviour manager the
// object's own (-1 for an object without equipment).
int IObjInspectImpl::get_behavior_id() const
{
	CEqObj* eqobj = CEqObj::cast(cobj);
	if (!eqobj)
	{
		return -1;
	}

	if (IBehaviorManager* manager = eqobj->get_behavior_interface())
	{
		return manager->behaviorID;
	}
	return eqobj->behaviorID;
}

int IObjInspectImpl::get_formation_followers(IObjRW** const followers, unsigned int max_followers) const
{
	CShip* ship = CShip::cast(cobj);
	return ship ? ship->get_formation_followers(followers, max_followers) : 0;
}

int IObjInspectImpl::get_atmosphere_range(float& range) const
{
	if (CSolar* solar = CSolar::cast(cobj))
	{
		range = solar->get_atmosphere_range();
		return 0;
	}
	return -3;
}
