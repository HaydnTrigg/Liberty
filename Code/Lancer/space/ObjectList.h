#pragma once

#ifndef LANCER_SPACE_OBJECTLIST_H
#define LANCER_SPACE_OBJECTLIST_H

#include "space/GameObject.h"

/*
 * space/ObjectList.h
 *
 * A list of the client's objects of space (space/ObjectList.cpp): the client's
 * object database (space/ObjDB.h) keeps one per kind of object. The objects
 * are linked through their own members (GameObject::next / prev); the list
 * holds the ends and the count.
 */

template <class T>
class MetaList;

struct ObjectList
{
	ObjectList();

	// The first object (object null) or the one after it; null at the end.
	GameObject* next(GameObject*& object);

	// The object at the end.
	void add(GameObject* object);

	// The object taken out (not deleted).
	void remove(GameObject* object);

	// Every object taken out but those in 'keep' (may be null), deleted with
	// 'destroy'.
	void remove_all(const MetaList<GameObject>* keep, bool destroy);

	// Each frame: every object updated.
	void update(float dt);

	// The objects that say they go (GameObject::is_vanished) out of the
	// database and deleted.
	void remove_gone();

	// The object unlinked.
	void unlink(GameObject* object)
	{
		if (object != nullptr)
		{
			if (object->prev == nullptr)
			{
				head = object->next;
				if (head != nullptr)
				{
					head->prev = nullptr;
				}
				else
				{
					tail = nullptr;
				}
			}
			else if (object->next == nullptr)
			{
				tail = object->prev;
				if (tail != nullptr)
				{
					tail->next = nullptr;
				}
			}
			else
			{
				object->prev->next = object->next;
				object->next->prev = object->prev;
			}
			object->prev = nullptr;
			object->next = nullptr;
			count--;
		}
	}

	int count;
	GameObject* head;
	GameObject* tail;
};

#endif // LANCER_SPACE_OBJECTLIST_H
