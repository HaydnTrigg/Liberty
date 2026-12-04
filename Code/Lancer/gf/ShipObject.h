#pragma once

#ifndef LANCER_GF_SHIPOBJECT_H
#define LANCER_GF_SHIPOBJECT_H

#include <Common/Csys.h>
#include <x86math/3dMath.h>

#include "nn/InfocardMap.h"
#include "supt/SupportObject.h"

/*
 * gf/ShipObject.h
 *
 * The player's ship in the rooms of the bases (gf/ObjectShip.cpp; the room's
 * ships, gf/RoomShips, make it on the room's player ship placement): the model
 * of the player's ship placed by its "HpMount" hardpoint, its destroyed
 * collision groups taken off, its equipment and light bulbs mounted, the
 * flames of its engines on the HpEngine hardpoints and the engines' sounds
 * (the scripts' player engine entities drive them: gf/ScriptPsys,
 * gf/ScriptSound), and the scripts played on it: the landing's and the
 * launch's.
 */

struct CacheString;
class EquipDescList;
class HardpointSummary;
class RoomObject;
struct EngineEffect;
struct EngineSound;

namespace Archetype
{
	struct Ship;
}

// What the player's ship of a room is made from.
struct ShipDesc
{
	// No ship, the identity, no script.
	ShipDesc();

	// The script freed.
	~ShipDesc();

	Archetype::Ship* ship;				// the player's ship archetype
	Vector position;					// where the model's mount goes
	Matrix orientation;
	char* launch_script;				// malloc'ed (the placement's): played on the ship at the launch
	bool casts_shadow;					// the room draws its shadow
	float floor_height;					// the y of the frame's position
	const EquipDescList* equipment;		// mounted on the model (the player's)
};

class ShipObject : public SupportObject
{
public:
	ShipObject(RoomObject* room, const ShipDesc& desc);
	~ShipObject() override;

	bool is_ambient_lit() override
	{
		return false;
	}

	// The engines' sounds and flames follow their hardpoints, the model is
	// animated and updated, its light bulbs blink.
	void update(double dt) override;

	INSTANCE_INDEX get_instance() override
	{
		return instance;
	}

	void draw(ICamera* camera) override;
	void draw_lights(ICamera* camera) override;

	// The engines' flames.
	void draw_effects(ICamera* camera) override;

	// The model's hardpoints.
	HardpointSummary* get_hardpoints();

	// The description taken (the constructor).
	void init(const ShipDesc& desc);

	// The model (again): the player's ship, without its destroyed parts, with
	// its equipment and engines.
	void load();

	// The model's equipment and engines released (not the instance).
	void unload();

	// An engine flame and two engine sounds for each HpEngine hardpoint.
	void create_engines();

	// The player's equipment changed (nn/Player's Player_AddItem /
	// Player_RemoveItem): mounted / unmounted.
	void add_item(int result, unsigned int arch, unsigned short id, const CacheString& hardpoint, int count, float status);
	void remove_item(int result, unsigned int arch, unsigned short id, const CacheString& hardpoint, int count);

	// The engines' flames (stopped: they play out).
	void start_engines();
	void stop_engines();
	void set_engine_sparam(float sparam);

	// The engines' sounds (gf/ScriptSound's player engine entities).
	void start_engine_sounds();
	void stop_engine_sounds();
	void set_engine_sound_volume(float volume);

	// The landing's script played on the ship, faded in from black
	// (gf/RoomShips).
	void play_landing_script(const char* script);

	// The launch (gf/RoomVendorButtons' launch button): the launch script
	// played on the ship, or the base left at once.
	void launch();

	// load again (nn/Player: the collision groups changed).
	void reload();

	// A copy of the player's equipment (nn/Player, nn/NN_Inventory).
	void set_equipment(const EquipDescList* list);

	// The archetype by id (nn/Player).
	void set_ship(unsigned int ship);

	Archetype::Ship* ship;				// the description's
	Vector position;
	Matrix orientation;
	char* launch_script;				// the description's, malloc'ed
	bool casts_shadow;					// the description's
	EquipDescList* equipment_list;		// a copy of the description's
	INSTANCE_INDEX instance;			// -1: none
	ShipEquipmentModels equipment;
	EngineEffect* engines;				// new[], one per hardpoint
	EngineSound* engine_sounds;			// new[], one per hardpoint: the engines' character_loop_sound
	EngineSound* rumble_sounds;			// new[], one per hardpoint: their rumble_sound
	int script_state;					// the script played on the ship: 0 none, 1 the launch's, 2 the landing's
};

// The player's ship of the room (nullptr: none).
ShipObject* ShipObject_GetPlayer();

// The frame of a hardpoint of the instance.
Csys ShipObject_GetHardpointCsys(const HardpointSummary* hardpoints, const char* name, INSTANCE_INDEX instance);

// The player's destroyed collision groups taken off the instance, their damage
// models connected in their place (also Interface/ShipViewControl).
void ShipObject_ApplyDamage(INSTANCE_INDEX instance);

#endif // LANCER_GF_SHIPOBJECT_H
