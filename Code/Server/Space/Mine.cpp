#include <float.h>

#include <algorithm>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include <Common/Archetype.h>
#include <Common/CMine.h>
#include <Common/PhySys.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/Mine.h"

/*
 * Mine.cpp
 *
 * The server's object of a mine.
 */

namespace
{
	// What a seeking mine goes for: the ships and the solars but suns,
	// planets and moons.
	const unsigned int MINE_TARGETS = 0x7FFDF8;
}

Mine::Mine() : phantom(nullptr), intruders(0), seeking(false), target(0.0f, 0.0f, 0.0f), timer(FLT_MAX), triggered(false),
	killer(0)
{
}

Mine::~Mine()
{
	PhySys::DestroyPhantom(phantom);
	phantom = nullptr;
}

const Archetype::Mine* Mine::mine_arch() const
{
	return static_cast<const Archetype::Mine*>(cobj->get_archetype());
}

unsigned int Mine::get_object_type() const
{
	return OBJ_MINE;
}

bool Mine::instantiate_cobject(Archetype::Root* archetype)
{
	cobj = CObject::Alloc(CObject::CMINE_OBJECT);
	archetype->create_instance(cobj);
	DALib::Engine->update_instance(cobj->index, 0, 0.0f);
	cobj->open(archetype);
	advise(true);
	return get_index() != -1;
}

bool Mine::set_cobject(const unsigned int&)
{
	return false;
}

void Mine::start()
{
	// A seeking mine drives itself; its phantom is the seeker distance. As
	// shipped: a mine with only a detonation distance gets a phantom of its
	// seeker distance as well, which is none - it is never set off by
	// what comes near.
	float radius;
	if (mine_arch()->seekDist > 0.0f)
	{
		radius = mine_arch()->seekDist;
		PhySys::Controller::Register(this, cobj);
	}
	else if (mine_arch()->detonationDist > 0.0f)
	{
		radius = mine_arch()->seekDist;
	}
	else
	{
		return;
	}

	if (radius != 0.0f)
	{
		PhySys::PhantomParms parms;
		parms.system = starSystem->get_id();
		parms.position = get_position();
		parms.callback = this;
		parms.fullCollision = true;
		PhySys::CreatePhantom(parms, radius, phantom);
		PhySys::AttachPhantom(cobj, phantom);
	}
}

bool Mine::update(float delta)
{
	if (!GameObject::update(delta))
	{
		return false;
	}

	CMine* mine = CObjectCast<CMine>(cobj);
	mine->update(delta, CObject::UPDATE_DEFAULT);
	if (!mine->is_alive())
	{
		object_destroyed(VANISH, 0);
		return !is_dead();
	}

	if (!PhySys::GetCollisionStatePhantom(phantom))
	{
		PhySys::SetCollisionStatePhantom(phantom, true);
	}

	if (intruders == 0)
	{
		seeking = false;
		target.zero();
		if (triggered)
		{
			object_destroyed(FUSE, killer);
		}
		return !is_dead();
	}

	// The closest ship (not the owner's while the owner is safe): the mine
	// explodes within its detonation distance, else it seeks.
	unsigned int owner = 0;
	if (mine->is_owner_safe())
	{
		owner = mine->get_owner();
	}

	CSimple* closest = nullptr;
	PhySys::GetClosestPhantomIntruderPos(phantom, MINE_TARGETS, owner, closest, target);
	if (closest == nullptr)
	{
		seeking = false;
		target.zero();
	}
	else if ((target - get_position()).magnitude_squared() < mine_arch()->detonationDist * mine_arch()->detonationDist)
	{
		object_destroyed(FUSE, closest->get_id());
	}
	else
	{
		wakeup();
		seeking = true;
		timer += delta;
		if (timer > 1.0f)
		{
			timer = 0.0f;
		}
	}
	return !is_dead();
}

bool Mine::object_destroyed(DestroyType type, unsigned int killer_id)
{
	GameObject::object_destroyed(type, killer_id);

	const Archetype::Root* archetype = cobj->get_archetype();
	if (type == FUSE && !archetype->explosionArch.IsEmpty())
	{
		const Archetype::Explosion* explosion = Archetype::GetExplosion(archetype->explosionArch);
		if (IsDamagingExplosion(explosion))
		{
			ExplosionDamageEvent event;
			event.projectileID = get_id();
			event.attackerID = CObjectCast<CMine>(cobj)->get_owner();
			event.cause = DC_MINE;
			event.position = get_position();
			event.explosion = explosion;
			starSystem->explosion(event);
		}
	}
	return true;
}

void Mine::process_damage_hit(const DamageHit&, DamageList& damage)
{
	damage.set_destroyed(true);
}

void Mine::process_munition_impact(const MunitionImpact&, DamageList& damage)
{
	damage.set_destroyed(true);
}

void Mine::enter(const CObject* object)
{
	CSimple* root = CObjectCast<CSimple>(GetRoot(object));
	if (mine_arch()->seekDist > 0.0f)
	{
		// A seeking mine counts what is in its phantom.
		if (root != nullptr)
		{
			intruders++;
		}
		return;
	}

	// Any other is set off by what is not its owner's, or by its owner's
	// once the owner is no longer safe.
	if (root != nullptr)
	{
		CMine* mine = CObjectCast<CMine>(cobj);
		if (root->get_id() != mine->get_owner() || !mine->is_owner_safe())
		{
			triggered = true;
			killer = root->get_id();
		}
	}
}

void Mine::leave(const CObject* object)
{
	if (mine_arch()->seekDist > 0.0f && CObjectCast<CSimple>(GetRoot(object)) != nullptr)
	{
		intruders--;
	}
}

void Mine::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if (!seeking)
	{
		return;
	}

	// Towards the target, up to the archetype's top speed (and its
	// acceleration), against the drag.
	const Vector velocity = get_velocity();
	Vector direction = target - get_position();
	direction.normalize();
	const float speed = dot_product(direction, velocity);
	const float missing = mine_arch()->topSpeed - speed;
	if (missing <= 0.0f)
	{
		return;
	}

	float accel = (std::min)(missing, mine_arch()->topSpeed);
	if (mine_arch()->acceleration != -1.0f)
	{
		accel = (std::min)(accel, mine_arch()->acceleration * event->delta_time);
	}

	const float drag = mine_arch()->linearDrag / mine_arch()->mass;
	const float push = drag * event->delta_time * (accel + speed) + accel;
	IVP_U_Float_Point& coreVelocity = cobj->physical->physical_core->speed;
	coreVelocity.k[0] += direction.x * push;
	coreVelocity.k[1] += direction.y * push;
	coreVelocity.k[2] += direction.z * push;
}
