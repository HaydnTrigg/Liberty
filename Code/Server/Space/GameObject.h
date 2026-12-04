#pragma once

#ifndef GAMEOBJECT_H
#define GAMEOBJECT_H

#include <list>

#include <x86math/3dMath.h>

#include <Common/DamageList.h>
#include <Common/IObjInspectImpl.h>
#include <Common/ObjectType.h>

#include "ServerInternal.h"

/*
 * GameObject.h
 *
 * The server's object of everything in space: the IObjRW the AI, the
 * controllers and the server talk to (Common.dll's IObjInspectImpl reads the
 * CObject behind it; GameObject answers the IObjAffect side, which does
 * nothing for a plain object), the star system it is in, its invulnerability
 * and the damage model every object shares (the hull). EqObj (ships, solars),
 * Loot, the projectiles and the asteroids derive from it.
 *
 * Damage is collected in a DamageList by the process_* functions and then
 * applied (apply_damage_list), which tells the star system's observers.
 * Damage that arrives while one is being applied (inside the damage
 * callback) waits in pendingDamage.
 *
 * GameObject's own virtual functions are called by the server only; their
 * order is free. The IObjInspect / IObjAffect order is Common.dll's.
 */

class StarSystem;
struct GameObject;

namespace Archetype
{
	struct Explosion;
	struct Munition;
	struct Root;
}

namespace PhySys
{
	struct CreateParms;
}

// A hit by another object (a collision; StarSystem::object_collision).
struct DamageHit
{
	unsigned int attackerID;
	unsigned short subObj;			// the part hit
	float damage;
};

// A munition hit (StarSystem::munition_collision).
struct MunitionImpact
{
	MunitionImpact() : attackerID(0), munition(nullptr), subObj(SUBOBJ_ID_NONE)
	{
	}

	unsigned int attackerID;
	const Archetype::Munition* munition;
	unsigned short subObj;
	Vector position;
};

// An explosion (StarSystem::explosion gives it to every object in reach).
struct ExplosionDamageEvent
{
	ExplosionDamageEvent() : projectileID(0), attackerID(0), cause(DC_EXPLOSION), explosion(nullptr),
		collisionGroup(nullptr)
	{
	}

	unsigned int projectileID;		// what exploded (it takes no damage of it)
	unsigned int attackerID;
	DamageCause cause;
	Vector position;
	const Archetype::Explosion* explosion;
	const char* collisionGroup;		// the collision group of what exploded: its members take no damage
};

// A collision of two objects as one of them sees it (StarSystem::process_collisions).
struct ObjCollision
{
	unsigned short subObj;			// this object's part
	GameObject* other;
	unsigned short otherSubObj;
	Vector position;
	Vector normal;					// towards this object
	Vector impulse;
};

// One reason an object cannot be hurt (set_invulnerability): the objects
// keep one per id and combine them. The ids: 1 the launch, 2 a dock or jump
// in progress, 3 pub::SpaceObj, 4 a fuse, or the reason a client gives.
struct Invulnerability
{
	unsigned int id;
	bool invulnerable;				// against everything but players
	bool playerProof;				// against players
	float maxHitPtsLoss;			// the part of the hit points it may lose all the same (0 .. 1)
};

// How many thirds of an explosion's damage an object (a part) of this
// radius around 'center' takes: 3 within a third of the explosion's radius,
// 2 within two thirds, 1 within the radius, 0 outside.
int ExplosionThirds(const Archetype::Explosion& explosion, const Vector& position, const Vector& center, float radius);

// An explosion that does something (the objects' own explosions are only
// set off then).
bool IsDamagingExplosion(const Archetype::Explosion* explosion);

struct GameObject : public IObjInspectImpl
{
	GameObject();
	virtual ~GameObject();

	// IObjAffect: a plain object does none of it (-3; the formation calls -8).
	virtual int set_throttle(float throttle);
	virtual int set_axis_throttle(const Vector& throttle);
	virtual int set_nudge_vec(const Vector& nudge);
	virtual int set_strafe_dir(StrafeDir direction);
	virtual FORMATION_RTYPE set_formation_leader(IObjRW* leader);
	virtual FORMATION_RTYPE set_formation_offset(const Vector& offset);
	virtual FORMATION_RTYPE add_formation_follower(IObjRW* follower);
	virtual FORMATION_RTYPE remove_formation_follower(IObjRW* follower);
	virtual int get_formation_follower_count();
	virtual FORMATION_RTYPE set_follow_leader(IObjRW* leader);
	virtual FORMATION_RTYPE set_follow_offset(const Vector& offset);
	virtual FORMATION_RTYPE add_follow_follower(IObjRW* follower);
	virtual FORMATION_RTYPE remove_follow_follower(IObjRW* follower);
	virtual int fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client);
	virtual int jettison_cargo(unsigned short id, unsigned int count, unsigned int client);
	virtual int tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client);
	virtual int tractor_single(const unsigned short& tractor, IObjRW* object, int client);
	virtual int set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client);
	virtual int set_target(IObjRW* target, unsigned short sub_obj, int client);
	virtual int toggle_item(const unsigned short& id, bool on, int client);
	virtual int toggle_cruise(bool on, bool disrupted, int client);
	virtual int toggle_thrusters(bool on, int client);
	virtual int use_item(unsigned short id, unsigned int count, int client);
	virtual int request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
		RequestCB* callback);
	virtual int request_cancel(unsigned int type, const unsigned int& target, unsigned int unknown);
	virtual int go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position);
	virtual int stop_tradelane();
	virtual int request_dock_cancel(unsigned int target, unsigned int unknown);
	virtual int instant_dock(unsigned int target);
	virtual int send_message(unsigned int message);

	// The object type (OBJ_ bits) of the CSimple.
	virtual unsigned int get_object_type() const;

	// The object is destroyed: the star system's observers are told, the
	// object is dead from then on. False: it is not (yet) - a death fuse burns.
	virtual bool object_destroyed(DestroyType type, unsigned int killer);
	virtual void kill();
	virtual bool is_dead() const;

	// Makes the CObject of an archetype, or takes the existing CObject of an
	// id (single player: the client made it); false on failure.
	virtual bool instantiate_cobject(Archetype::Root* archetype) = 0;
	virtual bool set_cobject(const unsigned int& id) = 0;

	// Once a frame; false: the object is done (its list drops it).
	virtual bool update(float delta);

	// Into a star system (with the physics it comes back with), and out.
	virtual void connect(StarSystem* system, const PhySys::CreateParms* parms);
	virtual void disconnect(PhySys::CreateParms* parms);

	// Tells the AI of the object that the object with this id went away.
	virtual void notify_behavior(int id);

	// The damage of a hit, a munition and an explosion, into a damage list.
	virtual void process_damage_hit(const DamageHit& hit, DamageList& damage);
	virtual void process_munition_impact(const MunitionImpact& impact, DamageList& damage);
	virtual void process_explosion_damage(const ExplosionDamageEvent& explosion, DamageList& damage);

	// Applies the damage of the list to the CObject.
	virtual void apply_damage_list(DamageList& damage);

	// Damage applied meanwhile waits for the end of the callback.
	virtual bool in_damage_callback() const
	{
		return damageCallback;
	}

	virtual void set_damage_callback(bool on);

	virtual void set_invulnerability(const Invulnerability& invulnerability);

	virtual bool is_player_proof() const
	{
		return playerProof;
	}

	virtual bool is_invulnerable() const
	{
		return invulnerable;
	}

	virtual float get_max_hit_pts_loss() const
	{
		return maxHitPtsLoss;
	}

	virtual void process_collision(const ObjCollision& collision);

	// Adds the hit points of every part healthier than the given relative
	// health (the state a client that did not know the object is sent).
	virtual void limit_damage(DamageList& damage, float relative_health);

	virtual void set_relative_health(float health);

	// The hull loses 'damage' hit points (a negative value destroys it); true
	// if it is destroyed.
	virtual bool damage_hull(float damage, DamageList& damage_list);
	virtual void apply_damage_entry(const DamageEntry& entry);

	// The damage of the list is not taken: the object is invulnerable against
	// its inflictor (only combat damage, causes below DC_NON_COMBAT, can be
	// ignored).
	virtual bool ignores_damage(const DamageList& damage);

	// The clients the object is flagged for (a mission's marker: the
	// creation packets say so).
	void set_flag(unsigned int client, int on);
	bool has_flag(unsigned int client);

	CSimple* csimple() const
	{
		return CObjectCast<CSimple>(cobj);
	}

	StarSystem* get_system() const
	{
		return starSystem;
	}

	std::list<unsigned int> flaggedFor;
	double lastDamageTime;					// Timing::read() when it was last damaged and lived (EqObj)
	StarSystem* starSystem;					// null: in no system
	std::list<Invulnerability> invulnerabilities;
	bool invulnerable;						// the combination of the list
	bool playerProof;
	float maxHitPtsLoss;
	bool dead;
	bool damageCallback;					// a damage list is being applied
	DamageList pendingDamage;				// damage that arrived meanwhile
};

#endif // GAMEOBJECT_H
