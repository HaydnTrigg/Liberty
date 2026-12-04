#pragma once

#ifndef LANCER_GF_PROPOBJECT_H
#define LANCER_GF_PROPOBJECT_H

#include <list>
#include <string>

#include <Common/Csys.h>
#include <Common/PetalInterfaceDatabase.h>

#include "space/ModelAnimations.h"
#include "supt/HardpointLights.h"
#include "supt/SupportObject.h"

/*
 * gf/PropObject.h
 *
 * The props of the rooms (gf/ObjectProp.cpp): the room data's props (one of
 * them the room's set), the scripts' compounds (gf/Script makes them,
 * gf/ScriptCompound drives them) and the sequences' objects. A model of an
 * archetype, or of a PetalDB record, with its animations and, for a ship, a
 * loadout whose equipment and light bulbs are mounted on it.
 */

class HardpointSummary;
class RoomObject;
struct EquipDesc;

namespace Archetype
{
	struct Root;
}

// The categories of PetalInterfaceDatabase::get_category ("Room", "Spaceship",
// "Solar", "Asteroid", "Equipment", "Equipment Cart", "Prop"): what a prop's
// template name is. The room, the cart and the prop are records of the
// PetalDB, the others archetypes.
enum PropCategory
{
	PROP_ROOM = 0,
	PROP_SHIP = 1,
	PROP_SOLAR = 2,
	PROP_ASTEROID = 3,
	PROP_EQUIPMENT = 4,
	PROP_EQUIPMENT_CART = 5,
	PROP_PROP = 6,
};

// What a prop is made from (gf/Script fills one from a compound entity,
// RoomObject::create_props from the room data).
struct PropDesc
{
	// No category (-1), the identity.
	PropDesc();

	std::string archetype;				// the entity's template name ("$..." names stand for an archetype of the room's base)
	std::string name;					// the entity's label
	int category;						// a PropCategory (-1: none)
	Csys csys;
	std::string loadout;				// ships only (under the "ship_loadouts" slider)
};

class PropObject : public SupportObject
{
public:
	PropObject(RoomObject* room, const PropDesc& desc);
	~PropObject() override;

	// The lights, the animations, the instance.
	void update(double dt) override;

	INSTANCE_INDEX get_instance() override
	{
		return instance;
	}

	// Drawn by the room (config options 0x19 / 0x1B / 0x1D by the category).
	void draw(ICamera* camera) override;
	void draw_lights(ICamera* camera) override;

	// The model of an archetype, with the material libraries of its client
	// archetype.
	void load_model(const Archetype::Root* arch, const char* name);
	void load_petal(const PetalInterfaceDatabase::petal_record* record, const char* name);

	// The archetype of a name: CreateID's, or the room's base's for "$...".
	unsigned int get_archetype_id(const char* name);

	void init(const PropDesc& desc);
	void load_loadout(const char* name);
	void load_equipment(const EquipDesc& item, HardpointSummary* hardpoints);

	// The room data's prop that is the room's set model (RoomObject).
	void set_room_set(bool value)
	{
		room_set = value;
	}

	bool is_room_set() const
	{
		return room_set;
	}

	// The model's animation script set (RoomObject::create_props, the
	// scripts' compounds).
	SCRIPT_SET_ARCH get_script_set() const
	{
		return animations.scripts;
	}

	INSTANCE_INDEX instance = -1;
	int category;						// the description's
	std::string name;					// the description's
	bool connected = false;				// a hardpoint of a script holds the model (it is not destroyed with the prop)
	bool room_set = false;
	ModelAnimations animations;
	HardpointSummary* hardpoints = nullptr;	// the model's (with a loadout)
	std::list<INSTANCE_INDEX> parts;	// the loadout's attached equipment
	HardpointLights lights;				// the loadout's lights
};

#endif // LANCER_GF_PROPOBJECT_H
