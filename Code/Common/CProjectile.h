#pragma once

#ifndef CPROJECTILE_H
#define CPROJECTILE_H

#include "Archetype.h"
#include "CBase.h"
#include "CSimple.h"
#include "Common.h"

/*
 * CProjectile.h
 *
 * Something a launcher shot: a munition, a mine or a countermeasure. It
 * lives for a while (update counts the lifetime down; -1: dead) and does not
 * hit its owner until its safe time has passed (then expire_safe_time). The
 * destructor is implicit.
 */

struct COMMON_DEC CProjectile : public CSimple
{
	// What a CProjectile is made with: CSimple's parameters and the owner.
	struct CreateParms : public CSimple::CreateParms
	{
		CreateParms() : owner(0)
		{
		}

		unsigned int owner;
	};

	virtual void init(const CreateParms& parms);

	bool is_alive() const
	{
		return lifetime >= 0.0f;
	}

	virtual void set_dead()
	{
		lifetime = -1.0f;
	}

	virtual void expire_safe_time() = 0;

	CProjectile(CObject::Class object_class);

	static CProjectile* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CPROJECTILE_MASK) == CPROJECTILE_MASK ? static_cast<CProjectile*>(object) : nullptr;
	}

	static CProjectile* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	const unsigned int& get_owner() const
	{
		return owner;
	}

	bool is_owner_safe() const;

	const Archetype::Projectile* projarch() const
	{
		return static_cast<const Archetype::Projectile*>(archetype);
	}

	virtual int update(float delta, unsigned int flags);

	unsigned int owner;						// the id of the object that launched it
	float lifetime;							// the time left (-1: dead)
	float ownerSafeTime;					// the time left in which it does not hit its owner
};

#endif // CPROJECTILE_H
