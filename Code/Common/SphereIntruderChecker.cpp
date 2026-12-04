#include <list>

#include "PhySys.h"
#include "SphereIntruderChecker.h"

/*
 * SphereIntruderChecker.cpp
 *
 * The objects inside a sphere of a system.
 */

// A phantom of the radius is made at the position, its collision state
// switched on and destroyed again; meanwhile it reports the objects inside
// (enter). Adjacent repeats are removed (the list is not sorted first) and the
// result goes to the caller's list.
void SphereIntruderChecker::check_sphere(unsigned int system, const Vector& center, float radius, std::list<CObject*>& objects)
{
	intruders.clear();

	PhySys::PhantomParms parms;
	parms.system = system;
	parms.position = center;
	parms.callback = this;
	void* phantom;
	PhySys::CreatePhantom(parms, radius, phantom);
	PhySys::SetCollisionStatePhantom(phantom, true);
	PhySys::DestroyPhantom(phantom);

	intruders.unique();
	objects = intruders;
}
