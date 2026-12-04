#pragma once

#ifndef LANCER_SPACE_STAREFFECTS_H
#define LANCER_SPACE_STAREFFECTS_H

#include <list>

#include <Common/IObjRW.h>
#include <x86math/3dMath.h>

#include "cmn/ShapeDB.h"

/*
 * space/StarEffects.h
 *
 * The stars of the system: a solar with a star draws and sizes itself through
 * it ([Star] of solar\StarArch.ini: its parts, its glow and spines, its lens
 * flare); the camera draws the stars in two passes. The parts' classes are
 * space/StarEffects.cpp's own.
 */

struct ICamera;
struct Solar;
struct StarLensFlare;
struct StarPart;
struct StarSpines;
struct StarSpineSet;

namespace StarEffects
{
	class Star
	{
	public:
		Star(Solar* solar);
		virtual ~Star();

		// The star of that name of the file (0, 2: none; 1: no file).
		virtual int load(const char* file, const char* name);

		// Each frame.
		virtual void update(float dt);

		// The solar drawn.
		virtual void draw(ICamera* camera);

		// The camera's two passes.
		virtual void draw_first(ICamera* camera, float alpha);
		virtual void draw_second(ICamera* camera, float alpha);

		// Its parts drawn facing the camera at the alpha, at the scale's size
		// by the size.
		virtual void draw_parts(ICamera* camera, float alpha, float size);

		// The position of its solar.
		Vector get_center();

		float get_radius();
		float get_occlusion(ICamera* camera);

		// The stars' shapes (solar\StarArch.ini).
		static ShapeMap shapes;

		IObjRW* object;				// its solar
		float scale;
		StarPart* centerPart;		// star_center (null: none)
		StarPart* glowPart;			// star_glow
		StarSpines* spines;			// the option SunEffect: how many are shown
		StarLensFlare* lensFlare;	// [Star] lens_flare
		StarSpineSet* spineSet;		// [Star] spines
		float intensityFadeIn;		// intensity_fade_in: the visibility's rise time (1; 0 made 1e-7)
		float intensityFadeOut;		// intensity_fade_out: the visibility's fall time (1)
		float occlusionFadeIn;		// the zone occlusion's fade in (2; load never sets it)
		float occlusionFadeOut;		// the zone occlusion's fade out (2)
		float unknown30;			// (pi)
		float alpha;
		float glowHidden;			// the glow's hidden part: the visibility moves toward 1 less it (0)
		unsigned char unknown3C[0x24];
		float frameTime;			// update: the frame's dt
		float visibility;			// moved toward 1 less glowHidden over the intensity fades (1)
		Vector viewPosition;		// its position in the camera's view (the lens flare only while it is in front: z < 0)
		unsigned char unknown74[4];
		float screenDepth;			// its depth on the screen, at least 0.1
		Vector screenPoint;			// its point on the pane (z 0)
		float screenRadius;			// its radius (scale) on the screen at its depth
	};
}

// The stars.
std::list<StarEffects::Star*>* StarEffects_GetStars();

// A new star for the solar, listed.
StarEffects::Star* StarEffects_Create(Solar* solar);

// (The system left) the stars deleted.
void StarEffects_DestroyAll();

// The stars' shapes loaded / unloaded.
void StarEffects_LoadShapes();
void StarEffects_UnloadShapes();

#endif // LANCER_SPACE_STAREFFECTS_H
