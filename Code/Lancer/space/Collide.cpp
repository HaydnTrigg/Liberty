#include <Common/CBeam.h>
#include <Common/CEShield.h>
#include <Common/CEqObj.h>
#include <Common/CEquip.h>
#include <Common/CObject.h>
#include <Common/Common.h>
#include <Common/PhySys.h>
#include <Common/SubObjectID.h>
#include <DACOM/DACOM.h>

#include "space/Collide.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"
#include "space/StarSys.h"

/*
 * space/Collide.cpp
 *
 * The client's collision pass, the counterpart of Server.dll's: the bullets
 * (ObjDB's beams) make their collisions, then every collision of the
 * system's last physics step goes to both objects, the first with the
 * normal and the impulse negated.
 */

namespace
{
	// The client object of a collision partner and the sub-object hit: a
	// ship's functioning shield takes every hit but those on itself.
	void FindObject(const CObject* cobject, unsigned int part, GameObject*& object, unsigned short& subObj)
	{
		subObj = SUBOBJ_ID_NONE;
		object = ObjDB_Find(GetRoot(cobject));
		if (object == nullptr)
		{
			return;
		}

		CEqObj* eqobj = CEqObj::cast(object);
		if (eqobj == nullptr)
		{
			subObj = SUBOBJ_ID_ROOT;
			return;
		}

		INSTANCE_INDEX instance = cobject->part_to_inst(part);
		if (instance == -1)
		{
			instance = cobject->get_index();
		}
		subObj = eqobj->inst_to_subobj_id(instance);
		if (!SubObjectID::IsShieldEquipID(subObj))
		{
			CEShield* shield = CEShield::cast(eqobj->equipManager.FindFirst(CEquip::SHIELD_TYPE));
			if (shield != nullptr && shield->IsFunctioning())
			{
				subObj = shield->GetID();
			}
		}
	}
}

void Collide_Update()
{
	int bullets = 0;
	for (GameObject* object = ObjDB_First(OBJDB_BEAM); object != nullptr; object = object->next)
	{
		if (CBeam::cast(object)->is_alive() && !object->is_vanished())
		{
			bullets++;
			PhySys::GenerateCollisions(CBeam::cast(object));
		}
	}
	LogStream::LogEvent("Timing_cu.collide.num_bullets", static_cast<float>(bullets), 4);

	const PhySys::CollisionEvent* event;
	const PhySys::CollisionEvent* end;
	PhySys::GetCollisions(StarSys_GetSystem(), event, end);

	for (; event != end; ++event)
	{
		GameObject* a;
		unsigned short subA;
		FindObject(event->objA, event->partA, a, subA);
		if (a == nullptr)
		{
			continue;
		}

		GameObject* b;
		unsigned short subB;
		FindObject(event->objB, event->partB, b, subB);
		if (b == nullptr)
		{
			continue;
		}

		CollisionInfo info;
		info.position = event->position;
		info.normal = -event->normal;
		info.impulse = -event->impulse;
		a->collide(info, subA, b, subB);
		info.normal = event->normal;
		info.impulse = event->impulse;
		b->collide(info, subB, a, subA);
	}
}
