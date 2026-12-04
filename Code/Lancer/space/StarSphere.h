#pragma once

#ifndef LANCER_SPACE_STARSPHERE_H
#define LANCER_SPACE_STARSPHERE_H

#include <Common/CacheString.h>
#include <Common/INI_Reader.h>
#include <DACOM/FDump.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "cmn/ObjectHandle.h"

/*
 * space/StarSphere.h
 *
 * The background of a star system (space/StarSys.cpp): three models around
 * the camera, the files of the system file's [Background] section. The
 * star_sphere option chooses how many are loaded: 1 the nebulae, 2 the
 * nebulae and the basic stars, 3 the nebulae and the complex stars (0:
 * none).
 */

struct ICamera;

// One model of the background: its file, loaded on demand around the centre
// of its bounding sphere.
struct SphereObject : public ObjectHandle
{
	// The model loaded if it is not (an error if it cannot be).
	bool load()
	{
		if (!is_valid())
		{
			if (ObjectHandle::load(file, nullptr))
			{
				float radius;
				Vector center;
				DALib::Engine->get_instance_bounding_sphere(instance, 0, &radius, &center);
				set_position(center);
				update();
			}

			if (!is_valid())
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: couldnt create starsphere %s",
					__FILE__, __LINE__, file.get_string());
			}
		}

		return is_valid();
	}

	CacheString file;					// the model's file
};

struct StarSphere
{
	StarSphere() : current(0), detail(3)
	{
	}

	// The models of the detail wanted loaded, the others let go.
	void update()
	{
		if (detail != current)
		{
			switch (detail)
			{
			case 1:
				nebulae.load();
				basicStars.release();
				complexStars.release();
				break;

			case 2:
				nebulae.load();
				basicStars.load();
				complexStars.release();
				break;

			case 3:
				nebulae.load();
				basicStars.release();
				complexStars.load();
				break;

			default:
				nebulae.release();
				basicStars.release();
				complexStars.release();
				break;
			}

			current = detail;
		}
	}

	// A [Background] section: the models' files ("file" is the complex
	// stars').
	void read(INI_Reader& ini)
	{
		basicStars.file = "";
		complexStars.file = "";
		nebulae.file = "";

		while (ini.read_value())
		{
			if (ini.is_value("basic_stars"))
			{
				basicStars.file = ini.get_value_string();
			}
			else if (ini.is_value("complex_stars"))
			{
				complexStars.file = ini.get_value_string();
			}
			else if (ini.is_value("nebulae"))
			{
				nebulae.file = ini.get_value_string();
			}
			else if (ini.is_value("file"))
			{
				complexStars.file = ini.get_value_string();
			}
		}
	}

	// Every model let go.
	void release()
	{
		nebulae.release();
		basicStars.release();
		complexStars.release();
		current = 0;
	}

	// The models of the detail loaded, then drawn.
	void draw(ICamera* camera);

	SphereObject nebulae;				// nebulae (details 1 - 3)
	SphereObject basicStars;			// basic_stars (detail 2)
	SphereObject complexStars;			// complex_stars or file (detail 3)
	int current;						// the detail loaded
	int detail;							// the detail wanted (star_sphere: 0 - 3)
};

#endif // LANCER_SPACE_STARSPHERE_H
