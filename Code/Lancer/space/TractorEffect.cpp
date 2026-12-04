#include <math.h>

#include <Common/Archetype.h>
#include <Common/CETractor.h>
#include <Common/CLoot.h>
#include <Common/Common.h>
#include <Common/TractorArm.h>
#include <RendComp/ICamera.h>
#include <x86math/3dMath.h>

#include "cmn/BeamSegment.h"
#include "cmn/CliArch.h"
#include "cmn/OpenGL.h"
#include "cmn/ShapeDB.h"
#include "space/CliTractor.h"
#include "space/SpaceMath.h"
#include "space/TractorEffect.h"

/*
 * space/TractorEffect.cpp
 *
 * The tractor beam's effect (space/TractorEffect.h; space/CliTractor.cpp
 * makes one when the beam goes on): from the beam's source to the loot of
 * every arm that holds one (at most 11) a wandering line of the shape
 * "line" - to the loot's near side when the arm reaches into it -, then five
 * "bulb" arcs around a loot the arm reaches into (cmn/BeamSegment.h). The
 * shapes are the effects' (cmn/ShapeDB.h).
 */

namespace
{
	// The most arms drawn is one more than this.
	const int MAX_ARM = 10;
}

bool TractorEffect::init(CliTractor* tractor)
{
	owner = tractor;

	const unsigned char* rgb = static_cast<const Archetype::CliEQTractor*>(tractor->tractor()->EquipArch()->cliObj)->color;
	color = Vector(rgb[0], rgb[1], rgb[2]) * (1.0f / 255.0f);

	line = effectShapes.find_shape("line");
	if (line == nullptr)
	{
		return false;
	}

	bulb = effectShapes.find_shape("bulb");
	if (bulb == nullptr)
	{
		return false;
	}

	add();
	return true;
}

// The beam's source and its reach.
float TractorEffect::get_sphere(Vector& center)
{
	CETractor* tractor = owner->tractor();

	center = tractor->GetSourcePos();
	return tractor->TractorArch()->maxLength;
}

bool TractorEffect::update_visibility(float seconds, ICamera* camera)
{
	return visible(camera);
}

bool TractorEffect::draw(ICamera* camera)
{
	CETractor* tractor = owner->tractor();
	if (!tractor->IsFunctioning())
	{
		return false;
	}

	Vector source = tractor->GetSourcePos();

	BeamSegment beam;
	beam.color = color;
	beam.width = 0.2f;
	beam.texture = line->texture;
	beam.eye = camera->get_position();
	beam.thickness = 1.0f;

	glDepthMask(0);
	glDisable(GL_CULL_FACE);
	glCamera(camera);

	int count = 0;
	for (const TractorArm& arm : tractor->arms)
	{
		if (count > MAX_ARM)
		{
			break;
		}

		// An arm without a loot is not counted.
		CLoot* loot = arm.GetTarget();
		if (loot == nullptr)
		{
			continue;
		}

		Vector tip = arm.GetTipPos();
		Vector dir = tip - source;
		float length = dir.magnitude();
		dir /= length;

		Vector pos = loot->get_position();
		Vector offset = pos - source;
		float distance = offset.magnitude();
		Vector center;
		float radius = loot->get_physical_radius_r(center);
		radius = static_cast<float>(radius * 0.2);
		distance -= radius;					// to the loot's near side

		length -= distance;					// how far the arm reaches into the loot
		Vector end = tip;
		if (length > 0.0f)
		{
			Vector to = offset;
			if (offset.magnitude_squared() != 0.0f)
			{
				to.resize(distance);
			}
			end = source + to;
		}

		end += Vector(RandomFloat(0.5f), RandomFloat(0.5f), 0.0f);

		beam.start = source;
		beam.end = end;
		beam.segment = 5.0f;
		beam.bulb = false;
		Beam_Draw(&beam);

		if (length > 0.0f)
		{
			float angle = static_cast<float>(length / radius * (PI * 0.8));
			Matrix orientation = LookMatrixYup(offset);
			pos -= dir * 0.3f;

			for (int i = 0; i < 5; i++)
			{
				float a = RandomFloat(2 * PI);
				Vector v(cosf(a) * sinf(angle), sinf(a) * sinf(angle), cosf(angle));
				v = orientation * v + pos;

				beam.start = end;
				beam.end = v;
				beam.segment = 1.0f;
				beam.bulb = true;
				beam.center = pos;
				Beam_Draw(&beam);
			}
		}
		++count;
	}

	glDepthMask(1);
	glEnable(GL_CULL_FACE);
	glDisable(GL_BLEND);
	return true;
}
