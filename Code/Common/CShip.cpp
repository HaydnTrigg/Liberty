#include <math.h>
#include <stdlib.h>

#include <algorithm>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/AnimTypes.h>
#include <EngBase/IAnim.h>

#include "AIOps.h"
#include "AnimDB.h"
#include "Archetype.h"
#include "Ai/BehaviorEvents.h"
#include "CECargo.h"
#include "CEEngine.h"
#include "CEGun.h"
#include "CEScanner.h"
#include "CEThruster.h"
#include "CETractor.h"
#include "CEquipTraverser.h"
#include "CShip.h"
#include "CSolar.h"
#include "Common.h"
#include "FastInvSqrt.h"
#include "FmtStr.h"
#include "IAction.h"
#include "IBehaviorManager.h"
#include "IObjDB.h"
#include "IObjRW.h"
#include "ISpatialPartition.h"
#include "LaneAction.h"
#include "LaunchActionVars.h"
#include "PhySysIVP.h"
#include "Reputation.h"
#include "ScanList.h"
#include "Universe.h"
#include "ObjectType.h"

/*
 * CShip.cpp
 *
 * The ship: its controllers, throttle and drag, targeting, trade lanes, the
 * cargo bay, the cargo room, the motion estimates the AI plans with, the
 * formations, and the two actions that bring a ship into space (JumpIn out
 * of a jump hole or gate, Launch from a base or a docking ring).
 */

namespace
{
	// The longest time the motion estimates look ahead.
	const float MAX_MOTION_TIME = 1000.0f;

	// The speed a ship comes out of a jump hole or gate with (m/s).
	const float JUMP_IN_SPEED = 1500.0f;

	// The object types of solars a launch starts from: a docking ring is
	// left by hand, a station or capital ship through the AI's launch directive.
	const unsigned int LAUNCH_DIRECTIVE_TYPES = OBJ_STATION | OBJ_CAPITAL;

	// The object types of what next_target skips, and of the ships whose
	// targeting a ship keeps track of.
	const unsigned int UNTARGETABLE_TYPE = OBJ_ASTEROID;
	const unsigned int TARGETING_SHIP_TYPES = OBJ_FIGHTER | OBJ_FREIGHTER;

	// The object types the atmosphere search looks at, and how far.
	const unsigned int ATMOSPHERE_OBJECT_TYPES = OBJ_SOLARS;
	const float ATMOSPHERE_SEARCH_RADIUS = 14000.0f;

	// The control exclusions of a launching ship: everything (a docking
	// ring) or the steering (bits 1 and 2: a launch directive).
	const unsigned int LAUNCH_EXCLUSION_RING = 7;
	const unsigned int LAUNCH_EXCLUSION_DIRECTIVE = 6;

	// The behaviour that carries out a launch directive.
	const int LAUNCH_BEHAVIOR = 8;

	// The trade lane event (TradelaneEvent): request_exit_tradelane tells the
	// followers that their leader leaves its lane.
	const int TRADELANE_EVENT = 4;

	// The formation's speed without followers.
	const float NO_FORMATION_SPEED = 1.0e8f;

	CShip* ship_of(IObjRW* object)
	{
		return CShip::cast(const_cast<CObject*>(object->cobject()));
	}

	CObject* cobject_of(IObjRW* object)
	{
		return const_cast<CObject*>(object->cobject());
	}

	// The ship's scanner, null without one.
	const CEScanner* scanner_of(const CEquipManager& equipment)
	{
		return static_cast<const CEScanner*>(equipment.FindFirst(CEquip::SCANNER_TYPE));
	}
}

// The launch from a docking ring: out of the tube at launch_speed (m/s),
// starting launch_offset behind the launch point and launch_decel faster,
// slowing down for launch_decel_time, then coasting for launch_coast_time.
namespace LaunchActionVars
{
	const float launch_speed = 80.0f;
	const float launch_decel_time = 2.5f;
	const float launch_coast_time = 0.5f;
	const float launch_decel = 150.0f;
	const float launch_offset = 150.0f;
}

// A ship coming out of a jump hole or gate (CShip::jump_in). As a controller
// of the ship it pulls the ship along the destination's z axis onto the
// destination, the distance shrinking with the square of the time left; then
// the system's database hears the ship has arrived.
struct JumpIn : public IAction, public PhySys::Controller
{
	JumpIn(IObjRW* object, const Vector& position, const Matrix& orientation, float jump_duration) : ship(object), done(false)
	{
		CShip* const cship = ship_of(ship.get());
		destination.translation = position;
		static_cast<Matrix&>(destination) = orientation;
		distance = jump_duration * 2000.0f;
		duration = jump_duration;
		time = 0.0f;
		speed = JUMP_IN_SPEED;
		unknown60 = 10.0f;
		cship->enable_collisions_r(false);
		cship->set_throttle(0.0f);
		cship->beam_object(position, orientation, false);
		PhySys::Controller::Register(this, cship);
	}

	virtual ~JumpIn()
	{
		if (ship.get() != nullptr)
		{
			CObject* const object = cobject_of(ship.get());
			if (object != nullptr)
			{
				object->enable_collisions_r(true);
			}
		}
		PhySys::Controller::UnRegister(this);
	}

	virtual const char* get_id() const
	{
		return "JumpIn";
	}

	// The physics is kept awake until it is done.
	virtual bool update(float)
	{
		if (!done)
		{
			wakeup();
		}
		return !done;
	}

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

public:
	Watcher<IObjRW> ship;
	float time;							// since the start
	float duration;
	float distance;						// from the destination at the start (2000 m/s for the duration)
	Transform destination;
	float speed;
	float unknown60;
	bool done;
};

// Gone with its ship; at the destination the ship stops there.
void JumpIn::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if (ship.get() == nullptr)
	{
		done = true;
		return;
	}

	CShip* const cship = ship_of(ship.get());
	time += event->delta_time;
	if (time >= duration)
	{
		done = true;
		cship->beam_object(destination.translation, destination, false);
		cship->set_throttle(0.0f);
		const IObjDB* const database = cship->get_object_database();
		if (database != nullptr)
		{
			const Universe::ISystem* const system = database->get_system();
			if (system != nullptr)
			{
				ship.get()->send_message(system->get_id());
			}
		}
	}
	else
	{
		float left = (duration - time) / duration;
		left *= left;
		if (left > 1.0f)
		{
			left = 1.0f;
		}
		else if (left < 0.0f)
		{
			left = 0.0f;
		}
		left *= distance;
		cship->beam_object(destination.get_k() * left + destination.translation, destination, false);
	}
}

// A ship launching (CShip::launch). From a docking ring the ship is beamed
// out of the launch point backwards and slows down to the coast speed; from
// a base or a jump gate the AI's launch directive flies it out and calls
// back when it is done.
struct Launch : public IAction, private PhySys::Controller, private pub::AI::DirectiveCallback
{
	Launch(IObjRW* object, CEqObj* from, int index);

	virtual ~Launch()
	{
		if (ship.get() != nullptr)
		{
			IBehaviorManager* const behavior = GetBehaviorManager(ship.get());
			if (behavior != nullptr)
			{
				behavior->remove_directive_callback(this);
			}
		}
	}

	void start();
	virtual void directive_event(unsigned int, unsigned int);

	virtual const char* get_id() const
	{
		return "Launch";
	}

	virtual bool update(float delta);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

public:
	Watcher<IObjRW> ship;
	CEqObj* base;						// what it launches from
	unsigned int baseType;				// its object type
	int dock;							// the docking point (1 for a docking ring)
	float time;							// since the start (docking ring)
	Vector position;					// the launch point (launch_pos)
	Vector direction;					// the launch direction (the launch point's z axis)
	bool instant;						// no docking camera: the ship is put out at once
	bool done;
	Matrix orientation;
	float coastSpeed;
};

Launch::Launch(IObjRW* object, CEqObj* from, int index) : ship(object), base(from), baseType(0), dock(index), time(0.0f),
	position(0.0f, 0.0f, 0.0f), direction(0.0f, 0.0f, 0.0f), instant(false), done(false), coastSpeed(0.0f)
{
	orientation.set_identity();
	baseType = base->get_type();
	if ((baseType & OBJ_DOCKING_RING) != 0)
	{
		dock = 1;
	}
}

// Called by CShip::launch after the action is added.
void Launch::start()
{
	CObject* const object = cobject_of(ship.get());
	if ((baseType & OBJ_DOCKING_RING) != 0)
	{
		object->enable_collisions_r(false);
		CEqObj::cast(object)->set_control_exclusion(LAUNCH_EXCLUSION_RING);
		ship.get()->set_throttle(0.0f);
		base->launch_pos(position, orientation, dock);
		position += -orientation.get_k() * LaunchActionVars::launch_offset;
		Vector mount;
		HardpointPosition(object->get_index(), "hpmount", &mount, nullptr);
		position += object->get_position() - mount;
		direction = orientation.get_k();
		coastSpeed = LaunchActionVars::launch_speed * LaunchActionVars::launch_coast_time;
		PhySys::Controller::Register(this, object);
		instant = !base->eqobjarch()->dockingCamera;
	}
	else if ((baseType & LAUNCH_DIRECTIVE_TYPES) != 0)
	{
		pub::AI::DirectiveLaunchOp op;
		op.target = base->get_id();
		op.index = dock;
		op.terminal = 1;
		IBehaviorManager* const behavior = GetBehaviorManager(ship.get());
		if (behavior != nullptr)
		{
			behavior->set_directive_callback(this);
			CEqObj::cast(object)->set_control_exclusion(LAUNCH_EXCLUSION_DIRECTIVE);
			IDirectiveInfo info;
			info.kind = 1;
			info.fireWeapons = op.fireWeapons;
			info.behavior = LAUNCH_BEHAVIOR;
			behavior->set_current_directive(info, &op);
		}
	}
}

// The launch directive is done: the ship undocks from the base.
void Launch::directive_event(unsigned int, unsigned int)
{
	if (ship.get() != nullptr)
	{
		CEqObj::cast(cobject_of(ship.get()))->set_control_exclusion(0);
		ship.get()->instant_dock(base->get_id());
		done = true;
	}
}

// From a docking ring: once it has slowed down and coasted, the ship gets
// the launch speed and full throttle; in multiplayer a player comes out a
// little turned.
bool Launch::update(float)
{
	if (ship.get() == nullptr)
	{
		done = true;
	}
	else if ((baseType & OBJ_DOCKING_RING) != 0)
	{
		if (!instant)
		{
			done = LaunchActionVars::launch_decel_time + LaunchActionVars::launch_coast_time <= time;
			if (done)
			{
				ship.get()->set_throttle(1.0f);
				CObject* const object = cobject_of(ship.get());
				PhySys::AddToVelocity(object, object->get_orientation().get_k() * -LaunchActionVars::launch_speed);
			}
		}
		if (done)
		{
			CObject* const object = cobject_of(ship.get());
			if (!SinglePlayer() && ship.get()->is_player())
			{
				Matrix turned = ship.get()->get_orientation();
				turned.y_rotate_right(rand() / 32768.0f * (PI / 4.0) - PI / 8.0);
				turned.x_rotate_right(rand() / 32768.0f * (PI / 4.0) - PI / 8.0);
				object->beam_object(ship.get()->get_center_of_mass(), turned, false);
			}
			object->enable_collisions_r(true);
			CEqObj::cast(object)->set_control_exclusion(0);
			ship.get()->instant_dock(base->get_id());
			ship.get()->set_throttle(1.0f);
			IBehaviorManager* const behavior = GetBehaviorManager(ship.get());
			if (behavior != nullptr)
			{
				behavior->update_current_behavior_throttle(1.0f);
			}
		}
		else
		{
			wakeup();
		}
	}
	return !done;
}

// Docking ring: out of the launch point backwards, slowing down to the coast
// speed.
void Launch::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if ((baseType & OBJ_DOCKING_RING) != 0)
	{
		time += event->delta_time;
	}
	if (ship.get() == nullptr)
	{
		return;
	}
	CObject* const object = cobject_of(ship.get());
	if (instant)
	{
		object->beam_object(position, orientation, false);
		done = true;
		return;
	}
	float speed;
	if (time < LaunchActionVars::launch_decel_time)
	{
		const float left = LaunchActionVars::launch_decel_time - time;
		const float fraction = left / LaunchActionVars::launch_decel_time;
		speed = LaunchActionVars::launch_decel * fraction * fraction + LaunchActionVars::launch_speed * left + coastSpeed;
	}
	else
	{
		speed = (LaunchActionVars::launch_coast_time + LaunchActionVars::launch_decel_time - time) /
			LaunchActionVars::launch_coast_time * coastSpeed;
	}
	object->beam_object(position + direction * speed, orientation, false);
}

const float CShip::JETTISON_CLEARANCE_TIME = 4.0f;

CShip::CShip() : CEqObj(CSHIP_OBJECT), groupID(0), formationSpeed(0), launchClear(false), atmosphereSolar(nullptr), groupName(0),
	subTarget(SUBOBJ_ID_NONE), throttle(0.0f), thrustPower(0.0f), maxThrustPower(0.0f), bayOpenCount(0),
	bayState(BAY_CLOSED), tradelaneSpeed(0.0f), usingTradelane(false), player(false), angularDragFactor(1.0f),
	gunStatsDirty(true)
{
	formationOffset.zero();
	followOffset.zero();
	steering.SetOwner(this);
	nudgeEngine.SetOwner(this);
	strafeEngine.SetOwner(this);
	formationFollowers.reserve(16);
	followers.reserve(16);
	targetedBy.reserve(16);
}

CShip::~CShip()
{
	actions.free();
	flush_animations();
}

// The engine, the thrusters and the tractor beam are the ship's; the rest
// CEqObj's.
CEquip* CShip::alloc_equip(unsigned short id, Archetype::Equipment* arch, bool temporary)
{
	switch (arch->get_class_type())
	{
	case Archetype::ENGINE:
		return new CEEngine(this, id, static_cast<const Archetype::Engine*>(arch), temporary);
	case Archetype::THRUSTER:
		return new CEThruster(this, id, static_cast<const Archetype::Thruster*>(arch), temporary);
	case Archetype::TRACTOR:
		return new CETractor(this, id, static_cast<const Archetype::Tractor*>(arch), temporary);
	default:
		return CEqObj::alloc_equip(id, arch, temporary);
	}
}

// CEqObj's, the three engines', then the ship as a physics controller.
void CShip::disable_controllers()
{
	CEqObj::disable_controllers();
	steering.DisableController();
	nudgeEngine.DisableController();
	strafeEngine.DisableController();
	PhySys::Controller::UnRegister(this);
}

void CShip::enable_controllers()
{
	CEqObj::enable_controllers();
	steering.EnableController();
	nudgeEngine.EnableController();
	strafeEngine.EnableController();
	PhySys::Controller::Register(this, this);
}

// The bay animation is released.
void CShip::flush_animations()
{
	AnimDB::Rem(bayAnimation.handle);
	if (bayAnimation.handle != -1)
	{
		DALib::Anim->script_stop(bayAnimation.handle);
		DALib::Anim->release_script_inst(bayAnimation.handle);
		bayAnimation.handle = -1;
	}
	CEqObj::flush_animations();
}

// The actions, the zones, CEqObj's update; the damping from the drag; the
// bay animation's state; the atmosphere the ship is in; a target that cannot
// be targeted any more is let go.
int CShip::update(float delta, unsigned int flags)
{
	if ((flags & CObject::NO_ACTIONS) == 0)
	{
		actions.update(delta);
	}
	update_zones(delta, flags);
	CEqObj::update(delta, flags);
	if ((flags & CObject::NO_DYNAMICS) == 0)
	{
		PhySys::Wakeup(this);
		const float linear = get_linear_drag() / get_mass();
		const Vector angular = get_angular_drag();
		const Vector inertia = PhySys::GetMomentOfInertia(this);
		const Vector damping(angular.x / inertia.x, angular.y / inertia.y, angular.z / inertia.z);
		PhySys::SetDamping(this, linear, damping);
	}

	if (bayState == BAY_OPENING)
	{
		const float duration = DALib::Anim->get_duration(bayAnimation.handle);
		if (DALib::Anim->get_current_time(bayAnimation.handle) >= duration)
		{
			bayState = BAY_OPEN;
		}
	}
	else if (bayState == BAY_CLOSING)
	{
		if (DALib::Anim->get_current_time(bayAnimation.handle) <= 0.0f)
		{
			bayState = BAY_CLOSED;
		}
	}

	atmosphereSolar = nullptr;
	if (objectDB != nullptr && PhySys::GetCollisionState(this))
	{
		ISpatialPartition* const spatial = objectDB->get_spatial(ATMOSPHERE_OBJECT_TYPES);
		if (spatial != nullptr)
		{
			ISpatialPartition::Result<0x800> found;
			if (spatial->query(ISpatialPartition::Sphere(get_position(), ATMOSPHERE_SEARCH_RADIUS), found) > 0)
			{
				for (unsigned int i = 0; i < found.count; i++)
				{
					CSolar* const solar = CSolar::cast(cobject_of(found[i]));
					if (solar != nullptr && solar->get_atmosphere_immersion(get_position()) > 0.0f)
					{
						atmosphereSolar = solar;
						break;
					}
				}
			}
		}
	}

	if (target.get() != nullptr && !target.get()->is_targetable())
	{
		set_target(nullptr);
		subTarget = SUBOBJ_ID_NONE;
	}
	return 0;
}

// The sub-target must still be a part of the target.
void CShip::VerifyTarget()
{
	if (target.get() == nullptr)
	{
		subTarget = SUBOBJ_ID_NONE;
	}
	else if (subTarget != SUBOBJ_ID_NONE && !IsDescendant(target.get()->get_index(), get_renderable_subtarget()))
	{
		subTarget = SUBOBJ_ID_NONE;
	}
}

// Where to aim at the target with the guns (its position when they cannot
// lead it); false out of range.
bool CShip::get_tgt_lead_fire_pos(const IObjInspect* target_object, Vector& position) const
{
	if (target_object == nullptr)
	{
		return false;
	}
	bool led = false;
	const ShipGunStats& stats = get_gun_stats();
	float range_sq = 0.0f;
	if (stats.guns > 0)
	{
		const Vector target_velocity = target_object->get_velocity();
		Vector target_position;
		if (target_object->get_sub_obj_center_of_mass(subTarget, target_position))
		{
			target_position = target_object->get_center_of_mass();
		}
		const Vector relative_position = target_position - get_position();
		const Vector relative_velocity = target_velocity - get_velocity();
		float time = 0.0f;
		if (CEGun::ComputeTimeToTgt(relative_position, relative_velocity, stats.gunMean, time))
		{
			position = target_position + relative_velocity * time;
			led = true;
		}
		range_sq = stats.gunRange * stats.gunRange;
	}
	else if (stats.missiles > 0)
	{
		range_sq = stats.missileRange * stats.missileRange;
	}
	if (!led)
	{
		position = target_object->get_position();
	}
	return (position - get_position()).magnitude_squared() < range_sq;
}

bool CShip::get_tgt_lead_fire_pos(Vector& position) const
{
	return get_tgt_lead_fire_pos(target.get(), position);
}

// The guns' range, else the missiles'.
bool CShip::get_farthest_active_gun_range(float& range) const
{
	const ShipGunStats& stats = get_gun_stats();
	if (stats.guns != 0)
	{
		range = stats.gunRange;
		return true;
	}
	if (stats.missiles != 0)
	{
		range = stats.missileRange;
		return true;
	}
	range = 0.0f;
	return false;
}

// Recomputed when dirty: the functioning guns (a player's all, an NPC's
// all but its auto turrets) counted as guns or, by their munition, as
// missile launchers; gunMean is the guns' mean muzzle velocity.
const ShipGunStats& CShip::get_gun_stats() const
{
	if (!gunStatsDirty)
	{
		return gunStats;
	}
	CShip* const self = const_cast<CShip*>(this);
	self->gunStatsDirty = false;
	self->gunStats.clear();

	CEquipTraverser traverser(CEquip::GUN_TYPE);
	while (const CEGun* const gun = static_cast<const CEGun*>(equipManager.Traverse(traverser)))
	{
		if (!gun->IsFunctioning() || (!player && gun->GunArch()->autoTurret))
		{
			continue;
		}
		const float range = gun->GetMunitionRange();
		if (gun->MunitionArch()->is_guided())
		{
			self->gunStats.missiles++;
			if (range > gunStats.missileRange)
			{
				self->gunStats.missileRange = range;
			}
		}
		else
		{
			self->gunStats.guns++;
			if (range > gunStats.gunRange)
			{
				self->gunStats.gunRange = range;
			}
			self->gunStats.gunMean += gun->GunArch()->muzzleVelocity;
		}
	}
	if (gunStats.guns != 0)
	{
		self->gunStats.gunMean /= gunStats.guns;
	}
	else
	{
		self->gunStats.gunMean = 0.0f;
	}
	return gunStats;
}

bool CShip::any_thrusters_on() const
{
	CEquipTraverser traverser(CEquip::THRUSTER_TYPE);
	while (const CEquip* const equip = equipManager.Traverse(traverser))
	{
		if (equip->IsActive())
		{
			return true;
		}
	}
	return false;
}

// An engine that is off is switched on.
void CShip::set_throttle(float new_throttle)
{
	throttle = new_throttle;

	CEquipTraverser traverser{ CEquip::ENGINE_TYPE };
	while (CEEngine* engine = CEEngine::cast(equipManager.Traverse(traverser)))
	{
		if (!engine->IsActive())
		{
			engine->Activate(true);
		}
	}
}

// The archetype's name.
unsigned int CShip::get_name() const
{
	return archetype->idsName;
}

Vector CShip::get_nudge_vec() const
{
	return nudgeEngine.GetNudgeVec();
}

void CShip::set_nudge_vec(const Vector& nudge)
{
	nudgeEngine.SetNudgeVec(nudge);
}

StrafeDir CShip::get_strafe_dir() const
{
	return strafeEngine.GetStrafe();
}

void CShip::set_strafe_dir(StrafeDir direction)
{
	strafeEngine.SetStrafe(direction);
}

bool CShip::is_cruise_active() const
{
	const CEEngine* const engine = CEEngine::cast(equipManager.FindFirst(CEquip::ENGINE_TYPE));
	return engine != nullptr && engine->IsCruiseEngaged();
}

bool CShip::is_using_tradelane() const
{
	return usingTradelane;
}

void CShip::use_tradelane(bool on)
{
	usingTradelane = on;
}

void CShip::set_tradelane_speed(float speed)
{
	tradelaneSpeed = speed;
}

// 0 off a trade lane.
float CShip::get_tradelane_speed()
{
	return usingTradelane ? tradelaneSpeed : 0.0f;
}

// The lane action is finished as stopped.
void CShip::stop_tradelane()
{
	LaneAction* const lane = static_cast<LaneAction*>(actions.find("LaneAction"));
	if (lane != nullptr)
	{
		usingTradelane = false;
		lane->finish(true);
	}
}

unsigned int CShip::get_tradelane_entrance_ring()
{
	LaneAction* const lane = static_cast<LaneAction*>(actions.find("LaneAction"));
	return lane != nullptr ? lane->get_entrance_ring() : 0;
}

unsigned int CShip::get_tradelane_exit_ring()
{
	LaneAction* const lane = static_cast<LaneAction*>(actions.find("LaneAction"));
	return lane != nullptr ? lane->get_exit_ring() : 0;
}

// The lane is left; the AI of each follower is told (with a warning in the
// log).
void CShip::request_exit_tradelane()
{
	LaneAction* const lane = static_cast<LaneAction*>(actions.find("LaneAction"));
	if (lane == nullptr)
	{
		return;
	}
	lane->request_exit();
	for (Watcher<IObjRW>& follower : followers)
	{
		if (follower.get() == nullptr)
		{
			continue;
		}
		IBehaviorManager* const behavior = GetBehaviorManager(follower.get());
		if (behavior != nullptr)
		{
			TradelaneEvent lane_event;
			lane_event.instant = false;
			lane_event.position = 0.0f;
			lane_event.unknown08 = 0;
			lane_event.ship = id;
			lane_event.target = 0;
			lane_event.nextRing = 0;
			lane_event.exitLane = true;
			lane_event.enter = false;
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "request_exit_tradelane");
			BehaviorEvent event;
			event.type = TRADELANE_EVENT;
			event.data = &lane_event;
			behavior->receive(event);
		}
	}
}

// A LaneAction carries the ship from ring to ring.
int CShip::go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, IObjRW* self, bool instant, float position)
{
	usingTradelane = true;
	actions.add(new LaneAction(entrance, exit, self, instant, position));
	return 0;
}

bool CShip::is_launching() const
{
	return actions.find("Launch") != nullptr;
}

bool CShip::is_jumping() const
{
	return actions.find("JumpIn") != nullptr;
}

// The next (or previous) object of the scanner's list after the target that
// has a targetable type, cycling round.
IObjRW* CShip::next_target(bool previous)
{
	const CEScanner* const scanner = scanner_of(equipManager);
	if (scanner == nullptr)
	{
		return nullptr;
	}
	const ScanList& list = scanner->scanList;
	const int count = list.count;
	if (count < 1)
	{
		return nullptr;
	}

	int current = -1;
	if (target.get() != nullptr)
	{
		for (int i = 0; i < count; i++)
		{
			if (target.get() == list.list[i].get())
			{
				current = i;
				break;
			}
		}
	}

	int index = current;
	const int step = previous ? -1 : 1;
	for (int tries = 0; tries < count; tries++)
	{
		index += step;
		if (index < 0)
		{
			index = count - 1;
		}
		else if (index >= count)
		{
			index = 0;
		}
		if (index != current && list.list[index].get() != nullptr)
		{
			const unsigned int type = CSimple::cast(cobject_of(list.list[index].get()))->type;
			if (type != OBJ_NONE && type != UNTARGETABLE_TYPE)
			{
				return list.list[index].get();
			}
		}
	}
	return nullptr;
}

// An object whose reputation towards the ship is hostile.
bool CShip::is_enemy(IObjInspect* object)
{
	const CEqObj* const eqobj = CEqObj::cast(const_cast<CObject*>(object->cobject()));
	if (eqobj == nullptr)
	{
		return false;
	}
	float attitude;
	return Reputation::Vibe::AttitudeTowards(eqobj->get_vibe(), get_vibe(), attitude) == 0 &&
		attitude <= Reputation::HOSTILE_REPUTATION;
}

// The nearest enemy of the scanner's list that is farther than the target,
// else the nearest of all; null without a scanner.
IObjRW* CShip::next_enemy()
{
	IObjRW* best = nullptr;
	float best_distance = 1.0e9f;
	float current_distance = -1.0f;
	if (target.get() != nullptr && is_enemy(target.get()))
	{
		current_distance = (target.get()->get_position() - get_position()).magnitude();
	}

	const CEScanner* const scanner = scanner_of(equipManager);
	if (scanner == nullptr)
	{
		return nullptr;
	}
	const ScanList* const list = &scanner->scanList;
	for (int i = 0; i < list->count; i++)
	{
		IObjRW* const object = list->list[i].get();
		if (object != nullptr && is_enemy(object) && !object->is_dying())
		{
			const float distance = (object->get_position() - get_position()).magnitude();
			if (distance < best_distance && distance > current_distance)
			{
				best_distance = distance;
				best = object;
			}
		}
	}

	if (best == nullptr)
	{
		float nearest = 1.0e9f;
		for (int i = 0; i < list->count; i++)
		{
			IObjRW* const object = list->list[i].get();
			if (object != nullptr && is_enemy(object) && !object->is_dying())
			{
				const float distance = (object->get_position() - get_position()).magnitude();
				if (distance < nearest)
				{
					nearest = distance;
					best = object;
				}
			}
		}
	}
	return best;
}

// The farthest enemy of the scanner's list that is nearer than the target,
// else the farthest of all; null without a scanner.
IObjRW* CShip::previous_enemy()
{
	IObjRW* best = nullptr;
	float best_distance = -1.0f;
	float current_distance = 1.0e9f;
	if (target.get() != nullptr && is_enemy(target.get()))
	{
		current_distance = (target.get()->get_position() - get_position()).magnitude();
	}

	const CEScanner* const scanner = scanner_of(equipManager);
	if (scanner == nullptr)
	{
		return nullptr;
	}
	const ScanList* const list = &scanner->scanList;
	for (int i = 0; i < list->count; i++)
	{
		IObjRW* const object = list->list[i].get();
		if (object != nullptr && is_enemy(object) && !object->is_dying())
		{
			const float distance = (object->get_position() - get_position()).magnitude();
			if (distance > best_distance && distance < current_distance)
			{
				best_distance = distance;
				best = object;
			}
		}
	}

	if (best == nullptr)
	{
		float farthest = -1.0f;
		for (int i = 0; i < list->count; i++)
		{
			IObjRW* const object = list->list[i].get();
			if (object != nullptr && is_enemy(object) && !object->is_dying())
			{
				const float distance = (object->get_position() - get_position()).magnitude();
				if (distance > farthest)
				{
					farthest = distance;
					best = object;
				}
			}
		}
	}
	return best;
}

void CShip::set_sub_target(unsigned short sub_obj)
{
	subTarget = sub_obj;
}

unsigned short CShip::get_sub_target() const
{
	return subTarget;
}

// The engine instance of the targeted part, -1 for none.
INSTANCE_INDEX CShip::get_renderable_subtarget() const
{
	if (target.get() == nullptr || subTarget == SUBOBJ_ID_NONE)
	{
		return -1;
	}
	const CEqObj* const object = CEqObj::cast(cobject_of(target.get()));
	return object != nullptr ? object->sub_obj_id_to_inst(subTarget) : -1;
}

IObjRW* CShip::get_target() const
{
	return target.get();
}

// A ship among the old and the new target is told.
void CShip::set_target(IObjRW* new_target)
{
	if (target.get() == new_target)
	{
		return;
	}
	if (target.get() != nullptr)
	{
		CShip* const ship = ship_of(target.get());
		if (ship != nullptr)
		{
			ship->notify_set_target(this, false);
		}
	}
	if (new_target != nullptr)
	{
		CShip* const ship = ship_of(new_target);
		if (ship != nullptr)
		{
			ship->notify_set_target(this, true);
		}
	}
	target.set(new_target);
}

// The ships still there that target this one.
int CShip::get_targeted_enemy_count()
{
	int count = 0;
	for (const Watcher<CShip>& enemy : targetedBy)
	{
		if (enemy.get() != nullptr)
		{
			count++;
		}
	}
	return count;
}

// Only ships of the types 0x30000 are kept track of: a free watcher is
// reused, else one is added; when one lets go every watcher of a ship with
// its id is cleared.
void CShip::notify_set_target(CShip* ship, bool targeting)
{
	const unsigned int ship_id = ship->id;
	if ((ship->type & TARGETING_SHIP_TYPES) == 0)
	{
		return;
	}
	if (targeting)
	{
		for (Watcher<CShip>& watcher : targetedBy)
		{
			if (watcher.get() == nullptr)
			{
				watcher = ship;
				return;
			}
		}
		targetedBy.push_back(Watcher<CShip>(ship));
	}
	else
	{
		for (Watcher<CShip>& watcher : targetedBy)
		{
			if (watcher.get() != nullptr && watcher.get()->id == ship_id)
			{
				watcher = nullptr;
			}
		}
	}
}

// Its own group name, else its affiliation's.
unsigned int CShip::get_group_name() const
{
	if (groupName == 0)
	{
		unsigned int affiliation;
		if (Reputation::Vibe::GetAffiliation(get_vibe(), affiliation, false) == 0)
		{
			return Reputation::get_name(affiliation);
		}
	}
	return groupName;
}

// The base learns its system; the bay animation script; the guns that need
// no ammunition are switched on; the thrust power of the power plants.
void CShip::init(const CreateParms& parms)
{
	CEqObj::init(parms);
	groupName = parms.groupName;
	usingTradelane = parms.usingTradelane;

	Universe::IBase* const ibase = Universe::get_base(base);
	if (ibase != nullptr)
	{
		ibase->set_system(objectDB->get_system()->get_id());
	}
	enable_controllers();

	const Archetype::Ship* const arch = shiparch();
	if (*arch->bayDoorAnim.value != '\0')
	{
		bayAnimation.handle = DALib::Anim->create_script_inst(arch->get_script_index(), get_index(), arch->bayDoorAnim.value);
	}

	CEquipTraverser guns(CEquip::GUN_TYPE);
	while (CEGun* const gun = CEGun::cast(equipManager.Traverse(guns)))
	{
		if (!gun->ProjectileArch()->requiresAmmo)
		{
			gun->Activate(true);
		}
	}

	CEquipTraverser powers(CEquip::POWER_TYPE);
	while (const CEquip* const plant = equipManager.Traverse(powers))
	{
		maxThrustPower += plant->IsDestroyed() ? 0.0f : static_cast<const Archetype::Power*>(plant->EquipArch())->thrustCapacity;
	}
	thrustPower = maxThrustPower;
	steering.Activate(true);
	nudgeEngine.Activate(true);
	base = parms.base;
	init_docking_points(parms.base);
	Reputation::Vibe::SetRank(vibe, parms.rank);
	player = ownerPlayer != 0;
}

// An IVP object of the archetype's mass in a collision group of its own
// (its id in base 24), then the initial velocities.
void CShip::init_physics(const Vector& velocity, const Vector& angular_velocity)
{
	PhySys::CreateParms parms;
	_itoa(id, parms.collisionGroup, 24);
	parms.unmoveable = false;
	parms.mass = shiparch()->mass;
	parms.animTechnique = 2;
	parms.system = objectDB->get_system()->get_id();
	parms.collisionState = false;
	if (shiparch()->hasRotationInertia)
	{
		parms.hasInertia = true;
		parms.momentOfInertia = shiparch()->rotationInertia;
	}
	PhySys::BuildIVP_Real(this, parms);
	if (physical != nullptr)
	{
		PhySys::AddToVelocity(this, velocity);
		PhySys::AddToAngularVelocityOS(this, get_orientation().get_transpose() * angular_velocity);
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: CShip::init_physics(): Failed to create ivp_real for %s. Expect a crash.",
			__FILE__, __LINE__, shiparch()->archName.value);
	}
}

// The Launch action is added, then started.
void CShip::launch(IObjRW* self, CEqObj* from, int index)
{
	Launch* const action = new Launch(self, from, index);
	actions.add(action);
	action->start();
}

// The first opening runs the bay animation forward (and switches the
// shields off); the seconds until the bay is open.
float CShip::open_bay()
{
	if (bayOpenCount++ != 0)
	{
		return DALib::Anim->get_duration(bayAnimation.handle) - DALib::Anim->get_current_time(bayAnimation.handle);
	}
	float result = 0.0f;
	if (bayState == BAY_CLOSING || bayState == BAY_CLOSED)
	{
		if (bayAnimation.handle != -1)
		{
			bayState = BAY_OPENING;
			DALib::Anim->script_start(bayAnimation.handle, Animation::FORWARD);
			AnimDB::Add(bayAnimation.handle);
			const float time = DALib::Anim->get_current_time(bayAnimation.handle);
			result = DALib::Anim->get_duration(bayAnimation.handle) - time;
			if (notifier != nullptr)
			{
				bool open = true;
				notify(INotify::BAY_DOORS, &open);
			}
			CEquipTraverser traverser(CEquip::SHIELD_TYPE);
			while (CEquip* const shield = equipManager.Traverse(traverser))
			{
				shield->Activate(false);
			}
		}
		else
		{
			bayState = BAY_OPEN;
		}
	}
	return result;
}

// The last closing runs the bay animation backward (and switches the
// shields on); the seconds until the bay is closed.
float CShip::close_bay()
{
	if (--bayOpenCount != 0)
	{
		return DALib::Anim->get_current_time(bayAnimation.handle);
	}
	float result = 0.0f;
	if (bayState == BAY_OPENING || bayState == BAY_OPEN)
	{
		if (bayAnimation.handle != -1)
		{
			bayState = BAY_CLOSING;
			DALib::Anim->script_start(bayAnimation.handle, Animation::BACKWARDS);
			AnimDB::Add(bayAnimation.handle);
			result = DALib::Anim->get_current_time(bayAnimation.handle);
			if (notifier != nullptr)
			{
				bool open = false;
				notify(INotify::BAY_DOORS, &open);
			}
			CEquipTraverser traverser(CEquip::SHIELD_TYPE);
			while (CEquip* const shield = equipManager.Traverse(traverser))
			{
				shield->Activate(true);
			}
		}
		else
		{
			bayState = BAY_CLOSED;
		}
	}
	return result;
}

void CShip::jump_in(IObjRW* self, const Vector& position, const Matrix& orientation, float delay)
{
	actions.add(new JumpIn(self, position, orientation, delay));
}

// The engine on at full throttle, put there.
void CShip::airlock_in(const Vector& position, const Matrix& orientation)
{
	set_throttle(1.0f);
	beam_object(position, orientation, false);
}

// The hold less the volume of the internal equipment and cargo (a stack
// counts each unit).
float CShip::get_cargo_hold_remaining() const
{
	float used = 0.0f;
	CEquipTraverser traverser(CEquip::INTERNAL_TYPES);
	while (const CEquip* const equip = equipManager.Traverse(traverser))
	{
		if (equip->GetType() == CEquip::CARGO_TYPE)
		{
			used += static_cast<const CECargo*>(equip)->GetCount() * equip->EquipArch()->volume;
		}
		else
		{
			used += equip->EquipArch()->volume;
		}
	}
	const float hold = shiparch()->holdSize;
	return used <= hold ? hold - used : 0.0f;
}

namespace
{
	// What a limit leaves of a kind of cargo (the first stack of the
	// archetype class counts); -1: no limit.
	int capacity_remaining(const CEquipManager& equipment, int limit, Archetype::AClassType type)
	{
		if (limit == -1)
		{
			return limit;
		}
		CEquipTraverser traverser(CEquip::CARGO_TYPE);
		while (const CEquip* const equip = equipment.Traverse(traverser))
		{
			if (equip->EquipArch()->get_class_type() == type)
			{
				const int count = static_cast<const CECargo*>(equip)->GetCount();
				return count <= limit ? limit - count : 0;
			}
		}
		return limit;
	}
}

int CShip::get_repair_kit_capacity_remaining() const
{
	return capacity_remaining(equipManager, shiparch()->nanobotLimit, Archetype::REPAIR_KIT);
}

int CShip::get_shield_battery_capacity_remaining() const
{
	return capacity_remaining(equipManager, shiparch()->shieldBatteryLimit, Archetype::SHIELD_BATTERY);
}

int CShip::get_ammo_capacity_remaining(const Archetype::Equipment* equipment) const
{
	return get_ammo_capacity_remaining(equipment->get_id());
}

// MAX_PLAYER_AMMO less what the hold carries of it; -1: not ammunition.
int CShip::get_ammo_capacity_remaining(unsigned int arch_id) const
{
	const int limit = MAX_PLAYER_AMMO;
	if (arch_id == 0)
	{
		return -1;
	}
	CEquipTraverser traverser(CEquip::CARGO_TYPE);
	while (const CEquip* const equip = equipManager.Traverse(traverser))
	{
		if (equip->EquipArch()->archID.id == arch_id)
		{
			const Archetype::AClassType type = equip->EquipArch()->get_class_type();
			if (type != Archetype::MUNITION && type != Archetype::MINE && type != Archetype::COUNTER_MEASURE)
			{
				return -1;
			}
			const int count = static_cast<const CECargo*>(equip)->GetCount();
			return count <= limit ? limit - count : 0;
		}
	}
	return limit;
}

// How many units of it fit: the room in the hold, and for repair kits,
// shield batteries and ammunition their limits as well.
int CShip::get_space_for_cargo_type(const Archetype::Equipment* equipment) const
{
	int space = 0x7FFFFFFF;
	const float volume = equipment->volume;
	if (volume > 0.0f)
	{
		space = static_cast<int>(floor(get_cargo_hold_remaining() / volume));
	}
	switch (equipment->get_class_type())
	{
	case Archetype::REPAIR_KIT:
		space = (std::min)(space, get_repair_kit_capacity_remaining());
		break;
	case Archetype::SHIELD_BATTERY:
		space = (std::min)(space, get_shield_battery_capacity_remaining());
		break;
	case Archetype::MUNITION:
	case Archetype::MINE:
	case Archetype::COUNTER_MEASURE:
		space = (std::min)(space, get_ammo_capacity_remaining(equipment));
		break;
	default:
		break;
	}
	return space;
}

// The pilot's name of the reputation.
const unsigned short* CShip::get_pilot_name() const
{
	const unsigned short* name = nullptr;
	FmtStr first;
	FmtStr last;
	Reputation::Vibe::GetName(vibe, first, last, name);
	return name;
}

// The archetype's, the engine's (its cruise drag while cruising), scaled by
// the zone.
float CShip::get_linear_drag() const
{
	float drag = shiparch()->linearDrag;
	CEquipTraverser traverser{ CEquip::ENGINE_TYPE };
	while (auto engine = CEEngine::cast(equipManager.Traverse(traverser)))
	{
		if (engine->IsActive())
		{
			drag += engine->IsCruiseEngaged() ? engine->GetCruiseDrag() : engine->GetLinearDrag();
		}
	}

	if (currentDamageZone != nullptr)
	{
		drag *= currentDamageZone->get_drag_modifier();
	}

	return drag;
}

Vector CShip::get_angular_drag() const
{
	return shiparch()->angularDrag * angularDragFactor;
}

// From speed v0 to v1 at a throttle.
float CShip::get_time_to_accelerate(float throttle_value, float v0, float v1, IObject::ThrustEquipType type) const
{
	if (v0 < 0.0f)
	{
		v0 = 0.0f;
	}
	if (v1 < 0.0f)
	{
		v1 = 0.0f;
	}
	if (throttle_value > 1.0f)
	{
		throttle_value = 1.0f;
	}
	else if (throttle_value < -1.0f)
	{
		throttle_value = -1.0f;
	}
	if (v0 == 0.0f && throttle_value == 0.0f)
	{
		return 0.0f;
	}
	const float mass = get_mass();
	if (mass > 0.01)
	{
		float thrust = 0.0f;
		float drag = 0.0f;
		collect_force_components(throttle_value, type, thrust, drag);
		return get_time_to_accelerate(thrust / mass, mass, drag, v0, v1);
	}
	return 0.0f;
}

// In a time at a throttle, from speed v0.
float CShip::get_distance_travelled(float throttle_value, float v0, float time, IObject::ThrustEquipType type) const
{
	if (time < 0.0f)
	{
		return 0.0f;
	}
	if (v0 < 0.0f)
	{
		v0 = 0.0f;
	}
	if (throttle_value > 1.0f)
	{
		throttle_value = 1.0f;
	}
	else if (throttle_value < -1.0f)
	{
		throttle_value = -1.0f;
	}
	const float mass = get_mass();
	if (mass > 0.01)
	{
		float thrust = 0.0f;
		float drag = 0.0f;
		collect_force_components(throttle_value, type, thrust, drag);
		return get_distance_travelled(thrust / mass, mass, drag, v0, time);
	}
	return 0.0f;
}

// The speed that coasts the distance (the engine's drag counted or not).
float CShip::get_initial_speed_to_coast_distance(float distance, bool engine) const
{
	if (distance <= 0.0f)
	{
		return 0.0f;
	}
	const float mass = get_mass();
	if (mass > 0.01)
	{
		float thrust = 0.0f;
		float drag = 0.0f;
		collect_force_components(0.0f, engine ? IObject::ThrustEquipType_Normal : static_cast<IObject::ThrustEquipType>(0), thrust, drag);
		return get_initial_speed_to_coast_distance(distance, mass, drag);
	}
	return 0.0f;
}

// The throttle that holds a speed, at most 1.
float CShip::get_projected_throttle(float speed, IObject::ThrustEquipType type) const
{
	const float direction = speed > 0.0f ? 1.0f : -1.0f;
	float thrust = 0.0f;
	float drag = 0.0f;
	collect_force_components(direction, type, thrust, drag);
	if (drag < 0.0f || fabsf(thrust) <= 0.01f)
	{
		return 0.0f;
	}
	const float result = fabsf(speed) * drag / thrust;
	return result > 1.0f ? 1.0f : result;
}

// The top speed at a throttle.
float CShip::get_speed(float throttle_value, IObject::ThrustEquipType type) const
{
	if (throttle_value > 1.0f)
	{
		throttle_value = 1.0f;
	}
	else if (throttle_value < -1.0f)
	{
		throttle_value = -1.0f;
	}
	if (get_mass() > 0.01)
	{
		float thrust = 0.0f;
		float drag = 0.0f;
		collect_force_components(throttle_value, type, thrust, drag);
		if (drag > 0.001f)
		{
			return thrust / drag;
		}
	}
	return 0.0f;
}

// Pitch and yaw together.
float CShip::get_time_to_accelerate_angularly(float throttle_x, float throttle_y, float v0, float v1) const
{
	const Vector inertia = get_moment_of_inertia();
	float torque_x;
	float drag_x;
	collect_angular_force_components(0, throttle_x, torque_x, drag_x);
	const float accel_x = torque_x / inertia.x;
	float torque_y;
	float drag_y;
	collect_angular_force_components(1, throttle_y, torque_y, drag_y);
	const float accel_y = torque_y / inertia.y;
	const float moment = sqrt(inertia.x * inertia.x + inertia.y * inertia.y);
	return get_time_to_accelerate(sqrt(accel_x * accel_x + accel_y * accel_y), moment, drag_y, v0, v1);
}

// Roll.
float CShip::get_time_to_accelerate_angularly(float throttle_z, float v0, float v1) const
{
	const Vector inertia = get_moment_of_inertia();
	float torque;
	float drag;
	collect_angular_force_components(2, throttle_z, torque, drag);
	return get_time_to_accelerate(torque / inertia.z, inertia.z, drag, v0, v1);
}

// Pitch and yaw together.
float CShip::get_angular_distance_travelled(float throttle_x, float throttle_y, float v0, float time) const
{
	const Vector inertia = get_moment_of_inertia();
	float torque_x;
	float drag_x;
	collect_angular_force_components(0, throttle_x, torque_x, drag_x);
	const float accel_x = torque_x / inertia.x;
	float torque_y;
	float drag_y;
	collect_angular_force_components(1, throttle_y, torque_y, drag_y);
	const float accel_y = torque_y / inertia.y;
	const float accel = sqrt(accel_x * accel_x + accel_y * accel_y);
	const float moment = sqrt(inertia.x * inertia.x + inertia.y * inertia.y);
	return get_distance_travelled(accel, moment, drag_y, v0, time);
}

// Roll.
float CShip::get_angular_distance_travelled(float throttle_z, float v0, float time) const
{
	const Vector inertia = get_moment_of_inertia();
	float torque;
	float drag;
	collect_angular_force_components(2, throttle_z, torque, drag);
	return get_distance_travelled(torque / inertia.z, inertia.z, drag, v0, time);
}

// The pitch / yaw throttle that holds an angular speed.
float CShip::get_projected_axis_throttle_XY(float speed) const
{
	const Vector inertia = get_moment_of_inertia();
	float torque_x;
	float drag_x;
	collect_angular_force_components(0, 1.0f, torque_x, drag_x);
	const float accel_x = torque_x / inertia.x;
	float torque_y;
	float drag_y;
	collect_angular_force_components(1, 1.0f, torque_y, drag_y);
	const float accel_y = torque_y / inertia.y;
	const float accel = sqrt(accel_x * accel_x + accel_y * accel_y);
	if (fabsf(accel) > 0.01f)
	{
		return drag_y * speed / (inertia.y * accel);
	}
	return 0.0f;
}

// The roll throttle that holds an angular speed.
float CShip::get_projected_axis_throttle_Z(float speed) const
{
	const Vector inertia = get_moment_of_inertia();
	float torque;
	float drag;
	collect_angular_force_components(2, 1.0f, torque, drag);
	const float accel = torque / inertia.z;
	if (fabsf(accel) > 0.01f)
	{
		return drag * speed / (inertia.z * accel);
	}
	return 0.0f;
}

float CShip::get_angular_speed_XY(float throttle_x, float throttle_y) const
{
	float torque_x;
	float drag_x;
	collect_angular_force_components(0, throttle_x, torque_x, drag_x);
	const float speed_x = torque_x / drag_x;
	float torque_y;
	float drag_y;
	collect_angular_force_components(1, throttle_y, torque_y, drag_y);
	const float speed_y = torque_y / drag_y;
	return sqrt(speed_x * speed_x + speed_y * speed_y);
}

float CShip::get_angular_speed_Z(float throttle_z) const
{
	float torque;
	float drag;
	collect_angular_force_components(2, throttle_z, torque, drag);
	return torque / drag;
}

// Under the force accel * mass against a drag proportional to the speed the
// speed approaches accel * mass / drag: the time from v0 to v1, v1 kept
// below that limit.
float CShip::get_time_to_accelerate(float accel, float mass, float drag, float v0, float v1) const
{
	if (v0 * v1 < 0.0f || v0 < 0.0f || v1 < 0.0f)
	{
		return 0.0f;
	}
	accel *= mass;
	if (drag == 0.0f)
	{
		return mass / accel * (v1 - v0);
	}
	accel /= drag;
	if (accel > 0.0f)
	{
		const float limit = accel * 0.99f;
		if (v1 > limit)
		{
			v1 = limit;
		}
	}
	else if (v1 < 0.01)
	{
		v1 = 0.01f;
	}
	v0 -= accel;
	if (v0 == 0.0f)
	{
		return 0.0f;
	}
	const float ratio = (v1 - accel) / v0;
	if (ratio > 0.0f)
	{
		return -(log(ratio) * mass / drag);
	}
	return 0.0f;
}

// The distance in a time from v0 (the time at most MAX_MOTION_TIME).
float CShip::get_distance_travelled(float accel, float mass, float drag, float v0, float time) const
{
	if (time < 0.0f || drag < 0.01f)
	{
		return 0.0f;
	}
	if (v0 < 0.0f)
	{
		v0 = 0.0f;
	}
	if (time > MAX_MOTION_TIME)
	{
		time = MAX_MOTION_TIME;
	}
	const float terminal = mass * accel / drag;
	return (1.0 - exp(-1.0f / mass * drag * time)) * ((v0 - terminal) * mass) / drag + terminal * time;
}

float CShip::get_initial_speed_to_coast_distance(float distance, float mass, float drag) const
{
	if (distance <= 0.0f || drag < 0.01f || mass < 0.0f)
	{
		return 0.0f;
	}
	return distance / mass * drag;
}

// The thrust at a throttle and the drag of the equipment of a kind of
// thrust, the archetype's linear drag added, and the zone's share of that.
void CShip::collect_force_components(float throttle_value, IObject::ThrustEquipType type, float& thrust, float& drag) const
{
	thrust = 0.0f;
	drag = 0.0f;

	// Every engine adds its thrust and drag (as shipped with one engine,
	// whether it is on or not). The cruise thrust (the ship's drag times the
	// cruising speed), the nudge and the thrusters are the ship's: added
	// once.
	bool hasEngine = false;
	CEquipTraverser traverser{ CEquip::ENGINE_TYPE };
	while (const CEEngine* const engine = CEEngine::cast(equipManager.Traverse(traverser)))
	{
		switch (type)
		{
		case IObject::ThrustEquipType_Normal:
		case IObject::ThrustEquipType_Thruster:
			thrust += engine->GetThrust(throttle_value);
			drag += engine->GetLinearDrag();
			break;
		case IObject::ThrustEquipType_Cruise:
			if (!hasEngine)
			{
				thrust += engine->GetCruiseThrust(throttle_value);
			}
			drag += engine->GetCruiseDrag();
			break;
		case IObject::ThrustEquipType_Nudge:
			drag += engine->GetLinearDrag();
			break;
		default:
			break;
		}
		hasEngine = true;
	}

	if (type == IObject::ThrustEquipType_Thruster)
	{
		traverser = { CEquip::THRUSTER_TYPE };
		while (const CEThruster* const thruster = CEThruster::cast(equipManager.Traverse(traverser)))
		{
			thrust += thruster->GetThrust();
		}
	}
	else if (type == IObject::ThrustEquipType_Nudge)
	{
		thrust += throttle_value * shiparch()->nudgeForce;
	}

	drag += shiparch()->linearDrag;
	const float total = drag;
	if (currentDamageZone != nullptr)
	{
		drag += currentDamageZone->get_drag_modifier() * zoneDamageScale * total;
	}
}

// The steering torque about an axis and the angular drag about it.
void CShip::collect_angular_force_components(unsigned int axis, float throttle_value, float& torque, float& drag) const
{
	torque = steering.GetAxisSteeringTorque(axis, throttle_value);
	const Vector angular = get_angular_drag();
	if (axis == 0)
	{
		drag = angular.x;
	}
	else if (axis == 1)
	{
		drag = angular.y;
	}
	else if (axis == 2)
	{
		drag = angular.z;
	}
}

// The slowest follower's full-throttle speed, kept in formationSpeed (which
// nothing reads).
void CShip::recalculate_formation_speed()
{
	float speed = NO_FORMATION_SPEED;
	for (Watcher<IObjRW>& follower : formationFollowers)
	{
		if (follower.get() != nullptr)
		{
			speed = (std::min)(speed, follower.get()->get_speed(1.0f, IObject::ThrustEquipType_Normal));
		}
	}
	formationSpeed = speed;
}

namespace
{
	// The follower's watcher: one already there, else a free one (null when
	// all are taken).
	Watcher<IObjRW>* follower_slot(std::vector<Watcher<IObjRW>>& watchers, IObjRW* follower, bool& present)
	{
		present = false;
		for (Watcher<IObjRW>& watcher : watchers)
		{
			if (watcher.get() == nullptr)
			{
				return &watcher;
			}
			if (watcher.get()->get_id() == follower->get_id())
			{
				present = true;
				return &watcher;
			}
		}
		return nullptr;
	}

	// Lets go of the follower (-3: not a follower).
	FORMATION_RTYPE remove_follower(std::vector<Watcher<IObjRW>>& watchers, IObjRW* follower)
	{
		if (follower != nullptr)
		{
			for (Watcher<IObjRW>& watcher : watchers)
			{
				if (watcher.get() != nullptr && watcher.get()->get_id() == follower->get_id())
				{
					watcher = nullptr;
					return static_cast<FORMATION_RTYPE>(0);
				}
			}
		}
		return static_cast<FORMATION_RTYPE>(-3);
	}
}

// Only the leader of its own formation takes followers (-2); a free
// watcher is reused, one already there is kept. As shipped: a null follower
// is added as an empty watcher.
FORMATION_RTYPE CShip::add_formation_follower(IObjRW* follower)
{
	if (formationLeader.get() == nullptr || formationLeader.get()->get_id() != id)
	{
		return static_cast<FORMATION_RTYPE>(-2);
	}
	bool present = false;
	Watcher<IObjRW>* const slot = follower != nullptr ? follower_slot(formationFollowers, follower, present) : nullptr;
	if (slot == nullptr)
	{
		formationFollowers.push_back(Watcher<IObjRW>(follower));
	}
	else if (!present)
	{
		*slot = follower;
	}
	recalculate_formation_speed();
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE CShip::remove_formation_follower(IObjRW* follower)
{
	const FORMATION_RTYPE result = remove_follower(formationFollowers, follower);
	if (result == 0)
	{
		recalculate_formation_speed();
	}
	return result;
}

// The followers still there.
int CShip::get_formation_follower_count()
{
	int count = 0;
	for (const Watcher<IObjRW>& follower : formationFollowers)
	{
		if (follower.get() != nullptr)
		{
			count++;
		}
	}
	return count;
}

// As many as fit; the count of all.
int CShip::get_formation_followers(IObjRW** const out, unsigned int room)
{
	unsigned int count = 0;
	for (Watcher<IObjRW>& follower : formationFollowers)
	{
		if (follower.get() != nullptr)
		{
			if (count < room)
			{
				out[count] = follower.get();
			}
			count++;
		}
	}
	return count;
}

// An object leaves the system: every watcher of it is let go.
bool CShip::leaving_system_update(unsigned int& object_id)
{
	bool found = false;
	for (Watcher<IObjRW>& follower : formationFollowers)
	{
		if (follower.get() != nullptr && follower.get()->get_id() == object_id)
		{
			found = true;
			follower = nullptr;
		}
	}
	for (Watcher<IObjRW>& follower : followers)
	{
		if (follower.get() != nullptr && follower.get()->get_id() == object_id)
		{
			follower = nullptr;
			found = true;
		}
	}
	for (Watcher<CShip>& enemy : targetedBy)
	{
		if (enemy.get() != nullptr && enemy.get()->id == object_id)
		{
			enemy = nullptr;
			found = true;
		}
	}
	return found;
}

// Every follower is within range of its place in the formation.
bool CShip::check_formation_follower_status(float range)
{
	const Transform& transform_ref = get_transform();
	for (Watcher<IObjRW>& follower : formationFollowers)
	{
		if (follower.get() == nullptr)
		{
			continue;
		}
		Vector offset;
		offset.zero();
		follower.get()->get_formation_offset(offset);
		const Vector place = transform_ref * offset;
		const float distance_sq = (follower.get()->get_position() - place).magnitude_squared();
		if (fast_inv_sqrt(distance_sq) * distance_sq > range)
		{
			return false;
		}
	}
	return true;
}

// -1: itself; a free watcher is reused, one already there is kept.
FORMATION_RTYPE CShip::add_follow_follower(IObjRW* follower)
{
	if (follower->get_id() == id)
	{
		return static_cast<FORMATION_RTYPE>(-1);
	}
	bool present = false;
	Watcher<IObjRW>* const slot = follower_slot(followers, follower, present);
	if (slot == nullptr)
	{
		followers.push_back(Watcher<IObjRW>(follower));
	}
	else if (!present)
	{
		*slot = follower;
	}
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE CShip::remove_follow_follower(IObjRW* follower)
{
	return remove_follower(followers, follower);
}

void CShip::set_follow_leader(IObjRW* leader)
{
	followLeader.set(leader);
}

void CShip::set_follow_offset(const Vector& offset)
{
	followOffset = offset;
}

IObjRW* CShip::get_follow_leader()
{
	return followLeader.get();
}

const Vector& CShip::get_follow_offset()
{
	return followOffset;
}

// The place of a follower behind the ship: four to a rank, 50 m to the side
// and 20 m back per rank, the four turned by quarter turns about z; in the
// world, with the ship's orientation.
bool CShip::generate_follow_offset(const IObjInspect* leader, Transform& offset) const
{
	if (leader == nullptr)
	{
		return false;
	}
	int index = 1;
	for (const Watcher<IObjRW>& follower : followers)
	{
		if (follower.get() != nullptr && follower.get()->get_id() == leader->get_id())
		{
			const float rank = static_cast<float>((index - 1) / 4 + 1);
			const Vector place(50.0f * rank, 0.0f * rank, rank * 20.0f);
			Matrix turn;
			turn.set_z_rotation((index - 1) % 4 * PI * 0.5);
			offset.translation = turn * place;
			Vector center;
			get_physical_radius_r(center);
			const Matrix orientation = get_orientation();
			offset.translation = orientation * offset.translation + center;
			static_cast<Matrix&>(offset) = orientation;
			return true;
		}
		index++;
	}
	return false;
}

int CShip::get_status(char*, int) const
{
	return 0;
}
