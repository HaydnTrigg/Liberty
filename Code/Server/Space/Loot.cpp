#include <vector>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include <Common/Archetype.h>
#include <Common/CFLIDMaker.h>
#include <Common/CLoot.h>
#include <Common/IObjDB.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/Loot.h"
#include "Space/ProjectileLaunch.h"
#include "Space/SpaceDefs.h"
#include "Space/SpaceMessages.h"

/*
 * Loot.cpp
 *
 * The server's object of loot: it vanishes when no player came near for a
 * while, its commodity decays, a crate that is shot open explodes and drops
 * what it holds.
 */

namespace
{
	// How often the loot looks for player ships, and the speed of what a
	// crate drops.
	const float LOOT_CHECK_TIME = 3.0f;
	const float LOOT_DROP_SPEED = 10.0f;

	// The most loot objects a crate drops.
	const int MAX_DROPPED = 5;
}

unsigned int Loot::get_object_type() const
{
	return OBJ_LOOT;
}

bool Loot::instantiate_cobject(Archetype::Root* archetype)
{
	cobj = CObject::Alloc(CObject::CLOOT_OBJECT);
	cobj->open(archetype);
	advise(true);
	archetype->create_instance(cobj);
	DALib::Engine->update_instance(cobj->index, 0, 0.0f);
	return get_index() != -1;
}

bool Loot::set_cobject(const unsigned int&)
{
	return false;
}

bool Loot::update(float delta)
{
	if (!GameObject::update(delta))
	{
		return false;
	}

	cobj->update(delta, csimple()->GetOwnerPlayer() == 0 ? CObject::UPDATE_DEFAULT : CObject::UPDATE_DUMB);
	update_decay(delta);
	if (is_dead())
	{
		return false;
	}

	// Loot no player came near for a while vanishes (not mission loot, which
	// is invulnerable).
	if (!is_invulnerable())
	{
		checkTimer += delta;
		lifeLeft -= delta;
		if (checkTimer > LOOT_CHECK_TIME)
		{
			const float radiusSq = LOOT_UNSEEN_RADIUS * LOOT_UNSEEN_RADIUS;
			IObjDB::Iterator it = { nullptr, nullptr, OBJ_SHIPS };
			for (IObjRW* object = starSystem->traverse(it); object != nullptr; object = starSystem->traverse(it))
			{
				if (object->is_player() && (object->get_position() - get_position()).magnitude_squared() < radiusSq)
				{
					lifeLeft = LOOT_UNSEEN_LIFE_TIME;
				}
			}

			if (lifeLeft < 0.0f)
			{
				object_destroyed(VANISH, get_id());
			}
			else
			{
				checkTimer = 0.0f;
			}
		}
	}
	return !is_dead();
}

bool Loot::object_destroyed(DestroyType type, unsigned int killer)
{
	ObjectDestroyedMessage message;
	message.object = get_id();
	message.killer = killer;
	message.system = starSystem->get_id();
	message.type = type;
	message.ownerPlayer = 0;
	message.position = get_position();
	SendControllerMessage(CONTROLLER_MSG_OBJECT_DESTROYED, &message);

	GameObject::object_destroyed(type, killer);
	if (type == FUSE)
	{
		explode();
		drop_contents();
	}
	return true;
}

void Loot::apply_damage_list(DamageList& damage)
{
	if (in_damage_callback())
	{
		SERVER_ERROR("ID(0x%X) Arch(%s): Tried to apply damage of type %s within another damage callback.", get_id(),
			cobj->get_archetype()->archID.get_string(), DamageList::DmgCauseToString(damage.get_cause()));
	}

	set_damage_callback(true);

	if (!damage.damageEntries.empty())
	{
		// The other entries are the contents': a part that is destroyed is
		// one unit less.
		CLoot* loot = CObjectCast<CLoot>(cobj);
		for (const DamageEntry& entry : damage.damageEntries)
		{
			if (entry.subObj == SUBOBJ_ID_ROOT)
			{
				apply_damage_entry(entry);
			}
			else if (entry.health > 0.0f)
			{
				loot->set_contents_hit_pts(entry.health);
			}
			else
			{
				loot->set_units(loot->get_units() - 1);
				loot->set_contents_hit_pts(loot->contents_arch()->hitPoints);
			}
		}
		starSystem->damage_applied(this, damage);
	}

	if (damage.is_destroyed() && !ignores_damage(damage) && !is_dead())
	{
		object_destroyed(FUSE, damage.get_inflictor_id());
	}

	set_damage_callback(false);
}

bool Loot::update_decay(float delta)
{
	CLoot* loot = CObjectCast<CLoot>(cobj);
	const Archetype::Equipment* contents = loot->contents_arch();
	if (contents->get_class_type() != Archetype::COMMODITY)
	{
		return true;
	}

	const float loss = static_cast<const Archetype::Commodity*>(contents)->get_decay_per_second() * delta;
	if (loss <= 0.0f)
	{
		return true;
	}

	decay += loss;
	if (decay > contents->hitPoints)
	{
		// The last unit is gone with the loot.
		if (loot->get_units() == 1)
		{
			object_destroyed(FUSE, get_id());
			return false;
		}

		{
			DamageList damage;
			damage.set_cause(DC_DECAY);
			damage.add_damage_entry(SUBOBJ_ID_POWER, 0.0f, DamageEntry::SOF_ALIVE);
			apply_damage_list(damage);
		}
		decay -= contents->hitPoints;
	}
	return true;
}

void Loot::explode()
{
	const Archetype::Root* archetype = cobj->get_archetype();
	if (archetype->explosionArch.IsEmpty())
	{
		return;
	}

	const Archetype::Explosion* explosion = Archetype::GetExplosion(archetype->explosionArch);
	if (IsDamagingExplosion(explosion))
	{
		ExplosionDamageEvent event;
		event.projectileID = get_id();
		event.cause = DC_EXPLOSION;
		event.position = get_position();
		event.explosion = explosion;
		starSystem->explosion(event);
	}
}

void Loot::drop_contents()
{
	// A crate holding more than one container's worth: the rest becomes new
	// loot around it (at most five more).
	CLoot* loot = CObjectCast<CLoot>(cobj);
	if (loot->get_archetype()->get_class_type() != Archetype::CARGO_POD)
	{
		return;
	}

	unsigned int units = loot->get_units();
	const unsigned int perLoot = loot->contents_arch()->unitsPerContainer;
	if (units <= perLoot)
	{
		return;
	}

	std::vector<LootLaunch> drops;
	CFLIDMaker* ids = CFLIDMaker::GetInstance();
	for (int count = 0; units > 0 && count < MAX_DROPPED; count++)
	{
		LootLaunch& launch = drops.emplace_back();
		launch.id = ids->AllocateObjectID();
		launch.contents = loot->contents_arch();
		launch.contentsHitPts = loot->get_contents_hit_pts();
		launch.units = units > perLoot ? perLoot : units;
		launch.crate = launch.contents->get_loot_appearance();
		launch.hitPts = launch.crate->hitPoints;
		launch.position = get_position();
		launch.orientation = get_orientation();

		launch.velocity = get_velocity();
		const double speed = RandomFraction();
		launch.velocity += random_on_unit_sphere() * static_cast<float>(speed + speed) * LOOT_DROP_SPEED;

		const Vector spinI = launch.orientation.get_i() * static_cast<float>(RandomFraction() * 0.8 - 0.4);
		launch.angularVelocity = launch.orientation.get_k() * static_cast<float>(RandomFraction() * 0.8 - 0.4) + spinI;

		units -= launch.units;
	}

	if (!drops.empty())
	{
		starSystem->create_loot(get_id(), LOOT_DROPPED, drops.data(), static_cast<unsigned int>(drops.size()));
	}
}
