#pragma once

#ifndef LANCER_GF_SCRIPTSEQUENCE_H
#define LANCER_GF_SCRIPTSEQUENCE_H

#include <windows.h>

#include <list>
#include <string>

#include <Common/Csys.h>
#include <Common/FmtStr.h>
#include <THORN/ThornInterface.h>

#include "Interface/Event.h"
#include "gf/CharacterBindings.h"
#include "gf/Script.h"

/*
 * gf/ScriptSequence.h
 *
 * The script sequences of the rooms (gf/ScriptSequence.cpp): the scripted
 * scenes of the bases - the cutscenes, the bar's characters, the mission
 * offers. A sequence plays Thorn scripts (gf/Script.h) one after the other,
 * the next one by the type of the last, with the mission offer's dialog and
 * its answer in between, and for its time sets the letterbox, the music, the
 * room camera and the player's character (begin / end).
 *
 * The controller (scriptSequences) keeps every sequence, updates them, fades
 * the volume of the scripts' sounds and skips the cutscenes on USER_CANCEL
 * (Event::Handler). PerfOptions' skip_transition_scripts skips the
 * transitions (ScriptSequence_SetTransitions).
 */

class RoomObject;
class SupportObject;
class NN_OfferDialog;
struct ICamera;

struct ScriptSequence;

// The callback a sequence calls when it ends (aborted: skipped).
typedef void (*ScriptSequenceCallback)(uintptr_t user1, uintptr_t user2, bool aborted);

// What a script of a sequence is: which script follows it (ScriptSequence::
// next_index) and what the sequence opens for it.
enum SequenceScriptType
{
	SCRIPT_NEXT = 0,		// the next script follows
	SCRIPT_OFFER = 1,		// the mission offer's dialog opens; the answer's scripts follow
	SCRIPT_ACCEPTED = 2,	// played when the offer is accepted
	SCRIPT_DECLINED = 3,	// played when the offer is declined
	SCRIPT_INFO = 4,		// the offer's information dialog opens; played when it is accepted
	SCRIPT_END = 5,			// the sequence stays on it
	SCRIPT_GROUP = 6,		// played for a group member who is not the group's leader
};

// A script of a sequence: the script file, the frame of the scene and how the
// sequence goes on after it.
struct SequenceScript
{
	SequenceScript();
	~SequenceScript();

	// A new script (the engine loaded again if there was one).
	ThornScript* load(RoomObject* room, ScriptSequence* sequence);

	void stop()
	{
		if (script != nullptr)
		{
			script->stop();
		}
	}

	ThornScript*		script;
	IScriptEngine*		engine;			// ThornScriptLoad
	char*				name;			// the file (malloc_strcpy)
	Csys				csys;			// the frame of the scene
	int					type;			// a SequenceScriptType
};

// An object a sequence's scripts made, by its name in the script (the
// sequence deletes them).
struct SequenceObject
{
	SupportObject*		object;
	std::string			name;
};

struct ScriptSequence
{
	ScriptSequence();
	~ScriptSequence();

	void set_name(const char* name);
	void add_script(const char* name, int type, const Csys& csys, IScriptEngine* engine);

	// A script at the identity frame (type 0: the next script follows).
	void add_script(const char* name, int type = 0)
	{
		Csys csys;
		csys.set_identity();
		add_script(name, type, csys, nullptr);
	}

	void set_offer(int type, U32 mission, U32 response, const FmtStr& text, const FmtStr& info);
	void start();
	void start_script(int index);

	// The room camera kept, the music and the other sounds faded, the
	// scripts' sounds loaded.
	void begin();

	// What begin changed set back.
	void end(bool aborted);

	void open_offer(bool accept, bool decline);
	void close_offer();

	// The offer's dialog closed (close_offer's and the dialog callbacks' part).
	void close_offer_dialog();

	void add_object(SupportObject* object, const char* name);
	void release_objects();
	void set_object_connected(INSTANCE_INDEX instance, bool connected);
	void add_character(SupportObject* character, const char* name);

	// The character of that name (nullptr: none, or no name).
	SupportObject* find_character(const char* name);

	// How many scripts on the next of the types is.
	int find_next(const int* types, int count);
	int next_index();

	// True when the sequence is over.
	bool update(int ms);

	// The current script started again.
	void restart();

	// That part (0 - 1) of what is left of the current script played at once.
	void advance(float fraction);

	void set_binding_method(int value)
	{
		binding_method = value;
	}

	void set_looping(bool value)
	{
		looping = value;
	}

	void set_keep_script(bool value)
	{
		keep_script = value;
	}

	void set_letterbox(bool value)
	{
		letterbox = value;
	}

	void set_place_entities(bool value)
	{
		place_entities = value;
	}

	void set_restore_camera(bool value)
	{
		restore_camera = value;
	}

	void set_fade_ambience(bool value)
	{
		fade_ambience = value;
	}

	void set_fade_music(bool value)
	{
		fade_music = value;
	}

	void set_sequence_volume(bool value)
	{
		sequence_volume = value;
	}

	void set_restore_player(bool value)
	{
		restore_player = value;
	}

	void set_freeze_time(bool value)
	{
		freeze_time = value;
	}

	void set_camera_priority(int value)
	{
		camera_priority = value;
	}

	void set_room_props(bool value)
	{
		room_props = value;
	}

	void set_transition(bool value)
	{
		transition = value;
	}

	void set_callback(ScriptSequenceCallback function, uintptr_t user1, uintptr_t user2)
	{
		callback = function;
		this->user1 = user1;
		this->user2 = user2;
	}

	int						binding_method;		// how the scripts' actors bind (gf/Script.h)
	bool					looping;			// the scripts loop
	bool					keep_script;		// the actors keep their scripts while the sequence drives them
	bool					letterbox;			// (true) the letterbox, the mouse off and skipping on USER_CANCEL
	bool					fade_out;			// every script fades to black at its end (always the last one with a location)
	bool					place_entities;		// (true) the entities to their positions in the scripts
	bool					restore_camera;		// (true) the room camera set back at the end
	bool					fade_ambience;		// the ambience and the scripts' sounds faded (unless a script plays the ambience)
	bool					fade_music;			// the music faded (unless a script plays the music)
	bool					fixed_fade;			// the fades: to -20 dB in 2.5 s, not the view's ducking
	bool					sequence_volume;	// the scripts' sounds follow the controller's volume
	bool					restore_player;		// (true) the player's character put back at the end
	bool					freeze_time;		// (true) Support_FreezeTime as each script starts
	int						camera_priority;	// of the scripts' cameras
	bool					room_props;			// the props the scripts make go to the room
	bool					skippable;			// (true)
	bool					transition;			// PerfOptions' skip_transition_scripts skips it
	ScriptSequenceCallback	callback;			// (end)
	uintptr_t				user1;
	uintptr_t				user2;
	U32						rtc;				// IServer::RTCDone
	U32						location;
	bool					ended;				// (true)
	bool					started;
	bool					skipping;
	bool					referable;			// the running script's entities can be referenced (ScriptSequenceController::find)
	bool					player_bound;
	Csys					player_csys;
	float					player_floor_height;
	HANDLE					deformable;			// the player character's (IDeformable)
	SupportObject*			player;
	Csys					camera_csys;		// the room camera's, kept by begin
	float					camera_fov;
	float					camera_znear;
	float					camera_zfar;
	bool					plays_ambient;		// a script plays the background ambience
	bool					plays_music;		// a script plays the background music
	RoomObject*				room;
	SequenceScript*			scripts;			// new[32]
	int						capacity;
	int						count;
	int						current;			// -1: none
	bool					running;
	int						offer_type;
	U32						mission;
	U32						response_type;		// the type of the player's MissionResponse (the offer's responseType)
	FmtStr					offer_text;
	FmtStr					offer_info;
	bool					offer_open;
	bool					offer_answered;
	bool					offer_accepted;
	NN_OfferDialog*			offer_dialog;
	bool					info_open;
	bool					info_closed;
	NN_OfferDialog*			info_dialog;
	CharacterBindings		bindings;
	char*					name;
	std::list<SequenceObject>	characters;
	std::list<SequenceObject>	objects;
};

class ScriptSequenceController : public Event::Handler
{
public:
	~ScriptSequenceController();

	// USER_CANCEL: the cutscenes skipped.
	bool handle(int event) override;

	void init();
	void shutdown();
	ScriptSequence* create(RoomObject* room, bool referable);
	void update(int ms);

	// The current scripts of the room's started sequences drawn with the
	// room's camera.
	void draw(RoomObject* room, ICamera* camera);

	// An entity of the scripts the sequences are playing (nullptr: none).
	Thorn_Component* find(ThornEntityType type, const char* label);

	// No letterboxed sequence is unskippable.
	bool all_skippable();

	void destroy(ScriptSequence* sequence);
	void clear();

	static float default_fade_time();

	// The volume (dB) of the scripts' sounds.
	float get_volume()
	{
		return volume;
	}

	// At once.
	void set_volume(float volume);

	// Faded over the time (seconds < 0: the default fade time).
	void fade_volume(float target, float seconds);

	// True when the volume changed.
	bool update_volume(float dt);

	// The fade's target and rate as they are (ScriptSequence::begin / end).
	void set_fade(float target, float rate)
	{
		target_volume = target;
		fade_rate = rate;
	}

	std::list<ScriptSequence*>	sequences;
	float						volume = 0.0f;			// dB
	float						last_volume = 0.0f;
	float						target_volume = 0.0f;
	float						fade_rate = 0.0f;		// dB per second
	bool						volume_changed = false;
};

// Made at start-up and never destroyed (gf/ScriptSequence.cpp).
extern ScriptSequenceController& scriptSequences;

// PerfOptions' skip_transition_scripts: below 0.5 the transition scripts are
// skipped.
void ScriptSequence_SetTransitions(float value);

// True if the transition scripts are skipped.
bool ScriptSequence_GetTransitions();

#endif // LANCER_GF_SCRIPTSEQUENCE_H
