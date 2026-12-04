#pragma once

#ifndef SPHEREINTRUDERCHECKER_H
#define SPHEREINTRUDERCHECKER_H

#include <list>

#include <x86math/3dMath.h>

#include "Common.h"
#include "PhySys.h"

/*
 * SphereIntruderChecker.h
 *
 * Finds the objects inside a sphere of a system: check_sphere makes a
 * phantom of the sphere with the checker as its callback, collects the
 * objects the phantom reports (enter) and hands them out. The copy
 * constructor, operator= and the destructor are the implicit ones.
 */

struct CObject;

class COMMON_DEC SphereIntruderChecker : private PhySys::CObjectCB
{
protected:
	// (The shipped DLL's names are added / deleted, taking a CObject*;
	// PhySys::CObjectCB names its slots enter / leave.)
	void enter(const CObject* object) override
	{
		intruders.push_back(const_cast<CObject*>(object));
	}

	void leave(const CObject* object) override
	{
	}

public:
	SphereIntruderChecker()
	{
	}

	// The objects of 'system' inside the sphere.
	void check_sphere(unsigned int system, const Vector& center, float radius, std::list<CObject*>& objects);

	std::list<CObject*> intruders;		// what the phantom reported
};

#endif // SPHEREINTRUDERCHECKER_H
