#pragma once

#ifndef LANCER_SPACE_NEBULA_H
#define LANCER_SPACE_NEBULA_H

#include <Common/Universe.h>
#include <x86math/3dMath.h>

/*
 * space/Nebula.h
 *
 * The nebulae of the system as the rest of the client uses them: a nebula
 * is a zone with its exterior puffs, its models, its fog, its clouds and its
 * lightning; the camera draws it from outside (the exterior) or inside (the
 * interior, the fog over the screen), and the objects in it take its fog and
 * ambient light. StarSys makes one for each [Nebula] section of the system.
 */

struct ICamera;
struct RGB;

struct INebula
{
	// A [Nebula] section's file and zone.
	virtual void load(const char* file, const char* zone) = 0;

	// Everything load made let go.
	virtual void unload() = 0;

	// Each frame.
	virtual void update(ICamera* camera, float dt) = 0;

	// (Inside it) the fog over the screen and the lightning.
	virtual void draw_fog(ICamera* camera) = 0;

	virtual void draw_exterior(ICamera* camera) = 0;
	virtual void draw_interior(ICamera* camera) = 0;

	// The zone shell (a model scaled to the zone) drawn at once.
	virtual void draw_zone_shell(ICamera* camera) = 0;

	// Its clouds drawn at once in its fog.
	virtual void draw_clouds(ICamera* camera) = 0;

	// 1 deep inside, 0 outside.
	virtual float get_immersion(const Vector& position) = 0;

	virtual float get_fog_amount() = 0;

	// [NebulaLight] sun_burnthrough_intensity / sun_burnthrough_scaler.
	virtual float get_sun_burnthrough_intensity() = 0;
	virtual float get_sun_burnthrough_scaler() = 0;

	// Its colour (StarSys: glFog's).
	virtual Vector get_color() = 0;

	// Its colour (0 - 1), flickering with its lightning.
	virtual Vector get_fog_color() = 0;

	virtual float get_fog_start() = 0;
	virtual float get_fog_end(const Vector& position) = 0;
	virtual float get_fade_distance() = 0;
	virtual float get_far_clip(float farClip) = 0;

	// Null: none.
	virtual const RGB* get_ambient() = 0;

	virtual const Universe::IZone* get_zone() = 0;

	// Its zone's position; its radius.
	virtual float get_sphere(Vector& center) = 0;

	// The option Nebula.
	virtual void set_detail(float detail) = 0;

	virtual ~INebula()
	{
	}
};

// A nebula at the option's detail.
INebula* Nebula_Create();

void Nebula_Destroy(INebula* nebula);

// (The option Nebula) the detail of the nebulae and of the planets' rings.
void Nebula_SetDetail(float value);

#endif // LANCER_SPACE_NEBULA_H
