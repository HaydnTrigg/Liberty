#pragma once

#ifndef LANCER_GF_SCRIPT_H
#define LANCER_GF_SCRIPT_H

#include <windows.h>

#include <list>

#include <Common/Csys.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <THORN/ThornInterface.h>

#include "gf/ThornComponent.h"

/*
 * gf/Script.h
 *
 * A Thorn script played in a room for a script sequence (gf/Script.cpp,
 * gf/ScriptSequence.h): an entity class of gf/Script*.h for each entity of
 * the script, bound to the script engine (thorn.dll's IScriptEngine); the
 * sounds of its events, loaded when it starts; its time and the fade to black
 * at its end. The entities of the script are found by their index (the
 * hardpoint connections) or by type and label (the references).
 *
 * The template names of the special entities and of the room's props are the
 * names a script gives its entities; gf/ScriptSound.cpp, gf/ObjectProp.cpp and
 * gf/ObjectDeformable.cpp compare with them too.
 */

class RoomObject;
class SupportObject;
class CharacterObject;
class CharacterBindings;
struct ScriptSequence;
struct Thorn_Sound;
struct ICamera;

namespace Archetype
{
	struct ISound;
}

namespace Sound
{
	struct Source;
}

// The special entities of a script.
inline constexpr const char* BackgroundAmbient = "BackgroundAmbient";
inline constexpr const char* BackgroundMusic = "BackgroundMusic";
inline constexpr const char* PlayerShip = "PlayerShip";
inline constexpr const char* PlayerShipSound = "PlayerShipSound";
inline constexpr const char* PlayerShipEngines = "PlayerShipEngines";
inline constexpr const char* PlayerShipHover = "PlayerShipHover";
inline constexpr const char* VoiceProfileName = "VoiceProfile";

// The generic lines a character says in its own words (CharacterObject::get_line).
inline constexpr const char* CharacterLine1 = "$BGCS_My_Faction_ML";
inline constexpr const char* CharacterLine2 = "$BGCS_My_Faction_FM";
inline constexpr const char* CharacterLine3 = "$BGCS_Faction_Rebuff_ML";
inline constexpr const char* CharacterLine4 = "$BGCS_Faction_Rebuff_FM";
inline constexpr const char* CharacterLine5 = "$BGCS_Base_Name";
inline constexpr const char* CharacterLine6 = "$BGCS_Base_Run_By";

// The props a room's base fills in (gf/ObjectProp.cpp: Universe::IBase's ships and terrains).
inline constexpr const char* ShipSml01 = "$ship_sml_01";
inline constexpr const char* ShipSml02 = "$ship_sml_02";
inline constexpr const char* ShipSml03 = "$ship_sml_03";
inline constexpr const char* ShipMdm01 = "$ship_mdm_01";
inline constexpr const char* ShipMdm02 = "$ship_mdm_02";
inline constexpr const char* ShipMdm03 = "$ship_mdm_03";
inline constexpr const char* ShipLrg01 = "$ship_lrg_01";
inline constexpr const char* ShipLrg02 = "$ship_lrg_02";
inline constexpr const char* ShipLrg03 = "$ship_lrg_03";
inline constexpr const char* TerrainTiny = "$terrain_tiny";
inline constexpr const char* TerrainSml = "$terrain_sml";
inline constexpr const char* TerrainMdm = "$terrain_mdm";
inline constexpr const char* TerrainLrg = "$terrain_lrg";
inline constexpr const char* TerrainDyna01 = "$terrain_dyna_01";
inline constexpr const char* TerrainDyna02 = "$terrain_dyna_02";

// What a START_SOUND event of the script plays.
struct ScriptSoundInfo
{
	Archetype::ISound*	arch = nullptr;		// the sound entity's
	Thorn_Sound*		entity;
	U32					start;				// the event's time
	U32					end;				// its time + duration
	bool				loop = false;		// the event's THORN_LOOP_SOUND
	bool				spatial = false;	// the entity's THORN_3D_SOUND
};

// A sound of the script: loaded when the script starts; a voice line's sound
// is made then and played by the event (ThornScript::play_sound).
struct ScriptSound
{
	ScriptSoundInfo		info;
	S32					event_id;
	Sound::Source*		instance;			// a voice line's, made ahead
	bool				loaded;
};

struct ThornScript
{
	ThornScript();
	~ThornScript();

	void reset();
	void set_owner(RoomObject* room, ScriptSequence* sequence);
	void stop();

	// The entity classes, one for each entity of the script.
	Thorn_Component* create_scene(int index, const ThornEntity& entity);
	Thorn_Component* create_marker(int index, const ThornEntity& entity);
	Thorn_Component* create_monitor(int index, const ThornEntity& entity);
	Thorn_Component* create_camera(int index, const ThornEntity& entity);
	Thorn_Component* create_camera_reference(int index, const ThornEntity& entity);
	Thorn_Component* create_compound(int index, const ThornEntity& entity);
	Thorn_Component* create_deformable(int index, const ThornEntity& entity);
	Thorn_Component* create_sound(int index, const ThornEntity& entity);
	Thorn_Component* create_player_engine_sound(int index, const ThornEntity& entity);
	Thorn_Component* create_sound_reference(int index, const ThornEntity& entity);
	Thorn_Component* create_light(int index, const ThornEntity& entity);
	Thorn_Component* create_light_reference(int index, const ThornEntity& entity);
	Thorn_Component* create_psys(int index, const ThornEntity& entity);
	Thorn_Component* create_player_engine_psys(int index, const ThornEntity& entity);
	void create_components();

	// A "special/" marker to the room's setpoint of the trigger.
	void place_marker(const ThornEntity& entity, Thorn_Component* marker);

	// A "camera/" camera to the room's camera.
	void place_camera(const ThornEntity& entity, Thorn_Component* camera, const ThornCameraProperties& props);

	// A compound's model: a prop of the room's set, the player's ship or a
	// new prop.
	void load_compound(int index, SupportObject*& object, INSTANCE_INDEX& instance, SCRIPT_SET_ARCH& scripts, Csys& origin,
		S32& category, bool& owned);

	// An actor: the player, a vendor, a bound character, the sequence's or a
	// new one.
	CharacterObject* load_character(const ThornEntity& entity, const char* actor);

	// The sound of an event (false: the event plays no sound entity).
	bool get_sound_info(S32 event_id, ScriptSoundInfo& info);
	void load_sounds();
	void start_sounds();
	// The time the engine is advanced by for the script's voice lines (as
	// shipped: the remaining time of the finished rebuff lines, gf/Script.cpp).
	int get_sound_overrun();
	void stop_sounds();
	void remove_sound(Sound::Source* sound);
	Sound::Source* play_sound(U32 id, int offset);

	void start(IScriptEngine* engine, const char* name, int binding_method, bool looping, bool keep_script,
		bool place_entities, int camera_priority, bool fade_out, const char* trigger, bool room_props,
		bool sequence_volume);

	// True when the script is over.
	bool update(int ms);

	// The engine stopped and started again.
	void restart();

	// Every entity drawn with the room's camera.
	void draw(ICamera* camera);

	// The entity's engine instance (dis)connected (its hardpoint events).
	void set_connected(int entity, bool connected);

	void finish();

	// That part (0 - 1) of what is left of the script played at once.
	void advance(float fraction);

	float get_player_floor_height() const
	{
		return player_floor_height;
	}

	// The entity of the type and label (nullptr: none).
	Thorn_Component* find(ThornEntityType type, const char* label)
	{
		for (int i = 0; i < component_count; i++)
		{
			Thorn_Component* component = components[i];
			if (component != nullptr && component->matches(type, label))
			{
				return component;
			}
		}
		return nullptr;
	}

	Csys					csys;				// the frame of the scene
	RoomObject*				room;
	ScriptSequence*			sequence;
	CharacterBindings*		bindings;
	IScriptEngine*			engine;
	U32						duration;			// the engine's
	bool					finished;
	bool					stopped;
	Thorn_Component**		components;			// new[]; the entities by their index
	int						component_count;
	int						binding_method;		// how actors bind: 0, 1 the first character, 2 by name
	bool					looping;
	bool					keep_script;		// the actors' scripts kept when they are bound (begin / end_scripted)
	bool					place_entities;		// the entities to their positions in the script
	int						camera_priority;	// of the script's cameras
	bool					room_props;			// the props made for the script go to the room, not the sequence
	bool					fade_out;			// to black at the end
	bool					faded;
	bool					done;
	bool					sequence_volume;	// the sound entities follow the scripts' volume
	bool					player_bound;
	Csys					player_csys;
	float					player_floor_height;
	HANDLE					deformable;			// the player character's (IDeformable)
	SupportObject*			player;
	char*					trigger;			// what the script is applied on (a character's setpoint name)
	char*					name;
	std::list<ScriptSound>	sounds;
};

// That many parents up from the instance.
INSTANCE_INDEX ThornScript_GetAncestor(INSTANCE_INDEX instance, int levels);

// The scripts of the script's motions requested from (released to) the
// character script manager (gf/CharacterInfo.h).
void ThornScript_RequestMotionScripts(IScriptEngine* engine, bool request);

// Whether the script plays the room's background ambience / music (either
// pointer may be nullptr).
void ThornScript_FindBackgroundSounds(IScriptEngine* engine, bool* ambient, bool* music);

// Reads every entity of the script and does nothing else.
void ThornScript_VisitEntities(IScriptEngine* engine, bool value);

#endif // LANCER_GF_SCRIPT_H
