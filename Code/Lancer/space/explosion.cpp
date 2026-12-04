#include <stdlib.h>
#include <string.h>

#include <vector>

#include <Common/Archetype.h>
#include <Common/CObject.h>
#include <Common/Common.h>
#include <Common/ExplosionArch.h>
#include <Common/IAction.h>
#include <Common/PhySys.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "cmn/EffectArch.h"
#include "cmn/ShapeDB.h"
#include "space/CreateEffect.h"
#include "space/Debris.h"
#include "space/Explosion.h"
#include "space/GameObject.h"
#include "space/HUD_DamageIndicator.h"
#include "space/ObjDB.h"
#include "space/Space.h"
#include "space/SpaceMath.h"
#include "space/StarSys.h"

/*
 * space/explosion.cpp
 *
 * An object's explosion (Archetype::Explosion, Common.dll's [Explosion]
 * sections) as the client plays it: an action of the object's ActionDB that
 * pushes the player's ship and the loose objects away when it goes off,
 * shows the player's damage indicator, plays the explosion's effects at
 * their times, throws out the innards (debris objects of the
 * innards_debris_object archetypes) and, at the end of its lifetime, removes
 * the object or breaks it up into debris: its parts (num_child_pieces of
 * them) detached and sent flying. The effects' and the debris objects'
 * archetypes are held while an object has the explosion.
 */

// A random number from 0 to n - 1.
static inline int RandInt(int n)
{
	return rand() * n / 32768;
}

// A debris type picked at random by the types' weights (none, or unknown:
// the default).
static DebrisArch* PickDebrisType(const std::vector<Archetype::Explosion::Debris>& types)
{
	const float r = static_cast<float>(frand());
	float sum = 0.0f;
	int index = -1;
	const int count = static_cast<int>(types.size());

	for (int i = 0; i < count; i++)
	{
		sum += types[i].count;
		if (r < sum)
		{
			index = i;
			break;
		}
	}

	if (index == -1)
	{
		return Debris_DefaultArch();
	}

	DebrisArch* arch = Debris_FindArch(types[index].type.id);
	if (!arch)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Exploding: Couldn't find debris_type[%s]. using default.",
			__FILE__, __LINE__, types[index].type.get_string());
		return Debris_DefaultArch();
	}
	return arch;
}

// An explosion going off: made with the object and the place, played by the
// object's ActionDB until its lifetime runs out.
class Action_Explode : public IAction
{
public:
	Action_Explode(Archetype::Explosion* arch, GameObject* obj, const Vector& pos)
		: explosion(arch), object(obj), position(pos), lifetime(0.0f), elapsed(-1.0f), lastElapsed(-1.0f)
	{
		lifetime = RandRange(explosion->lifetimeMin, explosion->lifetimeMax);
		go_off();
	}

	// One frame: its effects and innards when they are due; at the end the
	// object removed ("shatter", "disappear") and broken up ("shatter").
	// False: over.
	bool update(float dt) override;

private:
	// The push, the player's damage indicator shown if the ship is in reach,
	// the first frame played.
	void go_off();

	// The player's ship and the loose objects pushed.
	void push_all();

	// Whether something of the explosion at the time is due this frame (a
	// time below 0: the end of the lifetime).
	bool due(float time) const
	{
		if (time >= 0.0f)
		{
			return lastElapsed < time && elapsed >= time;
		}
		return lifetime <= 0.0f && (lastElapsed == -1.0f || elapsed - lastElapsed + lifetime > 0.0f);
	}

	void push(GameObject* target);
	void break_up();
	void detach_parts(INSTANCE_INDEX index, unsigned int max, std::vector<CObject*>& parts);
	void throw_innards();

	Archetype::Explosion* explosion;
	GameObject* object;				// the object that explodes
	Vector position;				// where
	float lifetime;					// the time left
	float elapsed;					// the time since it went off (-1: not updated yet)
	float lastElapsed;				// the same, the update before
};

void Explosion_AddRef(Archetype::Explosion* explosion)
{
	if (!explosion)
	{
		return;
	}

	for (const Archetype::Explosion::Effect& effect : explosion->effects)
	{
		if (EffectArch* arch = EffectArch_Find(effect.effect.id))
		{
			arch->AddRef(true);
		}
	}
	for (const ID_String& name : explosion->innardsDebrisObjects)
	{
		if (Archetype::Root* root = Archetype::GetSimple(name.id))
		{
			root->load();
		}
	}
}

void Explosion_Release(Archetype::Explosion* explosion)
{
	if (!explosion)
	{
		return;
	}

	for (const Archetype::Explosion::Effect& effect : explosion->effects)
	{
		if (EffectArch* arch = EffectArch_Find(effect.effect.id))
		{
			arch->Release();
		}
	}
	for (const ID_String& name : explosion->innardsDebrisObjects)
	{
		if (Archetype::Root* root = Archetype::GetSimple(name.id))
		{
			root->Release();
		}
	}
}

IAction* Explosion_CreateAction(Archetype::Explosion* explosion, GameObject* object, const Vector& position)
{
	return new Action_Explode(explosion, object, position);
}

void Action_Explode::push_all()
{
	if (explosion->impulse <= 0.0f)
	{
		return;
	}

	GameObject* player = Space_GetPlayer();
	if (player && player->get_id() != object->get_id())
	{
		push(player);
	}

	for (GameObject* other = ObjDB_First(OBJDB_OBJECT); other; other = other->next)
	{
		push(other);
	}
	for (GameObject* other = ObjDB_First(OBJDB_DYNAMIC_ASTEROID); other; other = other->next)
	{
		push(other);
	}
}

void Action_Explode::go_off()
{
	push_all();

	if (explosion->hullDamage > 0.0f || explosion->energyDamage > 0.0f)
	{
		GameObject* player = Space_GetPlayer();
		if (player && player->get_id() != object->get_id())
		{
			float radius;
			Vector center;
			player->get_physical_radius(radius, center);

			const float reach = radius + explosion->radius;
			if ((position - center).magnitude_squared() < reach * reach && damageIndicator)
			{
				damageIndicator->add_explosion(position, explosion->radius);
			}
		}
	}

	update(0.0f);
}

bool Action_Explode::update(float dt)
{
	if (object->is_vanished())
	{
		return false;
	}

	lastElapsed = elapsed;
	if (elapsed == -1.0f)
	{
		elapsed = dt;
	}
	else
	{
		elapsed += dt;
	}
	lifetime -= dt;

	for (const Archetype::Explosion::Effect& effect : explosion->effects)
	{
		if (due(effect.time))
		{
			const Transform transform(object->get_orientation(), position);
			basicEffectFactory.create(effect.effect, transform, object->get_velocity(), nullptr);
		}
	}

	if (explosion->innardsDebrisNum > 0.0f && due(explosion->innardsDebrisStartTime))
	{
		throw_innards();
	}

	if (due(-1.0f))
	{
		// process: 0 "shatter", 1 "disappear", 2 "none"
		if (explosion->process != 2)
		{
			object->set_vanished(true);
		}
		if (explosion->process == 0)
		{
			break_up();
		}
	}

	return lifetime > 0.0f;
}

void Action_Explode::push(GameObject* target)
{
	CObject* cobj = CObject::cast(target);
	const Vector center = cobj->get_center_of_mass();

	if ((center - position).magnitude_squared() < explosion->radius * explosion->radius)
	{
		Vector direction = center - position;
		if (direction.magnitude_squared() != 0.0f)
		{
			direction.normalize();
		}
		else
		{
			direction = random_on_unit_sphere();
		}
		direction *= explosion->impulse;
		cobj->add_impulse(direction, position);
	}
}

void Action_Explode::break_up()
{
	std::vector<CObject*> parts;
	detach_parts(object->get_index(), explosion->numChildPieces, parts);

	for (CObject* part : parts)
	{
		if (part->hierarchy_radius() <= 0.0f)
		{
			part->Release();
			continue;
		}

		DebrisArch* type = PickDebrisType(explosion->debris);
		if (!type)
		{
			continue;
		}

		if (!part->physical)
		{
			PhySys::CreateParms parms;
			parms.mass = part->hierarchy_radius() * 200.0f;
			parms.system = StarSys_GetSystem();
			strcpy(parms.collisionGroup, PhySys::GetCollisionGroup(CObject::cast(object)));
			PhySys::BuildIVP_Sphere(part, static_cast<float>(part->hierarchy_radius() * 0.65), parms);
		}
		Debris_Create(part, type);

		// Sent flying away from the object's centre (a random direction when
		// the part sits on it), with the object's velocity and a spin.
		const Vector center = object->get_center_of_mass();
		const Vector velocity = object->get_velocity();
		Vector direction = PhySys::GetCenterOfMass(part) - center;
		if (direction.magnitude() < 0.0001)
		{
			direction = random_on_unit_sphere();
		}
		const float impulse = explosion->debrisImpulse;
		direction *= impulse / direction.magnitude();
		direction += random_inside_sphere(impulse * 0.25f);
		PhySys::AddToVelocity(part, velocity);
		part->add_impulse(direction);
		PhySys::AddToAngularVelocityOS(part, random_inside_sphere(2.0f));
	}
}

void Action_Explode::detach_parts(INSTANCE_INDEX index, unsigned int max, std::vector<CObject*>& parts)
{
	// The children first: each call detaches the leaves below a child, the
	// childless child last.
	INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(index, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
	if (child != INVALID_INSTANCE_INDEX)
	{
		while (child != INVALID_INSTANCE_INDEX)
		{
			detach_parts(child, max, parts);
			child = DALib::Engine->get_instance_child_next(index, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		}
		return;
	}

	const INSTANCE_INDEX parent = DALib::Engine->get_instance_parent(index);
	if (parent == INVALID_INSTANCE_INDEX)
	{
		return;
	}

	CObject* part = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(index));
	CObject* parentObject = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(parent));

	DALib::Engine->destroy_joint(parent, index);
	if (part == parentObject)
	{
		// A part of the same object: a Common.dll object of its own.
		if (parts.size() < max)
		{
			part = CObject::Alloc(CObject::COBJECT_MASK);
			DALib::Engine->set_instance_handler(index, part);
			part->open(parentObject->get_archetype());
			parts.push_back(part);
		}
		else
		{
			DALib::Engine->destroy_instance(index);
		}
	}
	else if (parts.size() < max)
	{
		// Another object: detached from the parent's physics, or none.
		if (part->animTechnique == CObject::ANIM_ATTACHED)
		{
			PhySys::DetachParms parms;
			parms.mass = part->hierarchy_radius() * 200.0f;
			PhySys::Detach(part, parms);
			part->enable_collisions_r(true);
		}
		else
		{
			PhySys::DeactivatePhysics(part);
		}
		parts.push_back(part);
	}
	else
	{
		part->Release();
	}
}

void Action_Explode::throw_innards()
{
	float radius = CObject::cast(object)->hierarchy_radius();
	if (explosion->innardsDebrisRadius > 0.0f)
	{
		radius = explosion->innardsDebrisRadius;
	}

	const int count = static_cast<int>(explosion->innardsDebrisObjects.size());
	if (count <= 0)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
			"%s(%d) : *** ERROR: [Explosion] %s has innards_debris_num = %g, but has no 'innards_debris_object =' entries",
			__FILE__, __LINE__, explosion->id.get_string(), static_cast<double>(explosion->innardsDebrisNum));
		return;
	}

	for (int i = 0; i < explosion->innardsDebrisNum; i++)
	{
		const ID_String& name = explosion->innardsDebrisObjects[RandInt(count)];
		const Vector offset = random_inside_sphere(radius);
		const Vector pos = offset + position;
		Archetype::Root* arch = Archetype::GetSimple(Archetype::GetSimpleID(name));
		DebrisArch* type = PickDebrisType(explosion->debris);
		if (!type)
		{
			continue;
		}

		CObject* debris = CObject::cast(Debris_Create(arch, type, pos));
		PhySys::SetCollisionGroup(debris, PhySys::GetCollisionGroup(CObject::cast(object)));
		ShapeDB_HookUpInstanceMaterials(debris->index);

		// Outwards with up to twice the debris impulse, plus the object's
		// velocity, and a spin.
		Vector velocity = offset;
		velocity.resize(static_cast<float>(frand() * (explosion->debrisImpulse * 2.0f)));
		velocity += object->get_velocity();
		PhySys::AddToVelocity(debris, velocity);
		PhySys::AddToAngularVelocityOS(debris, random_inside_sphere(5.0f));
	}
}
