#pragma once

#ifndef LANCER_SPACE_TRACTOREFFECT_H
#define LANCER_SPACE_TRACTOREFFECT_H

#include <x86math/3dMath.h>

#include "space/Effect.h"
#include "space/EffectTypes.h"

/*
 * space/TractorEffect.h
 *
 * The beam of a tractor: drawn with the shape "line" from the beam's source
 * to every loot an arm pulls, and with five "bulb" arcs around a loot an arm
 * reaches (cmn/ShapeDB.h's shapes), in the archetype's colour.
 */

struct CliTractor;
struct Shape;

struct TractorEffect : public Effect
{
	TractorEffect() : Effect(EFT_TRACTORBEAM), owner(nullptr), color(0.0f, 0.0f, 0.0f), line(nullptr), bulb(nullptr)
	{
	}

	// The colour and the two shapes (false - not shown: a shape is missing).
	bool init(CliTractor* tractor);

	// The beam's source, its reach.
	float get_sphere(Vector& center) override;

	bool is_active() override
	{
		return true;
	}

	bool update_visibility(float seconds, ICamera* camera) override;

	bool update(float seconds, ICamera* camera) override
	{
		return true;
	}

	// Drawn (false: the tractor does not work).
	bool draw(ICamera* camera) override;

	CliTractor* owner;
	Vector color;					// the archetype's colour (0 - 1)
	const Shape* line;				// the arms
	const Shape* bulb;				// around the loot
};

#endif // LANCER_SPACE_TRACTOREFFECT_H
