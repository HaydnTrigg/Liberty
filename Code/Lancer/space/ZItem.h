#pragma once

#ifndef LANCER_SPACE_ZITEM_H
#define LANCER_SPACE_ZITEM_H

#include <cstddef>

#include "space/GameObject.h"
#include "space/ObjDB.h"

/*
 * space/ZItem.h
 *
 * The depth-sorted drawing of space (space/ZItem.cpp; space/Gamecam.cpp
 * fills and draws the lists each frame). What the camera draws is collected
 * as items - the objects of space here, the nebulae, asteroid fields and
 * planet rings in space/Gamecam.cpp - in five lists: 0 and 1 the near ones
 * (1: inside the camera's nebula), 2 the far ones (drawn without the depth
 * buffer), 3 and 4 as 0 and 1 for the nomads' objects. The lists are sorted
 * from far to near and drawn list by list, with the camera's nebula in
 * between.
 *
 * The items' blocks come from a heap of their size (12 or 16 bytes,
 * Common.dll's Heap, which takes its memory from the C heap); ZItemList::clear
 * gives them back to the C heap.
 */

struct EngineCamera;
struct ICamera;

namespace ZItem
{
	// What is drawn: its squared distance from the camera decides the order.
	struct Zitem
	{
		static void* operator new(size_t size);
		static void operator delete(void* item, size_t size);

		virtual void render(ICamera* camera) = 0;
		virtual int get_type() = 0;

		float distance;
	};

	// An object of space.
	struct ZItemGameObject : public Zitem
	{
		ZItemGameObject(float distance, GameObject* object, ObjectLod lod) : object(object), lod(lod)
		{
			this->distance = distance;
		}

		// 0 for a ship, 1 for a solar, 2 for the others.
		int get_type() override
		{
			if (object->kind == OBJDB_SHIP)
			{
				return 0;
			}
			return object->kind == OBJDB_SOLAR ? 1 : 2;
		}

		void render(ICamera* camera) override
		{
			object->draw(camera, lod, nullptr, nullptr);
		}

		GameObject* object;
		ObjectLod lod;					// the camera's view of it
	};

	// The lists of the frame.
	class ZItemList
	{
	public:
		// The items let go.
		void clear();

		// Each list sorted, the farther item first.
		void sort();

		// An item at the end of list 0 / 2.
		void add_list0(Zitem* item);
		void add_list2(Zitem* item);

		// An object of space, into the list its distance, the camera's nebula
		// and its archetype give it.
		void add_object(GameObject* object, EngineCamera* camera);

		// The objects of a kind (ObjDB's lists).
		void add_objects(int kind, EngineCamera* camera);

		// A list drawn (noDepth: without the depth buffer).
		void draw_list(EngineCamera* camera, int list, bool noDepth);

		// List 2, without the depth buffer.
		void draw_far(EngineCamera* camera);

		// The near lists, with the camera's nebula between them.
		void draw(EngineCamera* camera);

		unsigned int flags;				// the camera's render flags
		unsigned int unknown04;
		float farDistance;				// the far clip plane the near lists are drawn with
	};

	extern ZItemList zitemList;

	// The lists and the items' heaps let go (space ended).
	void Shutdown();
}

#endif // LANCER_SPACE_ZITEM_H
