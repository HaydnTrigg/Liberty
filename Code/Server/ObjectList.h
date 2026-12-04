#pragma once

#ifndef OBJECTLIST_H
#define OBJECTLIST_H

#include <Common/MetaList.h>

/*
 * ObjectList.h
 *
 * A list of the server's objects of a star system (StarSystem keeps one per
 * kind of object). A new list keeps its freed nodes; a copy is an empty
 * list.
 */

class Vector;
struct GameObject;

struct ObjectList : public MetaList<GameObject>
{
	ObjectList() : MetaList<GameObject>(true)
	{
	}

	ObjectList(const ObjectList&)
	{
	}

	void add(GameObject* object);

	// The node of the object with this id.
	MetaNode<GameObject>* find(unsigned int id);

	// Updates the objects; those that are done move to 'dead'.
	void update(float delta, ObjectList& dead);

	// The number of objects of these types (OBJ_ bits).
	unsigned int count(unsigned int types);

	// The ids of the objects of these types within 'radius' of 'position'
	// (all of them for a negative radius), at most 'max_ids'.
	unsigned int find(unsigned int* ids, unsigned int max_ids, const Vector& position, float radius, unsigned int types);
};

#endif // OBJECTLIST_H
