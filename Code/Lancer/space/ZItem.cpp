#include <Core/Immortal.h>
#include <algorithm>
#include <cstdlib>
#include <list>
#include <vector>

#include <Common/Archetype.h>
#include <Common/CEqObj.h>
#include <Common/CSolar.h>
#include <Common/Heap.h>
#include <Common/ObjectType.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <Shading/IMaterialBatcher.h>

#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "space/CliAsteroid.h"
#include "space/GameCamera.h"
#include "space/Nebula.h"
#include "space/ObjDB.h"
#include "space/PlanetRing.h"
#include "space/Solar.h"
#include "space/StarEffects.h"
#include "space/ZItem.h"

/*
 * space/ZItem.cpp
 *
 * The depth-sorted drawing of space: the camera (space/Gamecam.cpp)
 * collects what it draws each frame as items in five lists, sorts them from
 * far to near and draws them list by list, with the camera's nebula in
 * between.
 *
 * The items' blocks of 12 and 16 bytes come from Common.dll's heaps of that
 * size, the others from malloc. Both take their memory from the C runtime
 * Common and Lancer share (both link the same runtime DLL), so
 * ZItemList::clear gives every block back with free.
 */

using namespace ZItem;

ZItemList ZItem::zitemList;

namespace
{
	// The lists: 0 and 1 the near items (1: inside the camera's nebula), 2
	// the far ones, 3 and 4 as 0 and 1 for the nomads' objects.
	enum ZItemListIndex
	{
		LIST_NEAR = 0,
		LIST_NEBULA = 1,
		LIST_FAR = 2,
		LIST_NOMAD = 3,
		LIST_NOMAD_NEBULA = 4,
		LIST_COUNT = 5,
	};

	// An object deeper than this in another nebula than the camera's is not
	// seen.
	const float HIDDEN_IMMERSION = 0.25f;

	// Within this (squared) distance an object goes to the near lists by the
	// camera's nebula alone.
	const float NEAR_DISTANCE_SQUARED = 200.0f * 200.0f;

	// The renderer's visibility from which an object is drawn.
	const unsigned short MIN_VISIBILITY = 3;

	Heap& Heap16()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<Heap> heapStorage(16, -1);
		static Heap& heap = heapStorage;
		return heap;
	}

	Heap& Heap12()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<Heap> heapStorage(12, -1);
		static Heap& heap = heapStorage;
		return heap;
	}

	std::vector<Zitem*> lists[LIST_COUNT];

	void Add(int list, Zitem* item)
	{
		lists[list].push_back(item);
	}

	// The depth buffer on or off for the items drawn next.
	void SetDepth(bool on)
	{
		DALib::Pipeline->set_render_state(D3DRS_ZENABLE, on ? TRUE : FALSE);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, on ? TRUE : FALSE);
	}
}

void* Zitem::operator new(size_t size)
{
	switch (size)
	{
	case 16:
		return Heap16().Malloc();
	case 12:
		return Heap12().Malloc();
	default:
		return malloc(size);
	}
}

void Zitem::operator delete(void* item, size_t size)
{
	switch (size)
	{
	case 16:
		Heap16().Free(item);
		break;
	case 12:
		Heap12().Free(item);
		break;
	default:
		free(item);
		break;
	}
}

void ZItemList::clear()
{
	// The items have no destructors: their blocks go straight back.
	for (std::vector<Zitem*>& list : lists)
	{
		for (Zitem* item : list)
		{
			free(item);
		}
		list.clear();
	}
}

void ZItemList::sort()
{
	for (std::vector<Zitem*>& list : lists)
	{
		std::sort(list.begin(), list.end(), [](const Zitem* a, const Zitem* b)
		{
			return a->distance > b->distance;
		});
	}
}

void ZItemList::add_list0(Zitem* item)
{
	Add(LIST_NEAR, item);
}

void ZItemList::add_list2(Zitem* item)
{
	Add(LIST_FAR, item);
}

void ZItemList::add_object(GameObject* object, EngineCamera* camera)
{
	Vector offset = object->get_position() - camera->get_position();
	float distance = offset.x * offset.x + offset.y * offset.y + offset.z * offset.z;

	if (distance >= cameraFadeDistance * cameraFadeDistance)
	{
		// Beyond the fade distance only the solars, outside a nebula, drawn
		// without the depth buffer.
		if (object->kind == OBJDB_SOLAR && cameraNebulaState != NEBULA_INSIDE)
		{
			camera->set_clip(camera->get_znear(), cameraMaxZFar);
			ObjectLod lod = object->get_lod(camera, nullptr);
			camera->set_clip(camera->get_znear(), farDistance);
			if (lod.visibility >= MIN_VISIBILITY && lod.level < 2)
			{
				float immersion;
				if (object->get_zone(&immersion) == nullptr)
				{
					Add(LIST_FAR, new ZItemGameObject(distance, object, lod));
				}
			}
		}
		return;
	}

	// A planet is as far as its surface.
	if (object->kind == OBJDB_SOLAR && (CSolar::cast(object)->type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN)) != 0 &&
		static_cast<Solar*>(object)->star == nullptr)
	{
		Vector center;
		float radius = object->get_radius(center);
		distance -= radius * radius;
	}

	int list = LIST_NEAR;
	if (cameraNebula != nullptr)
	{
		float immersion = 0.0f;
		if (object->get_zone(&immersion) != cameraNebula)
		{
			if (immersion > HIDDEN_IMMERSION)
			{
				return;
			}
			immersion = 0.0f;
		}
		else if (immersion > 0.0f)
		{
			list = LIST_NEBULA;
		}

		if (cameraNebulaState == NEBULA_INSIDE)
		{
			if (immersion <= 0.0f)
			{
				return;
			}
		}
		else if (cameraNebulaState == NEBULA_NONE)
		{
			if (immersion >= 1.0f)
			{
				return;
			}
		}
		else if (immersion >= 1.0f && distance > cameraNebulaFadeSq)
		{
			return;
		}
	}

	ObjectLod lod = object->get_lod(camera, nullptr);
	if (lod.visibility < MIN_VISIBILITY || lod.level >= 2)
	{
		return;
	}

	if (distance < NEAR_DISTANCE_SQUARED)
	{
		list = cameraNebulaState != NEBULA_NONE ? LIST_NEBULA : LIST_NEAR;
	}

	CEqObj* eqobj = CEqObj::cast(object);
	if (eqobj != nullptr && eqobj->eqobjarch() != nullptr && eqobj->eqobjarch()->nomad)
	{
		list += LIST_NOMAD;
	}

	Add(list, new ZItemGameObject(distance, object, lod));
}

void ZItemList::add_objects(int kind, EngineCamera* camera)
{
	for (GameObject* object = ObjDB_First(kind); object != nullptr; object = object->next)
	{
		add_object(object, camera);
	}
}

void ZItemList::draw_list(EngineCamera* camera, int list, bool noDepth)
{
	glPerspectiveCamera(camera);
	for (Zitem* item : lists[list])
	{
		if (noDepth)
		{
			SetDepth(false);
		}
		item->render(camera);
		DALib::MaterialBatcher->flush(TRUE);
	}
	if (noDepth)
	{
		SetDepth(true);
	}
}

void ZItemList::draw_far(EngineCamera* camera)
{
	if (!lists[LIST_FAR].empty())
	{
		SetDepth(false);
		camera->set_clip(camera->get_znear(), cameraMaxZFar);
		draw_list(camera, LIST_FAR, true);
	}
}

void ZItemList::draw(EngineCamera* camera)
{
	camera->set_clip(camera->get_znear(), farDistance);
	SetDepth(true);
	DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);

	if (cameraNebulaState == NEBULA_NONE)
	{
		if (cameraNebula != nullptr)
		{
			camera->set_clip(camera->get_znear(), cameraMaxZFar);
			cameraNebula->draw_exterior(camera);
			camera->set_clip(camera->get_znear(), farDistance);
			draw_list(camera, LIST_NEBULA, false);
			camera->set_clip(camera->get_znear(), cameraMaxZFar);
			cameraNebula->draw_interior(camera);
			camera->set_clip(camera->get_znear(), farDistance);
		}
		draw_list(camera, LIST_NEAR, false);
		PlanetRing_DrawClouds(camera);
		CliAsteroid_Draw(camera);
		draw_list(camera, LIST_NOMAD, false);
		return;
	}

	// In a nebula: the near items, the nebula's fog, the stars through it,
	// then the items in the nebula.
	draw_list(camera, LIST_NEAR, false);
	draw_list(camera, LIST_NOMAD, false);
	if (cameraNebulaState == NEBULA_NEAR)
	{
		camera->set_clip(camera->get_znear(), cameraMaxZFar);
		cameraNebula->draw_exterior(camera);
		camera->set_clip(camera->get_znear(), farDistance);
	}
	cameraNebula->draw_fog(camera);

	for (StarEffects::Star* star : *StarEffects_GetStars())
	{
		star->draw_parts(camera, cameraNebula->get_sun_burnthrough_intensity() * cameraNebula->get_fog_amount(),
			cameraNebula->get_sun_burnthrough_scaler());
	}

	if (cameraNebulaState == NEBULA_NEAR)
	{
		camera->set_clip(camera->get_znear(), cameraMaxZFar);
		cameraNebula->draw_interior(camera);
		camera->set_clip(camera->get_znear(), farDistance);
	}
	draw_list(camera, LIST_NEBULA, false);
	cameraNebula->draw_zone_shell(camera);
	CliAsteroid_Draw(camera);
	draw_list(camera, LIST_NOMAD_NEBULA, false);
	cameraNebula->draw_clouds(camera);
}

void ZItem::Shutdown()
{
	Heap16().Shrink();
	Heap12().Shrink();
	zitemList.clear();
	for (std::vector<Zitem*>& list : lists)
	{
		list.clear();
	}
}
