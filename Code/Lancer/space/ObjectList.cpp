#include <Common/MetaList.h>

#include "space/GameObject.h"
#include "space/ObjDB.h"
#include "space/ObjectList.h"

/*
 * space/ObjectList.cpp
 *
 * A list of the client's objects of space; the object database
 * (space/ObjDB.cpp) keeps one per kind of object.
 */

namespace
{
	// The object is among the objects to keep.
	bool IsKept(const MetaList<GameObject>* keep, const GameObject* object)
	{
		MetaNode<GameObject>* node = nullptr;
		while (keep->traverse(node))
		{
			if (node->data == object)
			{
				return true;
			}
		}
		return false;
	}
}

ObjectList::ObjectList() : count(0), head(nullptr), tail(nullptr)
{
}

GameObject* ObjectList::next(GameObject*& object)
{
	object = object == nullptr ? head : object->next;
	return object;
}

void ObjectList::add(GameObject* object)
{
	if (object == nullptr)
	{
		return;
	}

	object->prev = tail;
	if (tail != nullptr)
	{
		tail->next = object;
	}
	else
	{
		head = object;
	}
	tail = object;
	object->next = nullptr;
	count++;
}

void ObjectList::remove(GameObject* object)
{
	unlink(object);
}

void ObjectList::remove_all(const MetaList<GameObject>* keep, bool destroy)
{
	GameObject* object = head;
	while (object != nullptr)
	{
		GameObject* following = object->next;
		if (keep == nullptr || !IsKept(keep, object))
		{
			unlink(object);
			if (destroy)
			{
				delete object;
			}
		}
		object = following;
	}
}

void ObjectList::update(float dt)
{
	for (GameObject* object = head; object != nullptr; object = object->next)
	{
		object->update(dt);
	}
}

void ObjectList::remove_gone()
{
	GameObject* object = head;
	while (object != nullptr)
	{
		GameObject* following = object->next;
		if (object->is_vanished())
		{
			ObjDB_Remove(object);
			delete object;
		}
		object = following;
	}
}
