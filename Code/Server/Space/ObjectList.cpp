#include <x86math/3dMath.h>

#include "ObjectList.h"
#include "ServerInternal.h"
#include "Space/GameObject.h"
#include <SysDB.h>

/*
 * ObjectList.cpp
 *
 * The lists of the objects of a star system: lookups and the update.
 */

MetaNode<GameObject>* ObjectList::find(unsigned int id)
{
	MetaNode<GameObject>* node = nullptr;
	while (traverse(node))
	{
		if (node->data->get_id() == id)
		{
			break;
		}
	}
	return node;
}

void ObjectList::update(float delta, ObjectList& dead)
{
	MetaNode<GameObject>* node = nullptr;
	while (traverse(node))
	{
		if (!node->data->update(delta))
		{
			// Done: into the dead list (remove steps back, so the walk
			// goes on with the next node).
			GameObject* object = node->data;
			remove(node);
			dead.add(object);
		}
	}
}

unsigned int ObjectList::find(unsigned int* ids, unsigned int max_ids, const Vector& position, float radius, unsigned int types)
{
	const float radiusSq = radius * radius;
	unsigned int count = 0;
	MetaNode<GameObject>* node = nullptr;
	while (count < max_ids && traverse(node))
	{
		GameObject* object = node->data;
		CSimple* simple = CObjectCast<CSimple>(object);
		if (simple == nullptr || (simple->get_type() & types) == 0)
		{
			continue;
		}

		// When ships are asked for, dead objects are left out.
		if ((types & OBJ_SHIPS) != 0 && object->is_dead())
		{
			continue;
		}

		if (radius < 0.0 || (position - simple->get_position()).magnitude_squared() <= radiusSq)
		{
			ids[count++] = simple->get_id();
		}
	}
	return count;
}

unsigned int ObjectList::count(unsigned int types)
{
	unsigned int n = 0;
	MetaNode<GameObject>* node = nullptr;
	while (traverse(node))
	{
		if ((node->data->get_object_type() & types) != 0)
		{
			n++;
		}
	}
	return n;
}

void ObjectList::add(GameObject* object)
{
	assert(object->cobj && "adding a null cobject to ObjectList");

	auto id = object->get_id();
	if (id)
	{
		if (id & SysDB::solarHashConst)
		{
			SysDB::globalSolarMap[id] = object;
		}
		else
		{
			SysDB::globalNonSolarMap[id] = object;
		}
	}
	append(object);
}