#pragma once

#ifndef CMUNITION_H
#define CMUNITION_H

#include "Archetype.h"
#include "CBase.h"
#include "CProjectile.h"
#include "Common.h"

/*
 * CMunition.h
 *
 * A munition: the base of beams (CBeam) and guided missiles (CGuided). The
 * destructor is implicit.
 */

struct COMMON_DEC CMunition : public CProjectile
{
	CMunition(CObject::Class object_class) : CProjectile(object_class)
	{
	}

	const Archetype::Munition* munitionarch() const
	{
		return static_cast<const Archetype::Munition*>(archetype);
	}

	static CMunition* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CMUNITION_MASK) == CMUNITION_MASK ? static_cast<CMunition*>(object) : nullptr;
	}

	static CMunition* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}
};

#endif // CMUNITION_H
