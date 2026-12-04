#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/PhySys.h>
#include <RendComp/ICamera.h>

#include "space/SpacePick.h"
#include "space/StarSys.h"

/*
 * space/SpacePick.cpp
 *
 * The pick of space objects by a ray from the camera (the HUD's object under
 * the mouse, space/HUD_Targetable_Objects.cpp).
 */

namespace
{
	// How far the pick ray reaches, and the most hits looked at.
	const float PICK_RANGE = 10000000.0f;
	const int MAX_HITS = 8;

	// The first object the ray from the camera to the point hits.
	PickResult PickRay(ICamera* camera, const Vector& to, CObject* ignore, bool skipCloaked)
	{
		PickResult result;
		PhySys::RayHit hits[MAX_HITS];
		int count = PhySys::FindRayCollisions(StarSys_GetSystem(), camera->get_position(), to, hits, MAX_HITS);
		for (int i = 0; i < count; i++)
		{
			const PhySys::RayHit& hit = hits[i];
			if (hit.object == ignore)
			{
				continue;
			}
			CObject* root = GetRoot(hit.object);
			if (root == ignore)
			{
				continue;
			}
			if (hit.object->is_shield_part(hit.part))
			{
				continue;
			}
			if (skipCloaked)
			{
				CShip* ship = CShip::cast(root);
				if (ship != nullptr && ship->is_cloaked())
				{
					continue;
				}
			}

			INSTANCE_INDEX instance = hit.object->part_to_inst(hit.part);
			if (instance == -1)
			{
				instance = hit.object->index;
			}
			result.object = root;
			result.instance = instance;
			result.distance = (hit.position - camera->get_position()).magnitude();
			result.position = hit.position;
			break;
		}
		return result;
	}
}

PickResult Space_PickScreen(ICamera* camera, float x, float y, CObject* ignore, bool skipCloaked)
{
	Vector direction;
	camera->screen_to_point(direction, x, y);
	direction *= PICK_RANGE / direction.magnitude();
	return PickRay(camera, direction + camera->get_position(), ignore, skipCloaked);
}
