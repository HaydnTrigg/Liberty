#include <math.h>
#include <stdlib.h>

#include <Windows.h>

#include <Common/INI_Reader.h>
#include <ReadFile/FileSys.h>

#include "ContentInternal.h"

/*
 * ContentIni.cpp
 *
 * The opener every INI loader of the content uses (paths below the game's
 * data folder) and three small geometric helpers of the missions and
 * encounters.
 */

bool OpenDataIni(const char* file, INI_Reader& ini)
{
	char directory[MAX_PATH];
	char path[MAX_PATH];

	pub::GetDataPath()->GetFileName(directory, MAX_PATH);
	_makepath(path, nullptr, directory, file, nullptr);
	return ini.open(path, false);
}

float GetDistanceSquared(const unsigned int& a, const unsigned int& b)
{
	Vector position_a;
	Vector position_b;
	Matrix orientation;

	if (pub::SpaceObj::GetLocation(a, position_a, orientation) != 0)
	{
		return -1.0f;
	}
	if (pub::SpaceObj::GetLocation(b, position_b, orientation) != 0)
	{
		return -1.0f;
	}
	return (position_a - position_b).magnitude_squared();
}

float GetDistanceSquared(const unsigned int& object, Vector position)
{
	Vector location;
	Matrix orientation;

	if (pub::SpaceObj::GetLocation(object, location, orientation) != 0)
	{
		return -1.0f;
	}
	return (location - position).magnitude_squared();
}

// The place 'distance' from 'origin', 'angle' (radians) off its heading in
// its horizontal plane, facing away from it (upright).
void GetRandomPlacement(const Transform& origin, const float& angle, const float& distance, Transform& placement)
{
	const Vector offset(static_cast<float>(cos(angle) * distance), 0.0f, static_cast<float>(-(sin(angle) * distance)));
	placement.translation = origin.rotate_translate(offset);

	Vector k = placement.translation - origin.translation;
	k.normalize();
	Vector i = cross_product(Vector(0.0f, 1.0f, 0.0f), k);
	i.normalize();
	const Vector j = -cross_product(i, k);

	placement.set_orientation(Matrix(i, j, k));
}
