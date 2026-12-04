#include <math.h>
#include <stdlib.h>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include <Common/Archetype.h>
#include <Common/CSolar.h>
#include <Common/IBehaviorManager.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/Solar.h"
#include "Space/SpaceMessages.h"

/*
 * Solar.cpp
 *
 * The server's object of a solar: the hits of an indestructible solar, and
 * where a ship comes out of a jump gate, hole or airlock.
 */

namespace
{
	// An indestructible solar's hull was hit: the controllers and its AI are
	// told (no damage, full health).
	void ReportHit(Solar* solar, const DamageList& damage)
	{
		DamageMessage message;
		message.system = solar->starSystem->get_id();
		message.inflictor = damage.get_inflictor_id();
		message.object = solar->get_id();
		message.cause = damage.get_cause();
		message.relativeHealth = 1.0f;
		SendControllerMessage(CONTROLLER_MSG_DAMAGE, &message);

		IBehaviorManager* behavior = solar->ceqobj()->get_behavior_interface();
		if (behavior != nullptr)
		{
			DamageNotice notice = {};
			notice.system = message.system;
			notice.inflictor = message.inflictor;
			notice.object = message.object;
			notice.cause = message.cause;
			notice.relativeHealth = message.relativeHealth;

			IBehaviorManager::Message hit;
			hit.type = 0;
			hit.data = &notice;
			behavior->receive(hit);
		}
	}

	bool IsDestructible(const Solar* solar)
	{
		return CObjectCast<CSolar>(solar->cobj)->destructible;
	}
}

Solar::Solar()
{
}

Solar::~Solar()
{
	kill();
}

bool Solar::attach_cobject(CSolar* solar)
{
	cobj = solar;
	solar->AddRef();
	advise(true);
	return cobj != nullptr;
}

bool Solar::instantiate_cobject(Archetype::Root* archetype)
{
	cobj = CObject::Alloc(CObject::CSOLAR_OBJECT);
	archetype->create_instance(cobj);
	DALib::Engine->update_instance(cobj->index, 0, 0.0f);
	cobj->open(archetype);
	advise(true);
	return cobj != nullptr;
}

bool Solar::set_cobject(const unsigned int&)
{
	return false;
}

bool Solar::update(float delta)
{
	if (!EqObj::update(delta))
	{
		return false;
	}

	CObjectCast<CSolar>(cobj)->update(delta, CObject::UPDATE_DEFAULT);
	return true;
}

bool Solar::object_destroyed(DestroyType type, unsigned int killer)
{
	if (!EqObj::object_destroyed(type, killer))
	{
		return false;
	}
	starSystem->remove_solar(this);
	return true;
}

void Solar::process_damage_hit(const DamageHit& hit, DamageList& damage)
{
	if (IsDestructible(this) || hit.subObj != SUBOBJ_ID_ROOT)
	{
		EqObj::process_damage_hit(hit, damage);
	}
}

void Solar::process_munition_impact(const MunitionImpact& impact, DamageList& damage)
{
	if (IsDestructible(this) || impact.subObj != SUBOBJ_ID_ROOT)
	{
		EqObj::process_munition_impact(impact, damage);
		return;
	}

	// The hull of an indestructible solar: the shields still take the
	// energy.
	ReportHit(this, damage);
	damage_energy(impact.munition->energyDamage, damage);
}

void Solar::process_explosion_damage_hull(const ExplosionDamageEvent& explosion, DamageList& damage)
{
	if (IsDestructible(this))
	{
		EqObj::process_explosion_damage_hull(explosion, damage);
		return;
	}
	ReportHit(this, damage);
}

void Solar::get_arrival_point(GameObject*, Vector& position, Matrix& orientation)
{
	const unsigned int type = get_object_type();
	if ((type & OBJ_JUMP_GATE) != 0 || (type & OBJ_JUMP_HOLE) != 0)
	{
		const Transform& transform = get_transform();
		const float angle = static_cast<float>(rand() * (1.0f / 32768.0f) * (2.0 * PI));
		const Vector offset(static_cast<float>(cos(angle) * 500.0), static_cast<float>(sin(angle) * 500.0), -350.0f);
		position = transform * offset;
		orientation = transform;
	}
	else if ((type & OBJ_AIRLOCK_GATE) != 0)
	{
		position = get_position();
		orientation = get_orientation();
		orientation.y_rotate_left(PI);
	}
	else
	{
		SERVER_ERROR("%s", "Invalid type in ChooseSystemArrivalLocation()");
		position = Vector(35000.0f, 0.0f, 35000.0f);
		orientation.set_identity();
	}
}
