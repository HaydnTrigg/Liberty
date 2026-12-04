#include <math.h>
#include <string.h>

#include <Common/Common.h>
#include <DALib/DALib.h>
#include <Deformable2/IDeformable.h>
#include <Server/IServer.h>

#include "Interface/KeyMap.h"
#include "Interface/Win3D.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/Sound.h"
#include "gf/CharacterInfo.h"
#include "gf/LocationController.h"
#include "gf/PropObject.h"
#include "gf/RoomControl.h"
#include "gf/ScriptSequence.h"
#include "network/ServerConnect.h"
#include "nn/KnowledgeMap.h"
#include "nn/NN_ArrivalText.h"
#include "nn/NN_NavMap.h"
#include "nn/NN_OfferDialog.h"
#include "nn/Player.h"
#include "supt/BaseCamera.h"
#include "supt/Support.h"
#include "supt/SupportHandler.h"
#include "supt/SupportObject.h"

/*
 * gf/ScriptSequence.cpp
 *
 * The script sequences of the rooms. A sequence plays its scripts one after
 * the other - the next by the type of the last one (next_index), with the
 * mission offer's dialog and its answer in between - and for its time sets
 * the letterbox, fades the music and the ambience, keeps the room camera and
 * the player's character and puts them back at the end (begin / end). The
 * controller keeps every sequence, updates them, fades the volume of the
 * scripts' sounds and skips the cutscenes on USER_CANCEL.
 */

ScriptSequenceController& scriptSequences = *new ScriptSequenceController;

namespace
{
	// A sequence has room for this many scripts.
	constexpr int MAX_SEQUENCE_SCRIPTS = 32;

	// The fixed fades of the music and the ambience (ScriptSequence::fixed_fade).
	constexpr float FADE_LEVEL = -20.0f;
	constexpr float FADE_TIME = 2.5f;

	// The view's ducking (Sound_FadeMusic / Sound_FadeAmbience: the level and
	// the time of Sound_GetDefaults).
	constexpr float DUCKING = 1e10f;

	// The knowledge map's flag of an object that is a zone.
	constexpr unsigned char KNOWLEDGE_ZONE = 0x20;

	// The offer type of a group mission in multiplayer.
	constexpr int OFFER_GROUP_MISSION = 3;

	// PerfOptions' skip_transition_scripts.
	bool skipTransitionScripts = false;

	void SetLetterbox(bool on)
	{
		Letterbox_Set(on ? 1.0f : 0.0f, 3.0f);
		Mouse_SetEnabled(!on);
	}

	// The offer's dialog answered: 0 accepted, 1 declined. A group member's
	// acceptance of a group mission is told only when there is no group
	// offer; the dialog stays open until the group's offer arrives.
	void OfferAnswered(void* user, int result)
	{
		ScriptSequence* sequence = static_cast<ScriptSequence*>(user);
		const bool group_mission = !SinglePlayer() && sequence->offer_type == OFFER_GROUP_MISSION;

		if (result == 0)
		{
			if (!sequence->offer_answered)
			{
				sequence->offer_answered = true;
				sequence->offer_accepted = true;
				if (!group_mission || !groupMissionOffer)
				{
					if (group_mission)
					{
						groupMissionSequence = sequence;
					}
					g_pServer->MissionResponse(sequence->mission, sequence->response_type, sequence->offer_accepted, clientID);
				}
			}
			if (!group_mission || groupMissionOffer)
			{
				sequence->close_offer_dialog();
			}
		}
		else if (result == 1)
		{
			if (!sequence->offer_answered)
			{
				sequence->offer_answered = true;
				sequence->offer_accepted = false;
				g_pServer->MissionResponse(sequence->mission, sequence->response_type, false, clientID);
			}
			sequence->close_offer_dialog();
		}
	}

	// The offer's information dialog closed.
	void InfoClosed(void* user, int result)
	{
		ScriptSequence* sequence = static_cast<ScriptSequence*>(user);
		sequence->info_closed = true;
		if (sequence->info_open)
		{
			delete sequence->info_dialog;
			sequence->info_dialog = nullptr;
			if (sequence->letterbox)
			{
				SetLetterbox(true);
			}
			sequence->scripts[sequence->current].script->finish();
			sequence->info_open = false;
		}
	}

	// The current script stopped and the next one chosen; true when none is
	// left.
	bool NextScript(ScriptSequence& sequence)
	{
		sequence.scripts[sequence.current].stop();
		sequence.current = sequence.next_index();
		if (sequence.current >= sequence.count)
		{
			sequence.current = -1;
			return true;
		}
		return false;
	}
}

void ScriptSequence_SetTransitions(float value)
{
	skipTransitionScripts = !(value >= 0.5);
}

bool ScriptSequence_GetTransitions()
{
	return skipTransitionScripts;
}

SequenceScript::SequenceScript()
{
	script = nullptr;
	engine = nullptr;
	name = nullptr;
	csys.set_identity();
	type = SCRIPT_NEXT;
}

SequenceScript::~SequenceScript()
{
	if (script != nullptr)
	{
		script->stop();
	}
	malloc_strfree(&name);
	ThornScriptDestroy(&engine);
	delete script;
}

// A script that ran before is deleted and its engine loaded again: the
// engine starts from the beginning.
ThornScript* SequenceScript::load(RoomObject* room, ScriptSequence* sequence)
{
	if (script != nullptr)
	{
		ThornScriptDestroy(&engine);
		delete script;
		script = nullptr;
		engine = ThornScriptLoad(name);
	}
	script = new ThornScript;
	script->set_owner(room, sequence);
	script->csys = csys;
	return script;
}

ScriptSequence::ScriptSequence()
{
	binding_method = 0;
	looping = false;
	keep_script = false;
	letterbox = true;
	fade_out = false;
	place_entities = true;
	restore_camera = true;
	fade_ambience = false;
	fade_music = false;
	fixed_fade = false;
	sequence_volume = false;
	restore_player = true;
	freeze_time = true;
	camera_priority = 0;
	room_props = false;
	skippable = true;
	transition = false;
	location = 0;
	rtc = 0;
	callback = nullptr;
	user1 = 0;
	user2 = 0;
	referable = false;
	started = false;
	skipping = false;
	ended = true;
	player_bound = false;
	player = nullptr;
	player_csys.set_identity();
	player_floor_height = 0;
	deformable = nullptr;
	plays_ambient = false;
	plays_music = false;
	room = nullptr;
	scripts = nullptr;
	capacity = 0;
	count = 0;
	current = -1;
	running = false;
	offer_type = 0;
	mission = 0;
	response_type = 0;
	offer_open = false;
	offer_answered = false;
	offer_accepted = false;
	offer_dialog = nullptr;
	info_open = false;
	info_closed = false;
	info_dialog = nullptr;
	name = nullptr;
}

// A sequence that has not ended ends as aborted; its objects and characters
// are deleted.
ScriptSequence::~ScriptSequence()
{
	if (!ended)
	{
		end(true);
	}

	delete[] scripts;
	scripts = nullptr;

	delete offer_dialog;
	offer_dialog = nullptr;
	malloc_strfree(&name);

	release_objects();
	for (SequenceObject& character : characters)
	{
		delete character.object;
		character.object = nullptr;
	}
	characters.clear();
}

void ScriptSequence::set_name(const char* name)
{
	malloc_strfree(&this->name);
	malloc_strcpy(&this->name, name);
}

// The script with its type and frame; the engine given (a character's
// sequence passes its own) or loaded by the name. Its length is kept for
// supt/Support (scriptDuration).
void ScriptSequence::add_script(const char* name, int type, const Csys& csys, IScriptEngine* engine)
{
	if (count == capacity)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Too many scripts in a sequence, %s skipped\n", __FILE__, __LINE__, name);
		return;
	}
	SequenceScript& script = scripts[count];
	malloc_strcpy(&script.name, name);
	script.type = type;
	script.csys = csys;
	script.engine = engine != nullptr ? engine : ThornScriptLoad(script.name);
	scriptDuration = script.engine->get_duration();
	count++;
}

void ScriptSequence::set_offer(int type, U32 mission, U32 response, const FmtStr& text, const FmtStr& info)
{
	offer_type = type;
	this->mission = mission;
	response_type = response;
	offer_text = text;
	offer_info = info;
}

void ScriptSequence::start()
{
	RefreshLoadingProgress();
	started = true;
	begin();
	start_script(0);
	running = true;
}

// The script loaded and started; an offer's dialog (the answers the
// scripts after it allow) or the information dialog opened.
void ScriptSequence::start_script(int index)
{
	RefreshLoadingProgress();
	current = index;
	SequenceScript& entry = scripts[index];
	entry.load(room, this);
	entry.script->bindings = &bindings;

	// The last script before a change of location fades out.
	bool last = fade_out;
	if (location != 0 && next_index() >= count)
	{
		last = true;
	}

	entry.script->start(entry.engine, entry.name, binding_method, looping, keep_script, place_entities, camera_priority,
		last, name, room_props, sequence_volume);

	if (transition && skipTransitionScripts && started && skippable)
	{
		skipping = true;
	}

	if (freeze_time)
	{
		Support_FreezeTime();
	}

	if (!player_bound && entry.script->player_bound)
	{
		player_bound = true;
		player_csys = entry.script->player_csys;
		player_floor_height = entry.script->get_player_floor_height();
		deformable = entry.script->deformable;
		player = entry.script->player;
	}

	if (entry.type == SCRIPT_OFFER)
	{
		bool accept = false;
		bool decline = false;
		for (int i = current + 1; i < count; i++)
		{
			const int type = scripts[i].type;
			if (type != SCRIPT_ACCEPTED && type != SCRIPT_DECLINED && type != SCRIPT_INFO && type != SCRIPT_GROUP)
			{
				break;
			}
			if (type == SCRIPT_ACCEPTED || type == SCRIPT_INFO)
			{
				accept = true;
			}
			else if (type == SCRIPT_DECLINED)
			{
				decline = true;
			}
		}
		if (!accept && !decline)
		{
			accept = true;
			decline = true;
		}

		if (!offer_open)
		{
			open_offer(accept, decline);
			if (letterbox)
			{
				SetLetterbox(false);
			}
			offer_open = true;
			offer_answered = false;
			offer_accepted = false;
		}
	}

	if (entry.type == SCRIPT_INFO && !info_open)
	{
		unsigned char flags;
		int id;
		if (KnowledgeMap_FindObject(offer_info, id, flags))
		{
			NavMap_SetPendingSystem(id, (flags & KNOWLEDGE_ZONE) != 0);
		}
		info_dialog = static_cast<NN_OfferDialog*>(Win3D_CreateWindow("ScriptSequence_InfoDialog", "NN_OfferDialog", nullptr, 0));
		info_dialog->open(4, offer_info, true, InfoClosed, this);
		if (letterbox)
		{
			SetLetterbox(false);
		}
		info_open = true;
		info_closed = false;
	}
}

void ScriptSequence::begin()
{
	RefreshLoadingProgress();

	BaseCamera* camera = room->camera;
	camera_csys.set_transform(camera->get_transform());
	camera_fov = camera->get_fovx();
	camera_znear = camera->get_znear();
	camera_zfar = camera->get_zfar();

	// The scripts' motion scripts requested; whether a script plays the
	// ambience or the music itself.
	plays_ambient = false;
	plays_music = false;
	for (int i = 0; i < count; i++)
	{
		IScriptEngine* engine = scripts[i].engine;
		bool ambient;
		bool music;
		ThornScript_RequestMotionScripts(engine, true);
		ThornScript_FindBackgroundSounds(engine, &ambient, &music);
		ThornScript_VisitEntities(engine, true);
		if (ambient)
		{
			plays_ambient = true;
		}
		if (music)
		{
			plays_music = true;
		}
	}

	RefreshLoadingProgress();
	CharacterInfo_GetManager()->load_requested_scripts();

	if (fade_ambience && !plays_ambient)
	{
		if (fixed_fade)
		{
			Sound_FadeAmbience(3, FADE_LEVEL, FADE_TIME);
			scriptSequences.set_fade(FADE_LEVEL, FADE_TIME);
		}
		else
		{
			Sound_FadeAmbience(3, DUCKING, DUCKING);
			float level;
			Sound_GetDefaults(&level, nullptr, nullptr);
			scriptSequences.fade_volume(level, -1.0f);
		}
	}

	if (fade_music && !plays_music)
	{
		if (fixed_fade)
		{
			Sound_FadeMusic(3, FADE_LEVEL, FADE_TIME);
		}
		else
		{
			Sound_FadeMusic(3, DUCKING, DUCKING);
		}
	}

	if (letterbox)
	{
		Letterbox_Set(1.0f, 3.0f);
		SupportHandler_Set();
		Mouse_SetEnabled(false);
	}
	ended = false;
}

// A sequence with a location leaves for it (space, or another room); else
// the player's character, the letterbox, the sounds and the room camera are
// set back. The server is told of a finished cutscene, the callback called.
void ScriptSequence::end(bool aborted)
{
	if (ended)
	{
		return;
	}

	RefreshLoadingProgress();

	bool leaving = false;
	if (location != 0)
	{
		if (location != SpaceflightLocationID.id)
		{
			if (locationController.is_room_loaded(location))
			{
				locationController.play_room_sounds(location);
				locationController.go_to_location_later(location, 0, false);
			}
			else
			{
				locationController.go_to_location_later(location, 0, true);
			}
		}
		else
		{
			Support_EndInSpaceflight();
		}
		FadeToBlack_SetAlpha(1.0f);
		Support_FreezeTime();
		leaving = true;
	}

	if (restore_player && !leaving && player_bound)
	{
		DALib::Deform->set_position(deformable, player_csys.pos);
		DALib::Deform->set_orientation(deformable, player_csys.orient);
		player->set_floor_height(player_floor_height);
	}

	if (letterbox && !leaving)
	{
		Letterbox_Set(0.0f, 3.0f);
		SupportHandler_Clear();
		Mouse_SetEnabled(true);
		room->on_sequence_ended();
	}

	if (fade_ambience && !leaving)
	{
		if (fixed_fade)
		{
			Sound_FadeAmbience(3, 0.0f, FADE_TIME);
			scriptSequences.set_fade(0.0f, FADE_TIME);
		}
		else
		{
			Sound_FadeAmbience(3, 0.0f, DUCKING);
			scriptSequences.fade_volume(0.0f, -1.0f);
		}
	}
	if (fade_music && !leaving)
	{
		Sound_FadeMusic(3, 0.0f, fixed_fade ? FADE_TIME : DUCKING);
	}

	if (restore_camera && !leaving)
	{
		BaseCamera_SetTransform(room->camera, camera_csys.get_transform());
		BaseCamera_SetFov(room->camera, camera_fov);
		BaseCamera_SetZNear(room->camera, camera_znear);
		BaseCamera_SetZFar(room->camera, camera_zfar);
	}

	for (int i = 0; i < count; i++)
	{
		IScriptEngine* engine = scripts[i].engine;
		ThornScript_VisitEntities(engine, false);
		ThornScript_RequestMotionScripts(engine, false);
	}

	ended = true;
	if (rtc != 0)
	{
		g_pServer->RTCDone(clientID, rtc);
	}
	if (callback != nullptr)
	{
		callback(user1, user2, aborted);
	}
}

void ScriptSequence::close_offer_dialog()
{
	if (!offer_open)
	{
		return;
	}

	delete offer_dialog;
	offer_dialog = nullptr;
	if (letterbox)
	{
		SetLetterbox(true);
	}
	scripts[current].script->finish();
	offer_open = false;
}

void ScriptSequence::close_offer()
{
	groupMissionSequence = nullptr;
	close_offer_dialog();
}

// The dialog's mode and text by the offer's type.
void ScriptSequence::open_offer(bool accept, bool decline)
{
	offer_dialog = static_cast<NN_OfferDialog*>(Win3D_CreateWindow("ScriptSequence_OfferDialog", "NN_OfferDialog", nullptr, 0));

	FmtStr text;
	int mode = 0;
	switch (offer_type)
	{
	case 1:
		mode = 1;
		text = offer_text;
		break;
	case 2:
		mode = 2;
		text = offer_info;
		break;
	case OFFER_GROUP_MISSION:
		mode = 0;
		text = offer_text;
		break;
	case 4:
		mode = 3;
		text = offer_text;
		break;
	default:
		text = offer_text;
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Invalid offer type %d\n", __FILE__, __LINE__, offer_type);
		break;
	}

	offer_dialog->open(mode, text, !decline, OfferAnswered, this);
}

void ScriptSequence::add_object(SupportObject* object, const char* name)
{
	objects.push_back({ object, name != nullptr ? name : "" });
}

void ScriptSequence::release_objects()
{
	for (SequenceObject& entry : objects)
	{
		delete entry.object;
		entry.object = nullptr;
	}
	objects.clear();
}

// The prop of the engine instance held by a hardpoint of a script (it is
// not deleted with the sequence's objects' instances).
void ScriptSequence::set_object_connected(INSTANCE_INDEX instance, bool connected)
{
	for (SequenceObject& entry : objects)
	{
		if (entry.object->get_instance() == instance)
		{
			static_cast<PropObject*>(entry.object)->connected = connected;
			return;
		}
	}
}

void ScriptSequence::add_character(SupportObject* character, const char* name)
{
	characters.push_back({ character, name != nullptr ? name : "" });
}

SupportObject* ScriptSequence::find_character(const char* name)
{
	if (name == nullptr)
	{
		return nullptr;
	}

	for (const SequenceObject& entry : characters)
	{
		if (_stricmp(entry.name.c_str(), name) == 0)
		{
			return entry.object;
		}
	}
	return nullptr;
}

// How many scripts on the next script of one of the types is (past the
// last one if there is none).
int ScriptSequence::find_next(const int* types, int count)
{
	const int remaining = this->count - current - 1;
	for (int i = 1; i <= remaining; i++)
	{
		const int type = scripts[current + i].type;
		for (int j = 0; j < count; j++)
		{
			if (type == types[j])
			{
				return i;
			}
		}
	}
	return remaining + 1;
}

// The script that follows the current one: the next for SCRIPT_NEXT; after
// an offer the accepted or the declined scripts (a group member's when he is
// not the leader) once it is answered; the current one while an offer or the
// information dialog waits and for SCRIPT_END.
int ScriptSequence::next_index()
{
	static const int accepted[] = { SCRIPT_NEXT, SCRIPT_ACCEPTED, SCRIPT_INFO };
	static const int declined[] = { SCRIPT_NEXT, SCRIPT_DECLINED };
	static const int group[] = { SCRIPT_NEXT, SCRIPT_GROUP };

	int step = 0;
	switch (scripts[current].type)
	{
	case SCRIPT_NEXT:
		step = 1;
		break;

	case SCRIPT_OFFER:
		if (offer_answered)
		{
			if (!offer_accepted)
			{
				step = find_next(declined, 2);
			}
			else if (SinglePlayer() || offer_type != OFFER_GROUP_MISSION)
			{
				step = find_next(accepted, 3);
			}
			else if (groupMissionOffer)
			{
				step = groupMissionLeader != clientID ? find_next(group, 2) : find_next(accepted, 3);
			}
		}
		break;

	case SCRIPT_ACCEPTED:
		step = find_next(accepted, 3);
		break;

	case SCRIPT_DECLINED:
		step = find_next(declined, 2);
		break;

	case SCRIPT_INFO:
		if (info_closed)
		{
			step = find_next(accepted, 3);
		}
		break;

	case SCRIPT_GROUP:
		step = find_next(group, 2);
		break;

	default:
		break;
	}
	return current + step;
}

// Skipping runs every script to its end at once, up to an offer or the
// information dialog; the current script then runs for the time. The
// sequence ends after its last script.
bool ScriptSequence::update(int ms)
{
	if (!started)
	{
		return false;
	}
	if (!running)
	{
		return true;
	}

	bool done = false;
	while (skipping && !done)
	{
		scripts[current].script->finish();
		scripts[current].script->update(0);
		done = NextScript(*this);
		if (!done)
		{
			const int type = scripts[current].type;
			if (type == SCRIPT_OFFER || type == SCRIPT_INFO)
			{
				skipping = false;
			}
			start_script(current);
		}
	}

	if (!done && scripts[current].script->update(ms))
	{
		done = NextScript(*this);
		if (!done)
		{
			start_script(current);
		}
	}

	if (done)
	{
		end(false);
		current = -1;
		running = false;
	}
	return !running;
}

void ScriptSequence::restart()
{
	scripts[current].script->restart();
	started = true;
}

void ScriptSequence::advance(float fraction)
{
	if (started)
	{
		scripts[current].script->advance(fraction);
	}
}

// As shipped this deletes the sequences; the controller is never destroyed
// (scriptSequences), shutdown deletes them.
ScriptSequenceController::~ScriptSequenceController()
{
	clear();
}

void ScriptSequenceController::init()
{
	add(USER_CANCEL);
}

void ScriptSequenceController::shutdown()
{
	clear();
	remove(USER_CANCEL);
}

ScriptSequence* ScriptSequenceController::create(RoomObject* room, bool referable)
{
	ScriptSequence* sequence = new ScriptSequence;
	sequence->scripts = new SequenceScript[MAX_SEQUENCE_SCRIPTS];
	sequence->capacity = MAX_SEQUENCE_SCRIPTS;
	sequence->count = 0;
	sequence->room = room;
	sequence->referable = referable;
	sequences.push_back(sequence);
	return sequence;
}

// The sequences that are over are deleted; when the volume changed, the
// sound entities of the scripts that follow it are told.
void ScriptSequenceController::update(int ms)
{
	for (auto it = sequences.begin(); it != sequences.end();)
	{
		ScriptSequence* sequence = *it;
		if (sequence->update(ms))
		{
			delete sequence;
			it = sequences.erase(it);
		}
		else
		{
			++it;
		}
	}

	if (!update_volume(static_cast<float>(ms * 0.001)))
	{
		return;
	}

	for (ScriptSequence* sequence : sequences)
	{
		if (!sequence->sequence_volume || sequence->current == -1)
		{
			continue;
		}

		ThornScript* script = sequence->scripts[sequence->current].script;
		if (script == nullptr)
		{
			continue;
		}
		for (int i = 0; i < script->component_count; i++)
		{
			if (script->components[i] != nullptr)
			{
				script->components[i]->update_sound();
			}
		}
	}
}

void ScriptSequenceController::draw(RoomObject* room, ICamera* camera)
{
	for (ScriptSequence* sequence : sequences)
	{
		if (sequence->room == room && sequence->started)
		{
			sequence->scripts[sequence->current].script->draw(camera);
		}
	}
}

Thorn_Component* ScriptSequenceController::find(ThornEntityType type, const char* label)
{
	for (ScriptSequence* sequence : sequences)
	{
		if (!sequence->referable || sequence->current == -1)
		{
			continue;
		}

		ThornScript* script = sequence->scripts[sequence->current].script;
		if (script == nullptr)
		{
			continue;
		}
		if (Thorn_Component* component = script->find(type, label))
		{
			return component;
		}
	}
	return nullptr;
}

// The letterboxed sequences skip (those that may); the arrival text is
// finished.
bool ScriptSequenceController::handle(int event)
{
	if (event != USER_CANCEL)
	{
		return false;
	}

	bool skipped = false;
	for (ScriptSequence* sequence : sequences)
	{
		if (sequence->letterbox)
		{
			if (sequence->started && sequence->skippable)
			{
				sequence->skipping = true;
			}
			skipped = true;
		}
	}
	if (!skipped)
	{
		return false;
	}

	ArrivalText_Finish();
	return true;
}

bool ScriptSequenceController::all_skippable()
{
	for (ScriptSequence* sequence : sequences)
	{
		if (sequence->letterbox && !sequence->skippable)
		{
			return false;
		}
	}
	return true;
}

void ScriptSequenceController::destroy(ScriptSequence* sequence)
{
	for (auto it = sequences.begin(); it != sequences.end(); ++it)
	{
		if (*it == sequence)
		{
			delete sequence;
			sequences.erase(it);
			return;
		}
	}
}

void ScriptSequenceController::clear()
{
	for (auto it = sequences.begin(); it != sequences.end();)
	{
		delete *it;
		it = sequences.erase(it);
	}
}

// The music's fade time.
float ScriptSequenceController::default_fade_time()
{
	float time;
	Sound_GetDefaults(nullptr, nullptr, &time);
	return time;
}

void ScriptSequenceController::set_volume(float volume)
{
	this->volume = volume;
	target_volume = volume;
	fade_rate = 0;
	volume_changed = true;
}

// Faded over the time (below 0: the view's ducking time).
void ScriptSequenceController::fade_volume(float target, float seconds)
{
	if (seconds < 0.0)
	{
		Sound_GetDefaults(nullptr, &seconds, nullptr);
	}
	target_volume = target;
	if (seconds > 0.0)
	{
		fade_rate = static_cast<float>(fabs(target - volume) / seconds);
	}
	else
	{
		fade_rate = 1000000.0f;
	}
}

bool ScriptSequenceController::update_volume(float dt)
{
	if (volume != target_volume && fade_rate != 0.0)
	{
		if (volume < target_volume)
		{
			volume += dt * fade_rate;
			if (volume > target_volume)
			{
				volume = target_volume;
			}
		}
		else if (volume > target_volume)
		{
			volume -= dt * fade_rate;
			if (volume < target_volume)
			{
				volume = target_volume;
			}
		}
	}

	bool changed = volume != last_volume || volume_changed;
	last_volume = volume;
	volume_changed = false;
	return changed;
}
