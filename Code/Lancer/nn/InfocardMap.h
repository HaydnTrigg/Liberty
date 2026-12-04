#pragma once

#ifndef LANCER_NN_INFOCARDMAP_H
#define LANCER_NN_INFOCARDMAP_H

#include <vector>

#include <EngBase/IEngine.h>

#include "supt/HardpointLights.h"

/*
 * nn/InfocardMap.h
 *
 * Two things of one unit:
 *
 * The models of the equipment of a ship model: the hardpoints of the ship's
 * instance and, for each, the instance of the attached equipment mounted on
 * it (its good's attachment_archetype, on the good's hp_child or fixed on
 * the hardpoint) and the archetype's id, the material libraries the models
 * loaded, and the lights of the light equipment. The ships of the rooms keep
 * one (gf/ObjectShip, gf/ObjectDealerShip), as does the ship view control.
 *
 * The infocard map: interface\InfocardMap.ini's [InfocardMapTable]
 * "map = ids, infocard[, flag1, flag2, flag3]" entries by ids - the help
 * window and the nav map show the mapped infocard of an object. The neural
 * net makes and frees it.
 */

class EquipDescList;
class HardpointSummary;
struct ICamera;
struct MaterialLibEntry;

namespace Archetype
{
	struct Equipment;
}

class ShipEquipmentModels
{
public:
	ShipEquipmentModels();
	// release, then the members.
	~ShipEquipmentModels();

	// No hardpoints.
	void init();
	// The material libraries released, the instances destroyed.
	void release();
	// The mounted instance of a hardpoint (-1: none).
	INSTANCE_INDEX get_instance(int hardpoint) const;
	// The hardpoints of the instance.
	void load(INSTANCE_INDEX root);
	// The equipment's model on the hardpoint.
	bool mount(int hardpoint, const Archetype::Equipment* equipment);
	// The hardpoint's model destroyed.
	void unmount(int hardpoint);
	// The external equipment of the list, each on its hardpoint.
	void attach(const EquipDescList* list);
	// The list's always-on lights, each on its hardpoint.
	void attach_lights(const EquipDescList* list);
	void draw_lights(ICamera* camera);
	void update_lights(float dt);

	HardpointSummary* hardpoints;			// new (deleted by release)
	int count;								// the hardpoints
	std::vector<INSTANCE_INDEX> instances;	// the mounted instance of each hardpoint (-1: none)
	std::vector<unsigned int> equipment;	// the id of its archetype (0: none)
	std::vector<MaterialLibEntry*> materials;	// released by release
	HardpointLights lights;					// cleared by release
};

// An entry of the infocard map (the three flags are 1 unless given).
struct InfocardMapEntry
{
	unsigned int infocard;
	int flag1;								// the help window tests it with its 0x08 bit
	int flag2;								// with 0x04
	int flag3;								// with 0x10
};

// The infocard map made and freed (the neural net's set-up and end).
void InfocardMap_Create();
void InfocardMap_Destroy();
// The entry of a string (false: none).
bool InfocardMap_Find(int ids, const InfocardMapEntry*& entry);

#endif // LANCER_NN_INFOCARDMAP_H
