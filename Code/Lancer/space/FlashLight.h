#pragma once

#ifndef LANCER_SPACE_FLASHLIGHT_H
#define LANCER_SPACE_FLASHLIGHT_H

#include <x86math/3dMath.h>

#include "cmn/QuadCache.h"
#include "space/Effect.h"
#include "space/GameLit.h"

/*
 * space/FlashLight.h
 *
 * The blinking light of a light equipment (the client's [Light],
 * Archetype::CliEQLight): a flare drawn through the quad cache (the effect
 * shape "shine") that blinks at random intervals, and for a headlight a real
 * light source (HeadLight, a GameLight that follows the flare). The members
 * come from the CliEQLight's avg_delay, blink_duration, intensity, bulb_size,
 * glow_size and flare_cone.
 */

namespace Archetype
{
	struct CliEQLight;
}

struct HeadLight;

struct FlashLight : public Effect
{
	FlashLight(bool headlight);
	virtual ~FlashLight();

	// The blinking, the flare's image, the light.
	bool init(const Archetype::CliEQLight* arch);

	// The flare drawn.
	bool draw_flare(ICamera* camera);

	// Where it is, the larger of its two sizes.
	float get_sphere(Vector& center) override;

	bool is_active() override
	{
		return thisFrame;
	}

	// The frame's flag (cleared).
	bool update_visibility(float seconds, ICamera* camera) override;

	// The blinking.
	bool update(float seconds, ICamera* camera) override;

	// Drawn (config option 41).
	bool draw(ICamera* camera) override;

	const Archetype::CliEQLight* arch;
	float onFraction;				// the part of the period it is lit (1: always)
	float rate;						// periods per second (0: it does not blink)
	float phase;					// 0 - 1
	float intensity;				// 0 - 1 (0: off)
	bool headlight;					// a real light source too
	QuadImage image;				// the flare's ("shine")
	HeadLight* light;
};

// A FlashLight's real light source: it follows the flare's world transform.
struct HeadLight : public GameLight
{
	HeadLight(FlashLight* owner) : owner(owner)
	{
	}

	bool setup(const Archetype::CliEQLight* arch);

	// To the flare's world transform.
	void update(float seconds) override;

	FlashLight* owner;
};

#endif // LANCER_SPACE_FLASHLIGHT_H
