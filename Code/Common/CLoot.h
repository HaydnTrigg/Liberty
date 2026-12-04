#pragma once

#ifndef CLOOT_H
#define CLOOT_H

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "CBase.h"
#include "CSimple.h"
#include "Common.h"

/*
 * CLoot.h
 *
 * Loot: a crate or a piece of cargo floating in space, with the equipment it
 * holds (its contents) and their count and hit points. A loot with an owner
 * is safe from the others for LOOT_OWNER_SAFE_TIME; then update gives it a
 * collision group of its own. The destructor is implicit.
 */

struct COMMON_DEC CLoot : public CSimple
{
	// What init copies into the members.
	struct CreateParms : public CSimple::CreateParms
	{
		unsigned int owner;					// the object it comes from
		unsigned int idsName;				// the name (ids; 0: the contents' name)
		Archetype::Equipment* contents;
		unsigned int units;
		float contentsHitPts;
		bool canAITractor;
		bool temporary;
	};

	virtual void init(const CreateParms& parms);

	CLoot(CObject::Class object_class = CLOOT_OBJECT);

	unsigned int get_owner() const
	{
		return owner;
	}

	Archetype::Equipment* container_arch() const
	{
		return static_cast<Archetype::Equipment*>(get_archetype());
	}

	Archetype::Equipment* contents_arch() const
	{
		return contentsArch;
	}

	unsigned int get_units() const
	{
		return units;
	}

	virtual unsigned int get_name() const;

	void set_units(unsigned int count)
	{
		units = count;
	}

	float get_contents_hit_pts() const
	{
		return contentsHitPts;
	}

	void set_contents_hit_pts(float hit_pts)
	{
		contentsHitPts = hit_pts;
	}

	float get_volume() const
	{
		return units * contentsArch->volume;
	}

	bool can_ai_tractor() const
	{
		return canAiTractor;
	}

	virtual void set_hit_pts(float hit_pts);

	bool is_loot_temporary() const
	{
		return temporary;
	}

	virtual int update(float delta, unsigned int flags);

protected:
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);

public:
	static CLoot* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CLOOT_OBJECT) == CLOOT_OBJECT ? static_cast<CLoot*>(object) : nullptr;
	}

	static CLoot* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	unsigned int owner;
	unsigned int idsName;					// get_name answers it when it is not 0
	Archetype::Equipment* contentsArch;
	unsigned int units;
	float contentsHitPts;
	float ownerSafeTime;					// counted down by update
	bool canAiTractor;
	bool temporary;							// (the decomp's lootTemporary)
	unsigned int unknown100;				// cleared by the constructor
};

#endif // CLOOT_H
