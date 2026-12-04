#pragma once

#ifndef SHIP_H
#define SHIP_H

#include <list>

#include <Common/CShip.h>
#include <Common/EquipDesc.h>
#include <Common/SubObjectID.h>

#include "EqObj.h"

/*
 * Ship.h
 *
 * The server's object of a ship: EqObj with the ship's IObjAffect side (the
 * steering, formation, cruise, thrusters, requests and trade lanes go to the
 * CShip and are told to the observers through the star system and to the
 * controllers), the jettisoned cargo that leaves through the bay, the damage
 * of the zone the ship is in, the sub-object ids of new equipment and the
 * time after it went into a jump gate or hole.
 */

struct Ship : public EqObj
{
	Ship();
	virtual ~Ship();

	// IObjInspect
	virtual int get_data(const void*& data) const;

	// IObjAffect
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
	virtual int jettison_cargo(unsigned short id, unsigned int count, unsigned int client);
	virtual int set_target(IObjRW* target, unsigned short sub_obj, int client);
	virtual int toggle_cruise(bool on, bool disrupted, int client);
	virtual int toggle_thrusters(bool on, int client);
	virtual int request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
		RequestCB* callback);
	virtual int request_cancel(unsigned int type, const unsigned int& target, unsigned int param);
	virtual int go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position);
	virtual int stop_tradelane();
	virtual int instant_dock(unsigned int base);
	virtual int send_message(unsigned int message);

	// GameObject
	virtual bool instantiate_cobject(Archetype::Root* archetype);
	virtual bool set_cobject(const unsigned int& id);
	virtual bool update(float delta);
	virtual void connect(StarSystem* system, const PhySys::CreateParms* parms);
	virtual void apply_damage_list(DamageList& damage);

	// EqObj
	virtual bool light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t, float lifetime);
	virtual void get_loot(EquipDescVector& loot);

	// EqObj::init_equipment, and the id maker the ship's equipment was
	// numbered with (and get_data's data).
	void init_equip_ids(const SubObjectID::EquipIdMaker& maker, const void* data);

	// A player's ship is invulnerable after it launched until its client
	// reports the launch complete (instant_dock).
	void set_launch_invulnerable();

	// The damage of the zone the ship is in.
	void update_zone_damage(float delta);

	// Damage to the hull, the equipment and the collision groups, the same
	// part of their hit points each; true if a part was destroyed.
	bool damage_relative(float fraction, DamageList& damage);

	// Throws the jettisoned cargo out of the bay, one item at a time.
	void update_jettison(float delta);
	void get_jettison_launch(Vector& position, Matrix& orientation, Vector& velocity);

	// The sub-object id of new equipment of an AI ship.
	unsigned short allocate_equip_id();

	// The answer to a request_event: the requester's callback, or the client.
	void request_response(unsigned int type, unsigned int response, unsigned int param);

	CShip* cship() const
	{
		return static_cast<CShip*>(cobj);
	}

	unsigned int jumpGate;					// the gate or hole the ship went into, until it is through
	float jumpTimer;						// a multiplayer AI ship's collisions come back when it runs out
	bool requestPending;					// a request_event waits for its answer
	RequestCB* requestCallback;
	std::list<EquipDesc> jettisoned;		// the cargo waiting for the bay
	float jettisonTimer;
	int openBays;							// open_bay calls not closed yet
	const void* data;						// get_data
	bool launchInvulnerable;
	float pendingZoneDamage;
	float zoneTime;							// the time since the ship came into space
	SubObjectID::EquipIdMaker equipIdMaker;
};

#endif // SHIP_H
