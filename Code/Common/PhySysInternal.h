#pragma once

#ifndef PHYSYSINTERNAL_H
#define PHYSYSINTERNAL_H

#include <x86math/3dMath.h>

#include "PhySys.h"

/*
 * PhySysInternal.h
 *
 * Private to Common.dll: the functions of physys.cpp (and PhyObj.cpp) that
 * other units call. They are not exported.
 */

struct CObject;

namespace PhySys
{
	// Places the instances below 'parent' that belong to 'owner' where their
	// joints put them.
	void UpdateJointsR(INSTANCE_INDEX parent, CObject* owner);

	// An engine instance leaves its parent.
	CObject* DetachPart(INSTANCE_INDEX instance, const DetachParms& parms);

	// An engine instance goes.
	void DestroyPart(INSTANCE_INDEX instance);

	// A phantom's position.
	int SetPhantomPosition(void* phantom, const Vector& position);
	int GetPhantomPosition(void* phantom, Vector& position);

	// The objects below the instance of 'object' get the collision group of
	// 'root' and are attached to its IVP object.
	void AttachChildren(CObject* root, CObject* object);
}

#endif // PHYSYSINTERNAL_H
