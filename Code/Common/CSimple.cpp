#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "Archetype.h"
#include "CRemotePhysicsController.h"
#include "CSimple.h"
#include "Common.h"
#include "IObjDB.h"
#include "PhySys.h"
#include "Universe.h"

/*
 * CSimple.cpp
 *
 * A CObject with an id, an owner, hit points and the star system it is in.
 */

CSimple::CSimple(Class object_class) : CObject(object_class), targetable(true), currentDamageZone(nullptr),
	zoneDamageScale(0.0f), objectDB(nullptr), id(0), ownerPlayer(0), hitPoints(0.0f), physicalCenter(0.0f, 0.0f, 0.0f),
	physicalRadius(-1.0f), type(0)
{
}

// Out of the collision state manager before the bases go.
CSimple::~CSimple()
{
	PhySys::SetCollisionState(this, false);
}

// The id, the star system, the owner and the hit points (-1: the archetype's;
// a negative value is reported and becomes 0.5, more than the archetype's is
// reported and cut down to it), then the position and orientation; the engine
// instance is updated and the object made physical with the velocities.
void CSimple::init(const CreateParms& parms)
{
	id = parms.id;
	connect(parms.objectDB);
	ownerPlayer = parms.ownerPlayer;
	if (parms.hitPts == -1.0f)
	{
		hitPoints = get_max_hit_pts();
	}
	else if (parms.hitPts < 0.0f)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: ARCH(%s) ID(0x%X) CSimple::init(): Negative init_hit_pts (%f)",
			__FILE__, __LINE__, get_archetype()->archID.get_string(), id, parms.hitPts);
		hitPoints = 0.5f;
	}
	else if (parms.hitPts > get_max_hit_pts())
	{
		const float max_hit_pts = archetype->hitPoints;
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: ARCH(%s) ID(0x%X) CSimple::init(): init_hit_pts (%f) greater than max (%f)",
			__FILE__, __LINE__, get_archetype()->archID.get_string(), id, parms.hitPts, max_hit_pts);
		hitPoints = max_hit_pts;
	}
	else
	{
		hitPoints = parms.hitPts;
	}
	set_position(parms.position);
	set_orientation(parms.orientation);
	DALib::Engine->update_instance(index, 0, 0.0f);
	init_physics(parms.velocity, parms.angularVelocity);
}

// The archetype's object type unless one is set.
void CSimple::open(Archetype::Root* root)
{
	CObject::open(root);
	if (type == 0)
	{
		type = archetype->type;
	}
}

// The zone of the star system the object is in that affects it (the zones
// with a drag, an interference or a damage) and how deep it is in it. On the
// server a player's ship is where its client last reported it, in no zone
// until it has reported.
void CSimple::update_zones(float, unsigned int)
{
	if (objectDB == nullptr)
	{
		zoneDamageScale = 0.0f;
		currentDamageZone = nullptr;
		return;
	}

	Vector position = get_position();
	if (IsMPServer() && ownerPlayer != 0)
	{
		CRemotePhysicsController* const remote = dynamic_cast<CRemotePhysicsController*>(controller);
		if (remote != nullptr)
		{
			if (remote->GetSampleCount() == 0)
			{
				currentDamageZone = nullptr;
				return;
			}
			position = remote->GetLatestUpdate();
		}
	}

	currentDamageZone = objectDB->get_system()->find_flight_zone(position);
	if (currentDamageZone != nullptr)
	{
		zoneDamageScale = currentDamageZone->get_immersion(position);
	}
	else
	{
		zoneDamageScale = 0.0f;
	}
}

// The zone's interference scaled by how deep the object is in it; at most 1.
float CSimple::get_scanner_interference() const
{
	float interference = 0.0f;
	if (currentDamageZone != nullptr)
	{
		const float zone_interference = currentDamageZone->get_interference();
		if (zone_interference > 0.0f)
		{
			interference = zone_interference * zoneDamageScale;
		}
	}
	return interference < 1.0f ? interference : 1.0f;
}

// Cached on first use.
float CSimple::get_physical_radius_r(Vector& center) const
{
	if (physicalRadius == -1.0f)
	{
		const_cast<CSimple*>(this)->cache_physical_props();
	}
	center = physicalCenter;
	return physicalRadius;
}

void CSimple::beam_object(const Vector& position, const Matrix& orientation, bool wake)
{
	CObject::beam_object(position, orientation, wake);
	cache_physical_props();
}

// The physics' radius while physical, else the engine instance's bounding
// sphere in the world.
void CSimple::cache_physical_props()
{
	if (physical != nullptr)
	{
		physicalRadius = PhySys::GetRadiusR(this, false, physicalCenter);
	}
	else
	{
		DALib::Engine->get_instance_bounding_sphere(index, 0, &physicalRadius, &physicalCenter);
		physicalCenter = transform.rotate_translate(physicalCenter);
	}
}

void CSimple::unmake_physical()
{
	CObject::unmake_physical();
}

unsigned int CSimple::get_name() const
{
	return archetype->idsName;
}

void CSimple::connect(IObjDB* database)
{
	objectDB = database;
}

// Only from the database it is connected to.
void CSimple::disconnect(IObjDB* database)
{
	if (objectDB == database)
	{
		objectDB = nullptr;
	}
}

float CSimple::get_max_hit_pts() const
{
	return archetype->hitPoints;
}

float CSimple::get_hit_pts() const
{
	return hitPoints;
}

void CSimple::set_hit_pts(float hit_pts)
{
	hitPoints = hit_pts;
}

float CSimple::get_relative_health() const
{
	return get_hit_pts() / get_max_hit_pts();
}

void CSimple::SetOwnerPlayer(unsigned int player)
{
	ownerPlayer = player;
}
