#pragma once

#ifndef LANCER_SUPT_LIGHTBULB_H
#define LANCER_SUPT_LIGHTBULB_H

#include <x86math/3dMath.h>

/*
 * supt/LightBulb.h
 *
 * The blinking light bulbs of the bases (supt/LightsCamera.cpp): a bulb and
 * its shine, drawn as two camera-facing quads ("bulb" / "shine" of
 * fx\efx.txm) at a frame. The colour blinks between a colour and a minimum
 * colour; the shine fades out between the two flare cone angles off the
 * frame's axis. A bulb is made from a light equipment (supt/HardpointLights:
 * the lights mounted on a model; the period random around the equipment's
 * delay) or from values (gf/RoomControl: the room data's flash light sets).
 * space/FlashLight draws the same equipment in space.
 */

class Csys;
struct ICamera;

namespace Archetype
{
	struct CliEQLight;
}

struct LightBulb
{
	// From values: 'delay' is the blinking period (0: it does not blink),
	// 'on_time' how long of it the bulb is lit.
	LightBulb(const Vector& color, const Vector& min_color, float delay, float phase, float on_time, float bulb_size,
		float glow_size);
	explicit LightBulb(const Archetype::CliEQLight* arch);

	void set_frame(const Csys& frame);

	// The blinking: lit for the first on_fraction of the period, the colour up
	// and down again.
	void update(float dt);

	// Each between glBegin(GL_QUADS) and glEnd (DrawLightBulbs).
	void draw_shine(ICamera* camera);
	void draw_bulb(ICamera* camera);

	// The shine's alpha: 1 inside the flare cone, 0 outside, fading between
	// the two angles.
	float get_flare_alpha(ICamera* camera) const;

	Vector color;
	Vector min_color;
	Vector bulb_color;					// the bulb's colour now (update)
	Vector glow_color;					// the shine's colour now (update)
	float rate;							// blinks per second (0: it does not blink)
	float phase;						// 0 - 1
	float bulb_size;
	float glow_size;
	float on_fraction;					// the part of the period it is lit
	float cone_min;						// the cosines of the flare cone's angles (cone_min > cone_max: a cone)
	float cone_max;
	Transform transform;
};

// The bulbs' shines, then the bulbs (when config options 37 and 41 are on).
void DrawLightBulbs(LightBulb** bulbs, int count, ICamera* camera);

// The bulb and shine textures, loaded when a base is entered and let go when
// it is left (supt/Support).
void LightsCamera_LoadBulbTextures();
void LightsCamera_ReleaseBulbTextures();

#endif // LANCER_SUPT_LIGHTBULB_H
