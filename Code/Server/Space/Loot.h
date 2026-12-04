#pragma once

#ifndef LOOT_H
#define LOOT_H

#include "GameObject.h"

/*
 * Loot.h
 *
 * The server's object of loot: jettisoned or dropped cargo that can be
 * tractored in. It vanishes when no player ship came near it for a while,
 * a commodity that decays loses units, and a crate that is shot open drops
 * what it holds as new loot.
 */

struct Loot : public GameObject
{
	Loot() : checkTimer(0.0f), lifeLeft(0.0f), decay(0.0f)
	{
	}

	// GameObject
	virtual unsigned int get_object_type() const;
	virtual bool object_destroyed(DestroyType type, unsigned int killer);
	virtual bool instantiate_cobject(Archetype::Root* archetype);
	virtual bool set_cobject(const unsigned int& id);
	virtual bool update(float delta);
	virtual void apply_damage_list(DamageList& damage);

	// A decaying commodity loses a unit whenever the decay adds up to the hit
	// points of one; false if the loot is gone.
	bool update_decay(float delta);

	// The crate's explosion, and what it held as new loot.
	void explode();
	void drop_contents();

	float checkTimer;						// the time since the last look for player ships
	float lifeLeft;							// a player ship near the loot sets it to LOOT_UNSEEN_LIFE_TIME
	float decay;							// the hit points the contents lost by decay since the last unit
};

#endif // LOOT_H
