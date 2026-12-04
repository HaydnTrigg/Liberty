#pragma once

#ifndef EXPLOSIONARCH_H
#define EXPLOSIONARCH_H

#include <list>
#include <vector>

#include "Common.h"
#include "ID_String.h"

/*
 * ExplosionArch.h
 *
 * The archetypes of the explosions ([Explosion] sections; Archetype::
 * GetExplosion): the damage and impulse an explosion deals within its radius,
 * its effects and the debris it throws. 0x60 bytes; the copy constructor,
 * operator= and the destructor are the implicit ones. Members after the ini
 * keys of read().
 */

class INI_Reader;

namespace Archetype
{
	struct COMMON_DEC Explosion
	{
		Explosion(const ID_String& nickname);

		bool read(INI_Reader& ini);
		void reset();

		// An effect: the effect and the time it starts (-1 when not given).
		struct Effect
		{
			ID_String effect;
			float time;
		};

		// A debris type: the debris archetype and its weight among the
		// types (0 when not given).
		struct Debris
		{
			Debris() : count(0)
			{
			}

			ID_String type;
			float count;
		};

		ID_String id;							// the nickname
		float radius;
		float impulse;
		float hullDamage;
		float energyDamage;
		int process;							// "shatter" 0, "disappear" 1 (the default), "none" 2
		float lifetimeMin;						// 0
		float lifetimeMax;						// 10000; the first value when only one is given
		std::list<Effect> effects;
		int numChildPieces;
		float debrisImpulse;					// 5
		float innardsDebrisStartTime;			// -1
		float innardsDebrisNum;
		float innardsDebrisRadius;
		std::vector<ID_String> innardsDebrisObjects;	// simple archetypes
		std::vector<Debris> debris;
	};
}

#endif // EXPLOSIONARCH_H
