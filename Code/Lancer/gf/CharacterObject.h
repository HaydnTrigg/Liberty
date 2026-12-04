#pragma once

#ifndef LANCER_GF_CHARACTEROBJECT_H
#define LANCER_GF_CHARACTEROBJECT_H

#include <windows.h>

#include <stdlib.h>

#include <Common/CharacterProperties.h>
#include <Common/Csys.h>
#include <Common/HardpointSummary.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "supt/Hotspot.h"
#include "supt/SupportObject.h"

/*
 * gf/CharacterObject.h
 *
 * The characters of the rooms (gf/ObjectDeformable.cpp): a deformable of the
 * costume's parts (Common's costume descriptions: body, head and hands, their
 * levels of detail switched by the parts' tables), the accessories' models on
 * its hardpoints, the character's own script played on it (a script sequence
 * of the room), and the hotspot the mouse talks to the character through: its
 * name as the tool tip, a click opens the vendor's window or starts the
 * bar's behavior. gf/CharacterInfo.h makes them; the scripts' deformable and
 * sound entities and gf/Script.cpp's actors drive them, the room plays their
 * scripts.
 *
 * The characters of the low detail setting share one deformable, released
 * when a base is left (ObjectDeformable_ReleaseSharedModel).
 */

struct bodypart;
struct CharPlaceInfo;
struct ScriptSequence;
class DetailSwitchTable;
class RoomObject;

inline constexpr int CHARACTER_PARTS = 4;			// body, head, left hand, right hand (Costume's)
inline constexpr int CHARACTER_PART_LODS = 16;		// the levels of detail loaded of a part
inline constexpr int CHARACTER_ACCESSORIES = 8;		// Costume's

// What a character sells (CharacterObject::type, by its placement's name).
enum CharacterVendor
{
	VENDOR_NONE = 0,
	VENDOR_BARTENDER = 1,				// "bartender"
	VENDOR_TRADER = 2,					// "trader"
	VENDOR_SHIP_DEALER = 3,				// "shipdealer"
	VENDOR_EQUIPMENT_DEALER = 4,		// "equipment"
};

// The deformable of a character: its handle and, for each part, the levels
// of detail loaded, the distances they switch at and the part's switch table.
struct DeformableModel
{
	// The parts (nullptr: none) loaded with their materials.
	void load(const bodypart* const* parts);

	// The deformable destroyed.
	void release();

	HANDLE					deformable = nullptr;	// IDeformable
	int						lods[CHARACTER_PARTS] = {};
	float					distances[CHARACTER_PARTS][CHARACTER_PART_LODS];
	DetailSwitchTable*		tables[CHARACTER_PARTS] = {};
};

// What a character is made from.
struct CharacterDesc
{
	// No placement, index -1, the identity.
	CharacterDesc();

	CharacterProperties		properties;
	const CharPlaceInfo*	place;			// the room data's placement (nullptr: none; its name gives the
											// vendor's type, its frame the scripts')
	int						index;			// its index in the room's placements (-1: none)
	bool					unplaced;		// at no placement (a script's actor)
	Csys					csys;
};

// A part of the model found by its name (find_part's cache).
struct CharacterPart
{
	CharacterPart()
	{
		instance = -1;
		name = nullptr;
		used = false;
	}

	~CharacterPart()
	{
		instance = -1;
		if (name != nullptr)
		{
			free(name);
		}
		used = false;
	}

	char*					name;			// strdup
	INSTANCE_INDEX			instance;
	bool					used;
};

// The hotspot of a character: follows it on the screen; the mouse's events go
// to the character.
class CharacterHotspot : public Hotspot
{
public:
	CharacterHotspot()
	{
		target = nullptr;
		offscreen = false;
	}

	// The object its events go to.
	void set_owner(SupportObject* object, int hotspot_id)
	{
		enabled = true;
		owner = object;
		id = hotspot_id;
	}
};

class CharacterObject : public SupportObject
{
public:
	CharacterObject(RoomObject* room, const CharacterDesc& desc);
	~CharacterObject() override;

	void set_floor_height(float height) override;
	void update(double dt) override;

	// The deformable's root.
	INSTANCE_INDEX get_instance() override;

	// The hotspot follows the character; drawn when it is in view.
	void draw(ICamera* camera) override;

	void on_hotspot_enter(int id, const POINT* point) override;
	void on_hotspot_leave(int id, const POINT* point) override;
	void on_hotspot_click(int id, const POINT* point) override;

	// The description's properties, the vendor's type by the placement's
	// name; the deformable placed, the accessories on its hardpoints; the
	// hotspot, the name, the character's script started at a random time.
	void init(const CharacterDesc& desc);

	// The parts' levels of detail for the camera.
	void update_lods(ICamera* camera);

	// The character's script started, or resumed.
	void resume_script();

	// A sequence of the room playing the script on the character (on its
	// placement's frame).
	ScriptSequence* create_sequence(const char* script, bool place_entities);

	// A script takes the character over (keep_script: its own script is
	// kept); the scripts let go of it again.
	void begin_scripted(bool keep_script);
	void end_scripted(bool keep_script);

	// The script played on the character (unless it is the one played).
	void play_script(const char* script, bool place_entities);
	void set_script(const char* script, bool place_entities);

	// The script's sequence destroyed.
	void stop_script();

	// A part of the model (cached).
	INSTANCE_INDEX find_part(const char* name);

	// The scripts' motions and aims running on the deformable (counted).
	void add_motion(SCRIPT_INST motion);
	void remove_motion(SCRIPT_INST motion);
	void add_aim(HANDLE aim);
	void remove_aim(HANDLE aim);

	// The character's own line of a generic one ($BGCS_...).
	const char* get_line(const char* line);

	// The hotspot enabled for vendors.
	void update_hotspot();

	// The vendor's window opened.
	void open_vendor();

	HANDLE get_deformable()
	{
		return model.deformable;
	}

	DeformableModel			model;
	CharacterProperties		properties;
	const CharPlaceInfo*	place;			// the description's placement
	int						place_index;	// its index
	int						mesh_index[CHARACTER_PARTS];					// the levels of detail drawn (-1: none)
	INSTANCE_INDEX			accessories[CHARACTER_ACCESSORIES];				// the accessories' models (-1)
	HardpointSummary		accessory_hardpoints[CHARACTER_ACCESSORIES];
	int						accessory_count;
	CharacterHotspot*		hotspot;
	bool					hover;			// the mouse is over it
	unsigned short*			name;			// its tool tip (malloc)
	int						type;			// a CharacterVendor (the placement's name)
	HardpointSummary		hardpoints;		// the deformable's
	CharacterPart			parts[5];		// find_part's
	ScriptSequence*			sequence;		// the script played on it
	char*					script_name;
	bool					started;
	// 0: its own script; 1: a script took it over without its own script; 2:
	// let go again (its script resumed at the next update).
	int						scripted_state;
	int						motions;		// the scripts' motions running
	int						aims;			// the scripts' aims
	bool					dirty;
	Vector					last_position;
	Matrix					last_orientation;
	bool					has_last;
	bool					low_detail;		// the shared deformable
};

// The deformable the characters of the low detail setting share released
// (supt/Support, when a base is left).
void ObjectDeformable_ReleaseSharedModel();

#endif // LANCER_GF_CHARACTEROBJECT_H
