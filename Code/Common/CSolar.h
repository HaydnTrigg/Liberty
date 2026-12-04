#pragma once

#ifndef CSOLAR_H
#define CSOLAR_H

#include <list>
#include <vector>

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "CBase.h"
#include "CEqObj.h"
#include "CacheString.h"
#include "Common.h"
#include "ContinualAnimHandle.h"
#include "ID_String.h"

/*
 * CSolar.h
 *
 * A solar: a planet, a station, a jump gate, a trade lane ring, a weapons
 * platform ... A solar read from a system file is part of the system; a
 * dynamic one was made by a mission script. A system gate runs its open
 * animation (configure_system_gate, update_system_gate); the other
 * continual animations are in 'animations'. The is_ tests read the object
 * type bits: planets 0x7, the lane ring 0x80, waypoints 0x200, gates only
 * of 0xC40.
 */

class CEquip;
class INI_Reader;

struct COMMON_DEC CSolar : public CEqObj
{
	// What a CSolar is made with: an [Object] section of a system file
	// (ReadObj stores each key, init copies them into the solar), or the
	// server's parameters for a dynamic one.
	struct CreateParms : public CEqObj::CreateParms
	{
		CreateParms() : visit(0), destructible(false), dynamic(false), destSystem(0), prevRing(0), nextRing(0),
			tradelaneSpaceName(0), atmosphereRange(0.0f), dockBase(0)
		{
		}

		ID_String nickname;					// nickname (CSolar::nickname; also the CSimple id)
		unsigned char visit;				// visit
		ID_String parent;					// parent (GetParentNickname)
		bool destructible;					// destructible (else the archetype's)
		bool dynamic;						// a mission's solar (the server's)
		unsigned int destSystem;			// goto: the star system
		ID_String destGate;					// goto: the object there
		unsigned int prevRing;				// prev_ring
		unsigned int nextRing;				// next_ring
		unsigned int tradelaneSpaceName;	// tradelane_space_name
		float atmosphereRange;				// atmosphere_range
		unsigned int dockBase;				// dock_with: the base (init_docking_points)
		std::list<CacheString> animations;	// anim: the continual animations (init_continual_anim)
	};

	CSolar(CObject::Class object_class = CSOLAR_OBJECT);
	virtual ~CSolar();

	const ID_String& GetParentNickname() const;
	unsigned char GetVisitValue() const;
	static bool ReadObj(INI_Reader& ini, Archetype::Solar*& archetype, CreateParms& parms);
	void SetVisitValue(unsigned char visit);
	virtual ObjActivateResult activate(bool on, unsigned int index);
	virtual void cache_physical_props();
	virtual void flush_animations();
	virtual bool get_activate_state(std::vector<bool>& states);
	virtual Vector get_angular_velocity() const;
	float get_atmosphere_immersion(const Vector& position) const;
	virtual float get_mass() const;
	unsigned int get_tradelane_space_name() const;
	virtual Vector get_velocity() const;
	void init(const CreateParms& parms);

	bool is_planetary() const
	{
		return (type & 0x7) != 0;
	}

	bool is_system_gate() const
	{
		return type == (type & 0xC40);
	}

	bool is_waypoint() const
	{
		return (type & 0x200) != 0;
	}

	bool is_lane_ring() const
	{
		return (type & 0x80) != 0;
	}

	bool is_destructible() const
	{
		return destructible;
	}

	bool is_dynamic() const
	{
		return dynamic;
	}

	const Archetype::Solar* solararch() const
	{
		return static_cast<const Archetype::Solar*>(archetype);
	}

	const ID_String& get_loadout() const
	{
		return loadout;
	}

	unsigned int get_dest_system() const
	{
		return jumpSystem;
	}

	// (As shipped the member is an ID_String; it is the id here, as the
	// server reads it.)
	const ID_String& get_dest_gate() const
	{
		return reinterpret_cast<const ID_String&>(jumpObject);
	}

	float get_atmosphere_range() const
	{
		return atmosphereRange;
	}

	unsigned int get_prev_trade_ring() const
	{
		return prevRing;
	}

	unsigned int get_next_trade_ring() const
	{
		return nextRing;
	}

	virtual int update(float delta, unsigned int flags);

protected:
	virtual CEquip* alloc_equip(unsigned short id, Archetype::Equipment* archetype, bool temporary);
	void configure_system_gate(const char* animation);
	void init_continual_anim(const char* animation);
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);
	void update_system_gate(float delta);

public:
	static CSolar* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CSOLAR_OBJECT) == CSOLAR_OBJECT ? static_cast<CSolar*>(object) : nullptr;
	}

	static CSolar* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	// (As shipped 'nickname' and 'jumpObject' are ID_Strings; they are the
	// ids here, as the server reads them.)
	unsigned int nickname;					// the nickname's id (init: CreateParms::nickname)
	bool destructible;
	bool dynamic;							// made by a mission script, not part of the system
	float atmosphereRange;					// 0: none
	ID_String loadout;
	unsigned int jumpSystem;				// a jump gate's or hole's destination system
	unsigned int jumpObject;				// and the object there
	bool activated;							// get_activate_state reports it
	ContinualAnimHandle continualAnim;		// a system gate's animation (the archetype's open_anim)
	int gateState;							// the system gate's state: 0 opening, 1 open, 2 about to close, 3 closing, 4 closed
	float gateTimer;						// the gate state's timer
	std::list<ContinualAnimHandle> animations;	// the continual animations (init_continual_anim)
	unsigned int prevRing;					// a trade lane ring's neighbours
	unsigned int nextRing;
	unsigned int tradelaneSpaceName;		// get_tradelane_space_name
	unsigned char visitValue;				// GetVisitValue / SetVisitValue
	ID_String parentNickname;				// GetParentNickname
};

#endif // CSOLAR_H
