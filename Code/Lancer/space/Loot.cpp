#include <Common/Archetype.h>
#include <Common/CLoot.h>
#include <Common/CObject.h>
#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/DamageList.h>
#include <Common/SubObjectID.h>

#include "space/Explosion.h"
#include "space/Loot.h"
#include "space/ObjDB.h"
#include "space/Space.h"
#include "space/StarSys.h"

/*
 * space/Loot.cpp
 *
 * The client's loot: its CLoot made or found; the player's own loot moves
 * here, the others' (multiplayer) follow the server, whose damage reports
 * set the crate's hit points or its contents' (a unit lost when they run
 * out). The archetype's tractored explosion goes off when the loot is
 * tractored in.
 */

Loot::Loot() : Simple(OBJDB_LOOT), tractoredExplosion(nullptr)
{
}

Loot::~Loot()
{
	if (tractoredExplosion != nullptr)
	{
		Explosion_Release(tractoredExplosion);
	}
}

void Loot::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CLOOT_OBJECT, arch);
	CLoot::cast(CBase::cobject())->open(arch);
}

bool Loot::find_cobject(const unsigned int& id)
{
	CBase::cobject(CObject::Find(id, CObject::CLOOT_OBJECT));
	advise(true);
	return CBase::cobject() != nullptr;
}

void Loot::on_created()
{
	GameObject::on_created();

	const Archetype::Equipment* arch = static_cast<const Archetype::Equipment*>(CLoot::cast(CBase::cobject())->get_archetype());
	const ID_String& name = arch->tractoredExplosion;
	if (!name.IsEmpty())
	{
		tractoredExplosion = Archetype::GetExplosion(name);
		if (tractoredExplosion != nullptr)
		{
			Explosion_AddRef(tractoredExplosion);
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Archtype(%s) tractored_explosion(%s) not found.",
				__FILE__, __LINE__, cobj->get_archetype()->archID.get_string(), name.get_string());
		}
	}

	zone = StarSys_FindZone(get_position(), &zoneImmersion, nullptr);
}

void Loot::update(float dt)
{
	GameObject::update(dt);

	if (owner_player() == Space_GetClientID())
	{
		CLoot::cast(CBase::cobject())->update(dt, CObject::UPDATE_DEFAULT);
	}
	else if (!SinglePlayer())
	{
		CLoot::cast(CBase::cobject())->update(dt, CObject::UPDATE_DUMB);
	}
}

void Loot::apply_damage(const DamageList* damage)
{
	if (SinglePlayer())
	{
		return;
	}

	CLoot* loot = CLoot::cast(CBase::cobject());
	for (const DamageEntry& entry : damage->damageEntries)
	{
		if (entry.subObj == SUBOBJ_ID_ROOT)
		{
			loot->set_hit_pts(entry.health);
		}
		else if (entry.health > 0.0f)
		{
			loot->set_contents_hit_pts(entry.health);
		}
		else
		{
			// The contents ran out of hit points: one unit lost, the next
			// one whole.
			loot->set_units(loot->get_units() - 1);
			loot->set_contents_hit_pts(loot->contents_arch()->hitPoints);
		}
	}
}

void Loot::destroy(DestroyType type)
{
	if (type != TRACTORED)
	{
		Simple::destroy(type);
	}
	else if (tractoredExplosion != nullptr)
	{
		actions.add(Explosion_CreateAction(tractoredExplosion, this, get_position()));
	}
	else
	{
		set_vanished(true);
	}
}
