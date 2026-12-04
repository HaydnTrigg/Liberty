#pragma once

#ifndef LANCER_SUPT_HARDPOINTLIGHTS_H
#define LANCER_SUPT_HARDPOINTLIGHTS_H

#include <list>

/*
 * supt/HardpointLights.h
 *
 * The light bulbs of the light equipment mounted on a model
 * (supt/LightsCamera.cpp): a prop's loadout (gf/ObjectProp), a ship's
 * equipment (nn/InfocardMap's ShipEquipmentModels). Each light is a LightBulb
 * made from the equipment's client archetype and the index of its hardpoint in
 * the model's HardpointSummary; update moves each to its hardpoint's frame.
 */

class HardpointSummary;
struct HardpointLight;
struct ICamera;

namespace Archetype
{
	struct CliEQLight;
}

struct HardpointLights
{
	~HardpointLights();

	// Deletes the lights.
	void clear();

	void add(Archetype::CliEQLight* light, int hardpoint);

	// Each bulb moved to its hardpoint's frame and blinked on.
	void update(const HardpointSummary* hardpoints, float dt);

	// The first 32 bulbs drawn (DrawLightBulbs).
	void draw(ICamera* camera);

	std::list<HardpointLight*> lights;
};

#endif // LANCER_SUPT_HARDPOINTLIGHTS_H
