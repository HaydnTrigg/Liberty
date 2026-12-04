#include <list>
#include <vector>

#include <Common/CostumeHint.h>
#include <Common/FmtStr.h>
#include <Server/ControllerMessages.h>
#include <Server/pub.h>

#include "ContentInternal.h"
#include "MissionBases.h"
#include "MissionScript/MissionScript.h"

/*
 * MissionScenes.cpp
 *
 * What a story mission shows the player in the bases: its rtcs (the scenes
 * of the mission state played in a base room, MissionRtc) and its ambient
 * scripts (MissionAmbiScene), started when the player enters the base and
 * ended when he leaves it; and the objectives and costume hints sent when he
 * launches.
 */

// Plays an rtc's scene in the player's base (the base must be the scene's).
void MissionBase::start_rtc(MissionRtc& rtc)
{
	SceneInfo* scene = new SceneInfo;
	BaseInfo* base;

	if (FindPlayer(owner_client) && (base = owner_player->get_base()) != nullptr && scene->load(rtc.file) &&
		base->base == scene->base)
	{
		if (scene->text && IsNullID(owner_player->get_mission()))
		{
			scene->text = scene->mission_text;
		}
		scene->rtc = NextSerialNumber();
		rtc.scene = base->start_scene(*scene, owner_client, id);
		rtc.info = scene;
	}
	else
	{
		delete scene;
	}
}

// Ends the scenes of the rtcs and forgets them.
void MissionBase::end_rtcs()
{
	BaseInfo* base = nullptr;

	if (FindPlayer(owner_client))
	{
		base = owner_player->get_base();
	}

	for (MissionRtc& rtc : rtcs)
	{
		if (rtc.info)
		{
			if (base && rtc.scene != -1)
			{
				base->end_scene(rtc.scene, nullptr);
				rtc.scene = -1;
			}
			delete rtc.info;
			rtc.info = nullptr;
		}
	}

	rtcs.clear();
}

// CONTROLLER_MSG_BASE_ENTER: the rtcs start, the ambient scripts of the base
// are created, the nav path's objectives are sent.
void MissionBase::base_enter(const ControllerArgs& args)
{
	for (MissionRtc& rtc : rtcs)
	{
		if (rtc.scene == -1)
		{
			start_rtc(rtc);
		}
	}

	for (MissionAmbiScene& script : ambi_scenes)
	{
		if (script.base == args.id)
		{
			AmbientScriptDescription description;

			description.room = script.room;
			description.name = script.script;
			description.loop = false;
			description.client = owner_client;
			script.ambient = pub::GF::AmbientScriptCreate(description);
		}
	}

	if (!state_loaded && nav_path.active)
	{
		nav_path.plan_path();
		nav_path.send_path_objectives(false, false);
	}
	else if (state_loaded)
	{
		update_objectives();
		state_loaded = false;
	}

	fire_event(CONTROLLER_MSG_BASE_ENTER, &args);
}

// CONTROLLER_MSG_BASE_EXIT: the scenes end (the played rtcs go), the ambient
// scripts too.
void MissionBase::base_exit(const ControllerArgs& args)
{
	BaseInfo* base = FindBaseInfo(args.id);

	if (base)
	{
		for (std::list<MissionRtc>::iterator rtc = rtcs.begin(); rtc != rtcs.end();)
		{
			if (rtc->info)
			{
				base->end_scene(rtc->scene, nullptr);
				rtc->scene = -1;
				delete rtc->info;
				rtc->info = nullptr;
			}

			if (rtc->played)
			{
				rtc = rtcs.erase(rtc);
			}
			else
			{
				++rtc;
			}
		}
	}

	for (MissionAmbiScene& script : ambi_scenes)
	{
		script.end_ambient_script();
	}

	fire_event(CONTROLLER_MSG_BASE_EXIT, &args);
}

// CONTROLLER_MSG_GF_OBJ_SELECTED: the player selected a character of a
// running rtc: it ends its behaviour and the rtc counts as played.
void MissionBase::obj_select(const ControllerArgs& args)
{
	for (MissionRtc& rtc : rtcs)
	{
		if (!rtc.played && !rtc.repeatable && FindPlayer(owner_client) && rtc.info && !rtc.info->actors.empty())
		{
			BaseInfo* base = owner_player->get_base();

			if (base)
			{
				RoomInfo* room = base->find_room(location);
				std::list<Character>::iterator character;

				if (room && room->find_character(rtc.info->actors.front().fixture, owner_client, character) &&
					character->handle == args.id)
				{
					character->set_behavior(static_cast<unsigned long>(-1));
					rtc.played = true;
				}
			}
		}
	}

	fire_event(CONTROLLER_MSG_GF_OBJ_SELECTED, &args);
}

// An rtc is played (Act_RemoveRTC): its character ends its behaviour.
void MissionBase::end_rtc(const TString<128>& file)
{
	for (MissionRtc& rtc : rtcs)
	{
		if (rtc.file == file.data && FindPlayer(owner_client))
		{
			BaseInfo* base = owner_player->get_base();

			if (base)
			{
				RoomInfo* room = base->find_room(location);
				std::list<Character>::iterator character;

				if (room && rtc.info && !rtc.info->actors.empty() && FindPlayer(owner_client) &&
					room->find_character(rtc.info->actors.front().fixture, owner_client, character))
				{
					character->set_behavior(static_cast<unsigned long>(-1));
				}
			}
			rtc.played = true;
		}
	}
}

// CONTROLLER_MSG_LOCATION_EXIT: the player left a room: the played rtcs end
// (the actors of the others in that room stay) and go.
void MissionBase::location_exit(const ControllerArgs& args)
{
	if (!FindPlayer(owner_client))
	{
		return;
	}

	BaseInfo* base = owner_player->get_base();

	if (base)
	{
		std::vector<SceneActor> keep;

		for (const MissionRtc& rtc : rtcs)
		{
			if (!rtc.played && rtc.info && rtc.info->location == args.id)
			{
				keep.insert(keep.end(), rtc.info->actors.begin(), rtc.info->actors.end());
			}
		}

		for (std::list<MissionRtc>::iterator rtc = rtcs.begin(); rtc != rtcs.end();)
		{
			if (rtc->played == true && rtc->info)
			{
				base->end_scene(rtc->scene, &keep);
				rtc->scene = -1;
				delete rtc->info;
				rtc->info = nullptr;
				rtc = rtcs.erase(rtc);
			}
			else
			{
				++rtc;
			}
		}
	}

	fire_event(CONTROLLER_MSG_LOCATION_EXIT, &args);
}

// CONTROLLER_MSG_PLAYER_LAUNCHED: the costumes of the dialogs' lines are
// hinted to the player's client, the objectives sent.
void MissionBase::on_player_launched(const void* data)
{
	if (static_cast<const PlayerLaunchedMessage*>(data)->client != owner_client)
	{
		return;
	}

	for (const Costume& costume : player_costumes)
	{
		CostumeHint hint;

		hint.costume = costume;
		pub::Player::LoadHint(owner_client, hint);
	}

	fire_event(CONTROLLER_MSG_PLAYER_LAUNCHED, data);
	if (!nav_path.active)
	{
		update_objectives();
	}
	else
	{
		nav_path.plan_path();
		hide_objectives();
		nav_path.send_path_objectives(false, false);
	}
	state_loaded = false;
}

// CONTENT_MSG_MISSION_STARTED (a mission of the player starts): the first rtc
// with an offer that has not been played starts again from the beginning;
// with no mission (0) the player's first objective is sent once more,
// flagged as new.
void MissionBase::on_mission_started(const void* data)
{
	const unsigned int mission = *static_cast<const unsigned int*>(data);

	if (FindPlayer(owner_client) && owner_player->ship && mission != id)
	{
		MissionRtc replay;

		for (std::list<MissionRtc>::iterator rtc = rtcs.begin(); rtc != rtcs.end(); ++rtc)
		{
			BaseInfo* base;

			if (rtc->info && rtc->info->text && !rtc->played && (base = owner_player->get_base()) != nullptr)
			{
				replay.file = rtc->file;
				replay.repeatable = rtc->repeatable;
				base->end_scene(rtc->scene, nullptr);
				rtc->scene = -1;
				delete rtc->info;
				rtc->info = nullptr;
				rtcs.erase(rtc);
				break;
			}
		}

		if (replay.file.len != 0)
		{
			start_rtc(replay);
			rtcs.push_back(replay);
		}
	}

	if (mission == 0)
	{
		MissionPlayer* player = find_player(owner_client);

		if (player)
		{
			MissionObjective* objective = player->objectives.front();
			int type = objective->objective.unknown00;

			objective->set_type(type | 0x30);
			player->set_resending(true);
			player->send_objectives();
			player->set_resending(false);
			objective->set_type(type);
		}
	}
}
