#include <string.h>

#include <algorithm>
#include <list>

#include <Common/CharacterDescriptions.h>
#include <Common/FmtStr.h>

#include "GcsClasses.h"
#include "MissionScript/MissionScript.h"

/*
 * ActionsMission.cpp
 *
 * The actions of the story missions on the mission itself: its end, the
 * save points, the triggers, the rtcs and ambient scenes of its bases, the
 * objectives the player is shown (the "NN" objectives and the nav path),
 * the title and the offer, its random encounters, the reputation change
 * request, and the switches of the content around it (the NPC comm lines,
 * the random population and its attacks).
 */

namespace
{
	// The text shown when a save point saves the game.
	const unsigned int IDS_GAME_SAVED = 0x762;

	// What Act_NNPath::read hands pub::System::EnumerateObjects: the position
	// of the first object of the system with the name.
	struct NNPathObjectFinder : public pub::System::SysObjEnumerator
	{
		NNPathObjectFinder(const TString<48>& name) : name(name), found(false)
		{
		}

		// False: found, stop.
		bool operator()(const pub::System::SysObj& object) override
		{
			if (found || _stricmp(object.nickname, name))
			{
				return true;
			}

			position = object.position;
			found = true;
			return false;
		}

		TString<48> name;
		Vector position;
		bool found;
	};
}

// ---- The mission's end and save points -------------------------------------

Act_ChangeState::Act_ChangeState(MissionBase* mission) : TriggerAction(mission), state(-1), text(1)
{
}

void Act_ChangeState::read(INI_Reader& ini)
{
	state = mission->parse_state(ini.get_value_string(0));
	if (!ini.is_value_empty(1))
	{
		text = ini.get_value_int(1);
	}
}

bool Act_ChangeState::execute()
{
	mission->set_result(state, text);
	return true;
}

Act_Save::Act_Save(MissionBase* mission) : TriggerAction(mission), text(1)
{
}

void Act_Save::read(INI_Reader& ini)
{
	save.id = CreateID(ini.get_value_string(0));
	if (!ini.is_value_empty(1))
	{
		text = ini.get_value_int(1);
	}
}

// The mission remembers the save point; the player is told and the game
// saved.
bool Act_Save::execute()
{
	mission->at_save_point = true;
	mission->save_trigger = save;

	FmtStr message;
	message.begin_mad_lib(IDS_GAME_SAVED);
	message.end_mad_lib();
	pub::Player::DisplayMissionMessage(mission->owner_client, message, MISSION_MESSAGE_OBJECTIVE, true);
	pub::Save(mission->owner_client, text);
	return true;
}

// ---- Triggers -------------------------------------------------------------

Act_ActTrig::Act_ActTrig(MissionBase* mission) : TriggerAction(mission), target("")
{
}

void Act_ActTrig::read(INI_Reader& ini)
{
	target.id = CreateID(ini.get_value_string(0));
}

// The trigger is activated after the events of this one (MissionBase::
// pending_triggers: the trigger to activate and the trigger that asked).
bool Act_ActTrig::execute()
{
	mission->pending_triggers.insert(std::map<unsigned int, unsigned int>::value_type(target.id, trigger.id));
	return true;
}

Act_DeactTrig::Act_DeactTrig(MissionBase* mission) : TriggerAction(mission), target("")
{
}

void Act_DeactTrig::read(INI_Reader& ini)
{
	target.id = CreateID(ini.get_value_string(0));
}

bool Act_DeactTrig::execute()
{
	mission->deactivate_trigger(target.id);
	return true;
}

Act_DebugMsg::Act_DebugMsg(MissionBase* mission) : TriggerAction(mission), text("")
{
}

void Act_DebugMsg::read(INI_Reader& ini)
{
	text = ini.get_value_string();
}

bool Act_DebugMsg::execute()
{
	return true;
}

// ---- Rtcs and ambient scenes ----------------------------------------------

Act_AddAmbient::Act_AddAmbient(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_AddAmbient::read(INI_Reader& ini)
{
	scene.script = ini.get_value_string(0);
	pub::GetBaseID(scene.base, ini.get_value_string(2));
	scene.room = pub::GF::FindLocation(scene.base, ini.get_value_string(1));
}

bool Act_AddAmbient::execute()
{
	AmbientScriptDescription description;
	description.room = scene.room;
	description.loop = false;
	description.name = scene.script.data;
	description.client = mission->owner_client;

	scene.ambient = pub::GF::AmbientScriptCreate(description);
	mission->ambi_scenes.push_back(scene);
	return true;
}

Act_RemoveAmbient::Act_RemoveAmbient(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_RemoveAmbient::read(INI_Reader& ini)
{
	script = ini.get_value_string(0);
}

// Ends the first of the mission's ambient scenes of that script.
bool Act_RemoveAmbient::execute()
{
	for (std::list<MissionAmbiScene>::iterator it = mission->ambi_scenes.begin(); it != mission->ambi_scenes.end(); ++it)
	{
		if (!_stricmp(it->script, script))
		{
			pub::GF::AmbientScriptDestroy(&it->ambient);
			mission->ambi_scenes.erase(it);
			break;
		}
	}
	return true;
}

Act_AddRTC::Act_AddRTC(MissionBase* mission) : TriggerAction(mission), file(""), repeatable(false)
{
}

void Act_AddRTC::read(INI_Reader& ini)
{
	file = ini.get_value_string(0);
	if (!ini.is_value_empty(1) && !_stricmp(ini.get_value_string(1), "repeatable"))
	{
		repeatable = true;
	}
}

bool Act_AddRTC::execute()
{
	MissionRtc rtc;
	rtc.file = file;
	rtc.repeatable = repeatable;
	mission->start_rtc(rtc);
	mission->rtcs.push_back(rtc);
	return true;
}

Act_RemoveRTC::Act_RemoveRTC(MissionBase* mission) : TriggerAction(mission), rtc("")
{
}

void Act_RemoveRTC::read(INI_Reader& ini)
{
	rtc = ini.get_value_string(0);
}

bool Act_RemoveRTC::execute()
{
	mission->end_rtc(rtc);
	return true;
}

// ---- The mission's lists --------------------------------------------------

Act_DisableFriendlyFire::Act_DisableFriendlyFire(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_DisableFriendlyFire::read(INI_Reader& ini)
{
	for (unsigned int i = 0; !ini.is_value_empty(i); i++)
	{
		names.push_back(TString<48>(ini.get_value_string(i)));
	}
}

bool Act_DisableFriendlyFire::execute()
{
	std::list<TString<48>>& excused = mission->friendly_fire_excused;
	for (const TString<48>& name : names)
	{
		auto same = [&name](const TString<48>& other) { return other == name.data; };
		if (std::find_if(excused.begin(), excused.end(), same) == excused.end())
		{
			excused.push_back(name);
		}
	}
	return true;
}

Act_DisableEnc::Act_DisableEnc(MissionBase* mission) : TriggerAction(mission), encounter("")
{
}

void Act_DisableEnc::read(INI_Reader& ini)
{
	encounter = ini.get_value_string(0);
}

bool Act_DisableEnc::execute()
{
	for (MissionRandomEncounter& random : mission->random_encounters)
	{
		if (random.name == encounter.data)
		{
			random.enabled = false;
		}
	}
	return true;
}

Act_EnableEnc::Act_EnableEnc(MissionBase* mission) : TriggerAction(mission), encounter("")
{
}

void Act_EnableEnc::read(INI_Reader& ini)
{
	encounter = ini.get_value_string(0);
}

// The encounter starts over with its parameters.
bool Act_EnableEnc::execute()
{
	for (MissionRandomEncounter& random : mission->random_encounters)
	{
		if (random.name == encounter.data)
		{
			random.pzr->reset(random.params);
			random.enabled = true;
		}
	}
	return true;
}

Act_RepChangeRequest::Act_RepChangeRequest(MissionBase* mission) : TriggerAction(mission)
{
}

// The system, then up to 49 reputation groups.
void Act_RepChangeRequest::read(INI_Reader& ini)
{
	pub::GetSystemID(request.system, ini.get_value_string(0));

	for (unsigned int i = 1; !ini.is_value_empty(i) && i < 50; i++)
	{
		unsigned int group = static_cast<unsigned int>(-1);
		pub::Reputation::GetReputationGroup(group, ini.get_value_string(i));
		request.groups.insert(group);
	}
	request.pending = true;
}

bool Act_RepChangeRequest::execute()
{
	mission->rep_request = request;
	return true;
}

// ---- Objectives, title and offer ------------------------------------------

Act_SetNNHidden::Act_SetNNHidden(MissionBase* mission) : TriggerAction(mission), show(false), objective("")
{
}

void Act_SetNNHidden::read(INI_Reader& ini)
{
	objective.id = CreateID(ini.get_value_string(0));
	show = !ini.get_value_bool(1);
}

// "all" hides every objective; false if the objective is not there.
bool Act_SetNNHidden::execute()
{
	if (objective.id == CreateID("all"))
	{
		mission->hide_objectives();
		return true;
	}

	mission->nav_path.reset();
	return mission->show_objective(objective, show);
}

Act_SetNNObj::Act_SetNNObj(MissionBase* mission) : TriggerAction(mission), objective(""), state(0x3A)
{
}

void Act_SetNNObj::read(INI_Reader& ini)
{
	objective.id = CreateID(ini.get_value_string(0));
	if (!ini.is_value_empty(1))
	{
		const char* kind = ini.get_value_string(1);
		if (!_stricmp(kind, "HISTORY"))
		{
			state = 0x12A;
		}
		else if (!_stricmp(kind, "OBJECTIVE"))
		{
			state = 0x11A;
		}
		else if (!_stricmp(kind, "OBJECTIVE_HISTORY"))
		{
			state = 0x13A;
		}
	}
}

// The objective is the only one shown (the nav path ends).
bool Act_SetNNObj::execute()
{
	mission->nav_path.reset();
	mission->hide_objectives();
	mission->set_objective_state(objective, state);
	mission->show_objective(objective, true);
	mission->update_objectives();
	return true;
}

Act_SetNNState::Act_SetNNState(MissionBase* mission) : TriggerAction(mission), objective(""), state(4)
{
}

void Act_SetNNState::read(INI_Reader& ini)
{
	objective.id = CreateID(ini.get_value_string(0));

	const char* value = ini.get_value_string(1);
	if (!_stricmp("ACTIVE", value))
	{
		state = 1;
	}
	else if (!_stricmp("INACTIVE", value))
	{
		state = 4;
	}
	else if (!_stricmp("COMPLETE", value))
	{
		state = 3;
	}
	else if (!_stricmp("FAILED", value))
	{
		state = 2;
	}
}

bool Act_SetNNState::execute()
{
	mission->set_objective_state(objective, state);
	return true;
}

Act_GiveNNObjs::Act_GiveNNObjs(MissionBase* mission) : TriggerAction(mission)
{
}

bool Act_GiveNNObjs::execute()
{
	mission->update_objectives();
	return true;
}

Act_NNIds::Act_NNIds(MissionBase* mission) : TriggerAction(mission), ids(1), type(MISSION_MESSAGE_OBJECTIVE_HISTORY)
{
}

void Act_NNIds::read(INI_Reader& ini)
{
	ids = ini.get_value_int(0);

	if (!ini.is_value_empty(1))
	{
		const char* kind = ini.get_value_string(1);
		if (!_stricmp(kind, "OBJECTIVE"))
		{
			type = MISSION_MESSAGE_OBJECTIVE;
		}
		else if (!_stricmp(kind, "HISTORY"))
		{
			type = MISSION_MESSAGE_HISTORY;
		}
		else if (!_stricmp(kind, "OBJECTIVE_HISTORY"))
		{
			type = MISSION_MESSAGE_OBJECTIVE_HISTORY;
		}
	}
}

bool Act_NNIds::execute()
{
	FmtStr text;
	text.begin_mad_lib(ids);
	text.end_mad_lib();
	pub::Player::DisplayMissionMessage(mission->owner_client, text, type, true);
	return true;
}

Act_NNPath::Act_NNPath(MissionBase* mission) : TriggerAction(mission), system(0)
{
}

// The ids of the path's objectives, then "x, y, z [, system]" or "object,
// system" (the object's position in the system's file).
void Act_NNPath::read(INI_Reader& ini)
{
	path_ids = ini.get_value_int(0);
	arrival_ids = ini.get_value_int(1);

	if (!ini.is_value_empty(4))
	{
		position.x = ini.get_value_float(2);
		position.y = ini.get_value_float(3);
		position.z = ini.get_value_float(4);
		if (!ini.is_value_empty(5))
		{
			pub::GetSystemID(system, ini.get_value_string(5));
		}
	}
	else if (!ini.is_value_empty(2))
	{
		object = ini.get_value_string(2);
		if (!ini.is_value_empty(3))
		{
			pub::GetSystemID(system, ini.get_value_string(3));

			NNPathObjectFinder finder(object);
			if (pub::System::EnumerateObjects(system, finder) == 0)
			{
				position = finder.found ? finder.position : Vector(0.0f, 0.0f, 0.0f);
			}
		}
	}
}

// The mission's nav path (in the player's system when the action names
// none); false if the player is not in space.
bool Act_NNPath::execute()
{
	if (FindPlayer(mission->owner_client) == nullptr)
	{
		return false;
	}

	SystemInfo* player_system = mission->owner_player->get_system();
	if (player_system == nullptr)
	{
		return false;
	}

	MissionNavPath& path = mission->nav_path;
	path.reset();
	path.target_position = position;
	path.owner = mission;
	path.path_ids = path_ids;
	path.arrival_ids = arrival_ids;
	path.target_system = !IsNullID(system) ? system : player_system->get_id();
	if (object.len != 0)
	{
		path.target_name = object;
	}
	path.path_state = 1;
	path.active = true;
	return true;
}

Act_SetTitle::Act_SetTitle(MissionBase* mission) : TriggerAction(mission), text(0)
{
}

void Act_SetTitle::read(INI_Reader& ini)
{
	text = ini.get_value_int(0);
}

bool Act_SetTitle::execute()
{
	mission->mission_title.clear();
	mission->mission_title.begin_mad_lib(text);
	mission->mission_title.end_mad_lib();
	mission->update_objectives();
	return true;
}

Act_SetOffer::Act_SetOffer(MissionBase* mission) : TriggerAction(mission), text(0)
{
}

void Act_SetOffer::read(INI_Reader& ini)
{
	text = ini.get_value_int(0);
}

// The offer is shown in the player's log unless it is no text (0 or 1).
bool Act_SetOffer::execute()
{
	FmtStr& offer = mission->mission_offer;
	offer.clear();
	offer.begin_mad_lib(text);
	offer.end_mad_lib();
	if (offer.strid != 1 && offer.strid != 0)
	{
		pub::Player::DisplayMissionMessage(mission->owner_client, offer, MISSION_MESSAGE_HISTORY, true);
	}
	mission->update_objectives();
	return true;
}

// ---- The switches of the content ------------------------------------------

Act_GCSClamp::Act_GCSClamp(MissionBase* mission) : TriggerAction(mission), clamp(false)
{
}

void Act_GCSClamp::read(INI_Reader& ini)
{
	clamp = ini.get_value_bool(0);
}

bool Act_GCSClamp::execute()
{
	SetGcsDisabled(clamp);
	return true;
}

Act_HostileClamp::Act_HostileClamp(MissionBase* mission) : TriggerAction(mission), clamp(true)
{
}

// The switch is stored negated: "Act_HostileClamp = true" turns the clamp
// off.
void Act_HostileClamp::read(INI_Reader& ini)
{
	clamp = !ini.get_value_bool(0);
}

bool Act_HostileClamp::execute()
{
	SetHostileClamp(clamp);
	return true;
}

Act_RandomPop::Act_RandomPop(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_RandomPop::read(INI_Reader& ini)
{
	on = ini.get_value_bool(0);
}

bool Act_RandomPop::execute()
{
	SetRandomPop(on);
	return true;
}

Act_RandomPopSphere::Act_RandomPopSphere(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_RandomPopSphere::read(INI_Reader& ini)
{
	center.x = ini.get_value_float(0);
	center.y = ini.get_value_float(1);
	center.z = ini.get_value_float(2);
	radius = ini.get_value_float(3);

	const char* value = ini.get_value_string(4);
	if (!_stricmp(value, "on"))
	{
		state = 0;
	}
	else if (!_stricmp(value, "off"))
	{
		state = 1;
	}
}

// "on": the random population comes back into the sphere; "off": the sphere
// is kept free of it (in every system: the line names none).
bool Act_RandomPopSphere::execute()
{
	if (state == 0)
	{
		RemoveEncounterZone(0, center, radius);
	}
	else if (state == 1)
	{
		AddEncounterZone(0, center, radius);
	}
	return true;
}

Act_RpopAttClamp::Act_RpopAttClamp(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_RpopAttClamp::read(INI_Reader& ini)
{
	on = ini.get_value_bool(0);
}

bool Act_RpopAttClamp::execute()
{
	g_att_clamp = on;
	return true;
}

Act_RpopTLAttacksEnabled::Act_RpopTLAttacksEnabled(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_RpopTLAttacksEnabled::read(INI_Reader& ini)
{
	on = ini.get_value_bool(0);
}

bool Act_RpopTLAttacksEnabled::execute()
{
	SetTradelaneAttacks(on);
	return true;
}
