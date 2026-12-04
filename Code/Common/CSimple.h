#pragma once

#ifndef CSIMPLE_H
#define CSIMPLE_H

#include <set>

#include <x86math/3dMath.h>

#include "CObject.h"
#include "Common.h"
#include "Watchable.h"

/*
 * CSimple.h
 *
 * A CObject with an id, an owner, hit points and a star system to be in (the
 * object database it connects to): the base of ships, solars, loot,
 * asteroids and projectiles. Watchers watch its Watchable part. It keeps the
 * zone it is in for the zone's damage (update_zones) and caches its physical
 * radius.
 */

struct IObjDB;

namespace Universe
{
	struct IZone;
}

struct COMMON_DEC CSimple : public CObject, public Watchable
{
	// What a CSimple is made with (init).
	struct CreateParms
	{
		CreateParms() : id(0), objectDB(nullptr), ownerPlayer(0), hitPts(-1.0f), position(0.0f, 0.0f, 0.0f),
			velocity(0.0f, 0.0f, 0.0f), angularVelocity(0.0f, 0.0f, 0.0f), flaggedFor(0)
		{
			orientation.set_identity();
		}

		unsigned int id;
		IObjDB* objectDB;			// the star system it is made in
		unsigned int ownerPlayer;	// the client id of the player who owns it
		float hitPts;				// -1: the archetype's
		Vector position;
		Matrix orientation;
		Vector velocity;
		Vector angularVelocity;
		unsigned int flaggedFor;	// the client id when the server flagged the ship for this client (FLPACKET_CREATESHIP flagged); written, never read
	};

	virtual void init(const CreateParms& parms);
	virtual void cache_physical_props();
	virtual unsigned int get_name() const;

	const unsigned int& get_id() const
	{
		return id;
	}

	unsigned int get_type() const
	{
		return type;
	}

	unsigned int GetOwnerPlayer() const
	{
		return ownerPlayer;
	}

	virtual bool is_targetable() const
	{
		return targetable;
	}

	IObjDB* get_object_database() const
	{
		return objectDB;
	}

	virtual void connect(IObjDB* database);
	virtual void disconnect(IObjDB* database);
	virtual void set_hit_pts(float hit_pts);
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity) = 0;

	CSimple(Class object_class = CSIMPLE_MASK);
	virtual ~CSimple();

	void SetOwnerPlayer(unsigned int player);
	virtual void beam_object(const Vector& position, const Matrix& orientation, bool wake);
	float get_hit_pts() const;
	float get_max_hit_pts() const;
	virtual float get_physical_radius_r(Vector& center) const;
	float get_relative_health() const;
	float get_scanner_interference() const;
	virtual void open(Archetype::Root* archetype);
	virtual void unmake_physical();

	static CSimple* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CSIMPLE_MASK) == CSIMPLE_MASK ? static_cast<CSimple*>(object) : nullptr;
	}

	static CSimple* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

protected:
	void update_zones(float delta, unsigned int flags);

public:
	bool targetable : 1;
	const Universe::IZone* currentDamageZone;	// the zone it is in (update_zones)
	float zoneDamageScale;					// the zone's damage at the position
	IObjDB* objectDB;						// the star system it is in
	unsigned int id;
	unsigned int ownerPlayer;				// the client id of the player who owns it (0: none)
	float hitPoints;
	std::set<char*> damagedObjs;				// the hardpoints of the damaged objects attached (CEqObj)
	Vector physicalCenter;
	float physicalRadius;					// -1: not cached yet
	unsigned int type;						// the object type (OBJ_FIGHTER, ...)
};

#endif // CSIMPLE_H
