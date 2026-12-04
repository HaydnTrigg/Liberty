#include <stdlib.h>

#include <DACOM/DACOM.h>

#include "Archetype.h"
#include "CLoot.h"
#include "Common.h"
#include "IObjDB.h"
#include "PhySys.h"
#include "Universe.h"

/*
 * CLoot.cpp
 *
 * Loot floating in space: a crate or a loose piece of cargo.
 */

CLoot::CLoot(CObject::Class object_class) : CSimple(object_class), owner(0), idsName(0), contentsArch(nullptr), units(0),
	contentsHitPts(0.0f), ownerSafeTime(0.0f), canAiTractor(true), temporary(false), unknown100(0)
{
	type = 0x10000000;		// the object type of loot
}

// Loot with an owner is safe from the others for LOOT_OWNER_SAFE_TIME.
void CLoot::init(const CreateParms& parms)
{
	owner = parms.owner;
	if (owner != 0)
	{
		ownerSafeTime = LOOT_OWNER_SAFE_TIME;
	}
	idsName = parms.idsName;
	contentsArch = parms.contents;
	units = parms.units;
	contentsHitPts = parms.contentsHitPts;
	canAiTractor = parms.canAITractor;
	temporary = parms.temporary;
	CSimple::init(parms);
}

// The archetype's mass and a collision group named after the owner (after
// the loot itself when it has none; the id in base 24), then the launch
// velocity and the spin (in the object's frame). The physics may fail on
// bad data: that is reported.
void CLoot::init_physics(const Vector& velocity, const Vector& angular_velocity)
{
	PhySys::CreateParms parms;
	parms.unmoveable = false;
	parms.mass = archetype->mass;
	parms.system = get_object_database()->get_system()->get_id();
	_itoa(owner != 0 ? owner : id, parms.collisionGroup, 24);
	parms.animTechnique = 2;
	PhySys::BuildIVP_Real(this, parms);
	if (physical != nullptr)
	{
		PhySys::AddToVelocity(this, velocity);
		PhySys::AddToAngularVelocityOS(this, get_orientation().get_transpose() * angular_velocity);
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: CLoot::init_physics() failed for %s (containing %s). Verify 'DA_archeytpe' data! NOT ignorable.",
			__FILE__, __LINE__, get_archetype()->archID.get_string(), contentsArch->archID.get_string());
	}
}

// When the owner's safe time runs out the loot gets a collision group of its
// own (its id in base 24).
int CLoot::update(float delta, unsigned int flags)
{
	update_zones(delta, flags);
	if (ownerSafeTime > 0.0f)
	{
		ownerSafeTime -= delta;
		if (ownerSafeTime <= 0.0f)
		{
			char group[8];
			_itoa(id, group, 24);
			PhySys::SetCollisionGroup(this, group);
		}
	}
	return CSimple::update(delta, flags);
}

// The hit points of loot that is its own contents (a loose piece of
// equipment rather than a crate) are the contents' too.
void CLoot::set_hit_pts(float hit_pts)
{
	if (contentsArch->archID.id == get_archetype()->archID.id)
	{
		contentsHitPts = hit_pts;
	}
	CSimple::set_hit_pts(hit_pts);
}

// Its own name, else the contents'.
unsigned int CLoot::get_name() const
{
	if (idsName != 0)
	{
		return idsName;
	}
	return contentsArch->idsName;
}
