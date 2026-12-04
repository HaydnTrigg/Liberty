#pragma once

#ifndef LANCER_GF_ROOMCONTROL_H
#define LANCER_GF_ROOMCONTROL_H

#include <string.h>

#include <Common/CharacterProperties.h>
#include <Common/RoomCameraInfo.h>
#include <Common/RoomData.h>
#include <x86math/3dMath.h>

#include "Interface/Event.h"
#include "gf/CharacterInfo.h"
#include "gf/CharacterObject.h"
#include "gf/RoomShips.h"
#include "space/ModelAnimations.h"
#include "supt/SupportObject.h"

/*
 * gf/RoomControl.h
 *
 * The room of a base the player is in (gf/RoomControl.cpp and
 * gf/RoomControlHotspot.cpp; the location controller makes one for the room
 * entered): the room data's set model and its animation scripts, the props,
 * the lights the objects are lit with, the flash light bulbs, the characters
 * the server describes, the ships (gf/RoomShips), the ambient scripts and the
 * scripts played when the room is entered, the buttons of the room's hotspots
 * (gf/RoomButton), and the camera with its moves between the room data's
 * cameras ("Camera_Track_N" for the NavBar). The objects are drawn by their
 * sort groups with the room's lighting. The cutscene skip (event 15) ends a
 * move of the camera at once.
 *
 * The fixed tables (128 props, lights and buttons, 512 bulbs, 16 ambient
 * scripts of a kind) take the room data's first entries; the rest are
 * ignored with a warning. The 64 characters and the scripts' props
 * (add_prop) are not checked.
 */

class BaseData;
class PropObject;
class RoomButton;
struct BaseCamera;
struct LightBulb;
struct SceneLight;

// A camera position of the room: where a move of the camera starts or ends.
struct RoomCameraState
{
	Quaternion orient;
	Vector pos;
	float fov;
	float znear;
	float zfar;
};

// The ambient scripts of a kind the room plays (the room data's and the
// server's).
struct RoomScriptList
{
	char* names[16];					// malloc'ed (malloc_strcpy)
	bool loop[16];
	int count;
};

// Called at the end of a move of the camera.
using RoomCameraCallback = void (*)(uintptr_t user1, uintptr_t user2, bool aborted);

class RoomObject : public SupportObject, private Event::Handler
{
public:
	RoomObject();
	~RoomObject() override;

	// The camera's move, the bulbs, the buttons; the flagged behavior's
	// character selected after a sequence ended.
	void update(double dt) override;

	// The cutscene skip (15): the camera's move ends at once.
	bool handle(int event) override;

	// The room of the base: its data, set, lights, camera and objects; the
	// screen faded in.
	void init(unsigned int base, unsigned int room);

	// The room data's animation scripts on the set's model.
	void create_scripts();

	// The camera's move, eased between the two positions.
	void update_camera(float dt);

	// A character by its properties' key (nullptr: none).
	CharacterObject* find_character(unsigned int key);

	// The character on the player's placement (gf/Script; nullptr: none).
	CharacterObject* find_player_character();

	// A character by its vendor type (gf/NavBar; nullptr: none).
	CharacterObject* find_character_by_type(int type);

	// The character on the placement of the setpoint name (gf/Script;
	// nullptr: none).
	CharacterObject* find_character_at(const char* name);

	void delete_character(int index);

	// A character of the server for this room: a new one on a free slot, or
	// the properties of the one with the key (gf/LocationController).
	void update_character(const CharacterProperties& properties);

	// The last character whose script behavior is flagged: its key and the
	// behavior's (false: none).
	bool find_behavior(unsigned int* character, unsigned int* behavior);

	// The room data's props (one may be the room's set).
	void create_props();

	// A prop of the room by name (gf/Script; nullptr: none).
	PropObject* find_prop(const char* name);

	// A prop made for a script (gf/Script).
	void add_prop(PropObject* prop);

	// A bulb for each light of the room data's flash light sets, blinking one
	// after the other.
	void create_light_bulbs();

	// The ambient scripts of the room data and of the server; unless a
	// character's behavior is flagged, the landing's script, the goods cart's
	// and the characters' placement scripts.
	void start_scripts();

	// Whether the player's ship has a landing script (supt/Support).
	bool has_landing_script();

	// The room entered: its scripts started (gf/LocationController).
	void enter();

	// A script sequence ended (gf/ScriptSequence): the flagged behavior's
	// character is selected at the next update.
	void on_sequence_ended();

	// The fog, the ambient colour and the lights for an object.
	void light_object(SupportObject* object);

	// An object of the room lit (with its shadow glare) and drawn by its
	// render type (the objects' draw).
	void draw_object(SupportObject* object);

	// The shadow of an instance on the floor at a height (the objects' draw,
	// before draw_object): a character's small one or an object's.
	void draw_shadow(INSTANCE_INDEX instance, float floor_height, bool character);

	// The ambient colour and the lights of the frame: the room data's and the
	// scripts' lights that are on.
	void setup_lights(BaseCamera* camera);

	// The objects by their sort groups, the bulbs, the effects
	// (gf/LocationController).
	void draw_room();

	BaseCamera* get_camera()
	{
		return camera;
	}

	// The camera moves to the room data's camera of the name in two seconds
	// (false: no such camera, moving already, or there already).
	bool move_camera(const char* name, RoomCameraCallback callback, uintptr_t user1, uintptr_t user2);

	// Whether the camera is at the room data's camera of the name.
	bool is_camera_at(const char* name);

	// To the next / previous "Camera_Track_N" (gf/NavBar); skip: past a track
	// the camera is at already.
	bool next_camera_track(bool forward, RoomCameraCallback callback, uintptr_t user1, uintptr_t user2, bool skip);

	// The camera at the room data's camera of the name at once (gf/NavBar).
	bool set_camera(const char* name);

	// The move stopped (gf/NavBar).
	void stop_camera();

	// Whether the camera is moving (supt/Support, gf/NavBar).
	bool is_camera_moving();

	// The buttons of the room's hotspots (gf/RoomButton).
	void clear_buttons();
	void create_buttons();
	void delete_buttons();
	void update_buttons(float dt);

	// The buttons of a location (or of a hotspot type) activated on event 3
	// (gf/NavBar: its entry clicked; 'unknown' is always -1).
	void activate_buttons(int unknown, int event, unsigned int location);

	// The room data's camera of the name (nullptr: none).
	RoomCameraInfo* find_camera(const char* name)
	{
		for (int i = 0; i < room_data->cameras.count(); i++)
		{
			RoomCameraInfo* info = room_data->cameras[i];
			if (!_stricmp(name, info->name.c_str()))
			{
				return info;
			}
		}
		return nullptr;
	}

	// The slot of the character with the key (-1: none).
	int find_character_index(unsigned long key)
	{
		for (int i = 0; i < 64; i++)
		{
			if (characters[i] != nullptr && characters[i]->properties.get_key() == key)
			{
				return i;
			}
		}
		return -1;
	}

	int find_character_index(const CharacterProperties& properties)
	{
		return find_character_index(properties.get_key());
	}

	// A free character slot (-1: none).
	int find_free_character_index()
	{
		for (int i = 0; i < 64; i++)
		{
			if (characters[i] == nullptr)
			{
				return i;
			}
		}
		return -1;
	}

	unsigned int base;					// the base's id
	unsigned int room;					// the room's location id
	BaseData* base_data;
	RoomData* room_data;				// the room's setpoints, cameras, props ...
	INSTANCE_INDEX instance;			// the set's model: the room data's prop marked so (-1: none)
	SCRIPT_SET_ARCH script_set;			// its animation script set (-1: none)
	ModelAnimations animations;
	int scripts[32];					// the room data's animation scripts (-1: none)
	SceneLight* lights[128];			// the room data's lights
	int light_count;
	SceneLight* active_lights[128];		// the lights the objects are lit with (setup_lights)
	int active_light_count;
	Vector ambient;						// the ambient colour (setup_lights)
	int single_light;					// the light used alone with use_single_light
	bool use_single_light;				// never set: setup_lights would light with lights[single_light] alone, no ambient
	BaseCamera* camera;
	CharacterPlacements character_slots;
	bool behavior_started;				// the flagged behavior's character was looked for
	bool scripts_started;				// a landing, goods cart or character script plays
	bool sequence_ended;				// on_sequence_ended
	bool character_selected;			// the flagged behavior's character was selected (supt/Support: no arrival text)
	CharacterObject* characters[64];
	PropObject* props[128];
	int prop_count;
	LightBulb* bulbs[512];
	int bulb_count;
	RoomShips ships;
	RoomScriptList ambient_scripts;		// type 1 (started with the sequence's flag 04)
	RoomScriptList ambient_scripts2;	// type 2 (played as type 5 scripts)
	RoomScriptList ambient_scripts3;	// type 3
	RoomButton* buttons[128];
	int button_count;
	bool moving;						// the camera is moving
	float duration;						// seconds
	bool skippable_move;				// the camera move (to a dealer, NavBar) ends at once when the transitions are skipped
	float time;
	RoomCameraState target;
	RoomCameraState start;
	RoomCameraCallback callback;		// at the end of the move
	uintptr_t user1;
	uintptr_t user2;
	int track;							// the camera track (next_camera_track; 0: none)
	unsigned int unknown13A8;			// only cleared
};

inline void RoomShips::create_slots(RoomObject* room)
{
	const OwnerVector<ShipPlaceInfo>& placements = room->room_data->shipPlacements;
	count = placements.count();
	ships.resize(count, RoomShip());
	for (int i = 0; i < count; i++)
	{
		ships[i].init(room, placements[i]);
	}
}

#endif // LANCER_GF_ROOMCONTROL_H
