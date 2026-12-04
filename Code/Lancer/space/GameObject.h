#pragma once

#ifndef LANCER_SPACE_GAMEOBJECT_H
#define LANCER_SPACE_GAMEOBJECT_H

#include <vector>

#include <Common/ActionDB.h>
#include <Common/CObject.h>
#include <Common/CSimple.h>
#include <Common/IObjInspectImpl.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/Font.h"
#include "space/Effect.h"
#include "space/Space.h"

/*
 * space/GameObject.h
 *
 * The client's objects of space (space/Gameobj.cpp): a GameObject is the
 * client side of a Common.dll object (its CObject, reached through CBase),
 * and implements Common's object interface IObjRW on top of it. Common.dll
 * holds the objects through IObjRW only (the client's object database,
 * space/ObjDB.h, connects them); nothing outside Lancer reads the members
 * GameObject adds.
 *
 * The derived kinds - Simple (space/Simple.cpp) and its Projectile, Loot,
 * EquippedObj, Ship, Solar ... - make their own Common.dll object
 * (make_cobject), update, draw, collide and go away through the virtual
 * functions GameObject adds. ObjDB keeps the objects in one list per kind
 * (GameObject::kind), linked through next / prev (space/ObjectList.h).
 *
 * The client does not move objects through IObjAffect: GameObject answers
 * every request with "not supported" (-3) or "no formation" (-8), as
 * Server.dll's objects do; EquippedObj and Ship carry some out.
 */

struct DamageList;
struct EffectArch;
struct ICamera;
struct IMaterial;
struct INebula;

namespace Archetype
{
	struct Explosion;
	struct ISound;
	struct Root;
}

namespace Sound
{
	struct Source;
}

// How an object goes (pub::SpaceObj::Destroy's types).
enum DestroyType
{
	VANISH = 0,							// it is gone at once
	FUSE = 1,							// its explosion goes off
	TRACTORED = 2,						// (loot) tractored in: its tractored explosion goes off
};

// A hit sound an object plays for an attacker (GameObject::play_hit_sound);
// the object's destructor stops and lets go of each.
struct ObjectSound
{
	unsigned int attacker;
	Sound::Source* source;
};

// What a camera sees of an object: its visibility (vis_state) and its detail
// level by the distance (-1: not drawn, 0 near, 1 beyond the archetype's
// distance_render, 2 beyond its LOD range).
struct ObjectLod
{
	ObjectLod()
	{
	}

	ObjectLod(unsigned short visibility, short level) : visibility(visibility), level(level)
	{
	}

	unsigned short visibility;
	short level;
};

// What an object hears of a collision (space/Collide.cpp): the point, the
// normal and the impulse, towards the object that hears it (the first of the
// two gets them negated).
struct CollisionInfo
{
	Vector position;
	Vector normal;
	Vector impulse;
};

struct GameObject : public IObjInspectImpl
{
	GameObject(unsigned int kind);
	virtual ~GameObject();

	// Its Common.dll object of the class made for the archetype, with the
	// archetype's engine instance.
	void create_cobject(CObject::Class cls, Archetype::Root* arch);

	// Its CSimple's owner (the player's client id).
	void set_owner_player(unsigned int client);

	// A hit effect of the archetype at the point, along the normal, attached
	// to the object in one of its three slots (an empty or finished one, else
	// the one with the least run time left), and its sound for the attacker.
	// The instance is not used (space/CliShield.cpp passes one).
	void add_hit_effect(unsigned int attacker, EffectArch* arch, const Vector& position, const Vector& normal,
		EffectInstance* unused);

	// An impact effect of the archetype at the point, turned by the normal and
	// the velocity, made into the instance.
	void add_impact_effect(EffectArch* arch, const Vector& position, const Vector& normal, const Vector& velocity,
		EffectInstance* instance);

	// The neural net's attitude of the player's ship towards it (looked up
	// again every eighth call).
	unsigned int get_attitude();

	bool get_scanned();
	void set_scanned(bool value);

	// Its label (the contact list's) and whether it is laid out for the
	// current screen width.
	TextBlock* get_text();
	bool text_valid();
	void set_text_valid(bool valid);

	// The client's archetype (null without a Common.dll object or archetype).
	Archetype::CliRoot* cliarch()
	{
		if (cobj == nullptr || cobj->get_archetype() == nullptr)
		{
			return nullptr;
		}
		return static_cast<Archetype::CliRoot*>(cobj->get_archetype()->cliObj);
	}

	// The client id of the player who owns it (the player's own for an object
	// that is no CSimple).
	unsigned int owner_player()
	{
		CSimple* simple = CSimple::cast(cobj);
		return simple != nullptr ? simple->GetOwnerPlayer() : Space_GetClientID();
	}

	// IObjInspect: the id of its CSimple (0 for any other object).
	const unsigned int get_id() const override
	{
		CSimple* simple = CSimple::cast(cobj);
		return simple != nullptr ? simple->get_id() : 0;
	}

	// IObjAffect: nothing of it works on a client object (-3: not supported,
	// -8: no formation).
	int set_throttle(float throttle) override;
	int set_axis_throttle(const Vector& throttle) override;
	int set_nudge_vec(const Vector& nudge) override;
	int set_strafe_dir(StrafeDir direction) override;
	FORMATION_RTYPE set_formation_leader(IObjRW* leader) override;
	FORMATION_RTYPE set_formation_offset(const Vector& offset) override;
	FORMATION_RTYPE add_formation_follower(IObjRW* follower) override;
	FORMATION_RTYPE remove_formation_follower(IObjRW* follower) override;
	int get_formation_follower_count() override;
	FORMATION_RTYPE set_follow_leader(IObjRW* leader) override;
	FORMATION_RTYPE set_follow_offset(const Vector& offset) override;
	FORMATION_RTYPE add_follow_follower(IObjRW* follower) override;
	FORMATION_RTYPE remove_follow_follower(IObjRW* follower) override;
	int fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client) override;
	int jettison_cargo(unsigned short id, unsigned int count, unsigned int client) override;
	int tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client) override;
	int tractor_single(const unsigned short& tractor, IObjRW* object, int client) override;
	int set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client) override;
	int set_target(IObjRW* target, unsigned short sub_obj, int client) override;
	int toggle_item(const unsigned short& id, bool on, int client) override;
	int toggle_cruise(bool on, bool disrupted, int client) override;
	int toggle_thrusters(bool on, int client) override;
	int use_item(unsigned short id, unsigned int count, int client) override;
	int request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
		RequestCB* callback) override;
	int request_cancel(unsigned int type, const unsigned int& target, unsigned int unknown) override;
	int go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position) override;
	int stop_tradelane() override;
	int request_dock_cancel(unsigned int target, unsigned int unknown) override;
	int instant_dock(unsigned int target) override;
	int send_message(unsigned int message) override;

	// ---- The object's own -------------------------------------------------

	// Its explosion has gone off (a Beam stays).
	virtual bool is_fused()
	{
		return fused;
	}

	// It goes: the object lists take it out (ObjectList::remove_gone).
	virtual bool is_vanished()
	{
		return vanished;
	}

	// Marked to go; its collisions off.
	virtual void set_vanished(bool vanish);

	virtual bool unknown160()
	{
		return unknown44_1;
	}

	virtual void unknown164(bool value);

	// Its Common.dll object made for the archetype (GameObject's: a plain
	// CObject; each kind makes its own).
	virtual void make_cobject(Archetype::Root* arch);

	// Its Common.dll object found by id (the server's, single player).
	virtual bool find_cobject(const unsigned int& id) = 0;

	// Set up once its Common.dll object is there: its archetype's explosion
	// kept, a simple object of the neural net's types listed there.
	virtual void on_created();

	// Each frame: its actions run, update_zone.
	virtual void update(float dt);

	// Its bounding sphere: the radius (the Common.dll object's hierarchy's),
	// the centre.
	virtual float get_radius(Vector& center);

	// What the camera sees of it (forced: as given, when visible).
	virtual ObjectLod get_lod(ICamera* camera, const ObjectLod* forced);

	virtual void pre_draw();	// Called first by draw (does nothing here or in EquippedObj).

	// Its lights for the camera (StarSys_LightObject).
	virtual void set_lights(ICamera* camera);

	// Drawn for the camera when it sees enough of it (modifier: a transform to
	// draw it with; appearance: a material to draw it with). Returns the
	// renderer's result as the visibility, level -1.
	virtual ObjectLod draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance);

	// The nebula it is in and how deep.
	virtual INebula* get_zone(float* immersion)
	{
		*immersion = zoneImmersion;
		return zone;
	}

	// Its nebula forgotten (looked up again in 10 seconds).
	virtual void reset_zone()
	{
		zone = nullptr;
		zoneImmersion = 0.0f;
		zoneTimer = 10.0f;
	}

	// A collision with the other object: the other hears it (hit_by_object),
	// then this one (hit_object).
	virtual void collide(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
		unsigned short other_sub_obj);

	// The damage the server reports (multiplayer).
	virtual void apply_damage(const DamageList* damage);

	// It goes (VANISH: set_vanished; FUSE: its explosion).
	virtual void destroy(DestroyType type);

	// Hit by the other object in a collision: the archetype's hit effect for
	// the collision's damage.
	virtual void hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
		unsigned short other_sub_obj);

	// Hit by a munition (the munition's collision).
	virtual void hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition);

	// (Multiplayer) a gun's target as the server set it.
	virtual void set_remote_gun_target(unsigned short gun, unsigned int target, unsigned short sub_target);

	// It hit the other object: the collision's damage to the server (single
	// player, or the other is the player's own).
	virtual void hit_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
		unsigned short other_sub_obj);

	// It goes: its explosion at the position (null: its own), or it vanishes.
	virtual void explode(const Vector* position);

	// A hit's sound for the attacker at the point.
	virtual void play_hit_sound(unsigned int attacker, Archetype::ISound* sound, const Vector& position);

	// Each frame after its actions (CounterMeasure, Mine: the zone looked up
	// once).
	virtual void update_zone(float dt);

	GameObject* next;					// in the list of its kind
	GameObject* prev;
	int kind;							// the list (1 - 10, space/ObjDB.h)
	ActionDB actions;
	EffectList effects;
	float zoneTimer;					// until the zone is looked up again
	INebula* zone;						// the nebula at its position
	float zoneImmersion;				// how deep it is in it (0 - 1)
	Archetype::Explosion* explosion;	// set off by explode
	bool vanished : 1;
	bool unknown44_1 : 1;
	bool fused : 1;						// its explosion went off
	bool textLaidOut : 1;				// text laid out for textScreenWidth
	TextBlock text;						// its label (the contact list's)
	int textScreenWidth;
	std::vector<ObjectSound> sounds;	// its hit sounds
	Effect* hitEffects[3];				// a new one replaces the oldest
	unsigned int attitude;				// get_attitude's
	int attitudeCalls;					// until the attitude is looked up again (-1: never yet)
	bool scanned;						// the player's scanner has seen it once: its faction looked at for the met (visited) states
};

// A simple object of space (space/Simple.cpp): its Common.dll object is a
// CSimple (each kind makes its own, make_cobject).
struct Simple : public GameObject
{
	Simple(unsigned int kind);

	void make_cobject(Archetype::Root* arch) override = 0;
	void apply_damage(const DamageList* damage) override;
	void destroy(DestroyType type) override;

	// Its CSimple's object type.
	virtual unsigned int get_object_type();

	// Whether the neural net lists it (state 1) or not.
	void set_listed(unsigned int unused, int state);

	bool listed;
};

#endif // LANCER_SPACE_GAMEOBJECT_H
