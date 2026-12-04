#pragma once

#ifndef LANCER_SPACE_PLANETRING_H
#define LANCER_SPACE_PLANETRING_H

#include <list>

#include <Common/Universe.h>
#include <x86math/3dMath.h>

/*
 * space/PlanetRing.h
 *
 * The rings of the planets: a band of quads around a ring zone (the size's x
 * is the outer radius, y the inner one, z half the thickness), cut into 8
 * pieces that the camera sorts into its draw lists with the other
 * translucent things, plus the clouds of its [Clouds] blocks
 * (space/SpaceTerrainRenderComp.h's RingClouds). A planet with a ring makes
 * one (PlanetRing_Create); the system deletes them all when it is left; the
 * nebula option sets their clouds' intensity. How much a ring shows from a
 * position is its immersion.
 */

struct ICamera;

struct IPlanetRing : public Universe::IZoneImmersion
{
	// The ring's file, around a zone of the system.
	virtual void load(const char* file, const char* zone) = 0;
	virtual void unload() = 0;

	// The camera's fade, the clouds.
	virtual void update(ICamera* camera, float dt) = 0;

	virtual void draw_piece(ICamera* camera, int piece) = 0;
	virtual void draw_clouds(ICamera* camera) = 0;
	virtual int get_piece_count() = 0;

	// Null: no such piece.
	virtual const Vector* get_piece_position(int piece) = 0;

	virtual float get_piece_radius(int piece) = 0;

	// The camera's (update).
	virtual float get_fade() = 0;

	virtual const Universe::IZone* get_zone() = 0;

	// The zone's centre; its radius.
	virtual float get_sphere(Vector& center) = 0;

	// The clouds'.
	virtual void set_intensity(float intensity) = 0;

	virtual ~IPlanetRing()
	{
	}
};

std::list<IPlanetRing*>& PlanetRing_GetRings();

// Each ring's clouds drawn.
void PlanetRing_DrawClouds(ICamera* camera);

// The intensity of every ring's clouds.
void PlanetRing_SetIntensity(float intensity);

// A new ring, added to the list.
IPlanetRing* PlanetRing_Create();

void PlanetRing_DestroyAll();

#endif // LANCER_SPACE_PLANETRING_H
