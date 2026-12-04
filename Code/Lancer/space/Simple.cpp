#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/DamageList.h>
#include <Common/SubObjectID.h>

#include "nn/NeuroNet.h"
#include "space/GameObject.h"

/*
 * space/Simple.cpp
 *
 * The client's simple objects of space (Beam, Munition, Loot, EquippedObj
 * ... derive from Simple): in multiplayer the damage the server reports
 * sets the CSimple's hit points, and an object that goes drops them to 0.
 */

Simple::Simple(unsigned int kind) : GameObject(kind), listed(false)
{
}

void Simple::apply_damage(const DamageList* damage)
{
	if (SinglePlayer())
	{
		return;
	}

	for (const DamageEntry& entry : damage->damageEntries)
	{
		if (entry.subObj == SUBOBJ_ID_ROOT)
		{
			CSimple::cast(CBase::cobject())->set_hit_pts(entry.health);
		}
	}
}

void Simple::destroy(DestroyType type)
{
	CSimple::cast(CBase::cobject())->set_hit_pts(0.0f);
	GameObject::destroy(type);
}

unsigned int Simple::get_object_type()
{
	return CSimple::cast(CBase::cobject())->type;
}

void Simple::set_listed(unsigned int unused, int state)
{
	listed = state == 1;
	if (listed)
	{
		NeuroNet_Watch(this);
	}
	else
	{
		NeuroNet_Unwatch(this);
	}
}
