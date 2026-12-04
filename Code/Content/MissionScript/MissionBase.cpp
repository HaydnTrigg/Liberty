#include <stdio.h>
#include <string.h>

#include <list>
#include <map>
#include <vector>

#include <Common/FmtStr.h>
#include <Server/ControllerMessages.h>
#include <Server/Space/SpaceMessages.h>
#include <Server/pub.h>

#include "ContentInternal.h"
#include "Directives.h"
#include "GcsClasses.h"
#include "MissionBases.h"
#include "MissionScript/MissionScript.h"

/*
 * MissionBase.cpp
 *
 * The base class of the story missions: its construction, the messages of
 * the mission (on_message) and the events they become for the triggers
 * (fire_event), the activation of the triggers, the timers, the result of
 * the mission (set_result / update_result: success succeed, failure fail) and what holds and
 * releases the player's ship. The rtcs and ambient scripts of the bases are
 * in MissionScenes.cpp, the mission's INI and the save game in
 * MissionState.cpp.
 */

MissionBase::MissionBase(const unsigned int& id, const pub::Controller::CreateParms* parms) : Mission(id, parms)
{
	const MissionCreateParms* create = static_cast<const MissionCreateParms*>(parms);

	unknown2B0 = false;
	story_cue = 0;
	state_num = 2;
	new_state_num = 2;
	player_held = false;
	state_loaded = false;
	set_client(create->client);
	story = create->owner;
	get_player(owner_client);
	script_time = 0.0f;
	result_text = 1;
}

MissionBase::~MissionBase()
{
	reset_triggers();
	end_rtcs();
	nags.delete_objects();
	friendly_fire_excused.clear();

	for (MissionAmbiScene& script : ambi_scenes)
	{
		script.end_ambient_script();
	}
	ambi_scenes.clear();
}

void MissionBase::end_mission()
{
	nags.delete_objects();
	timers.clear();

	if (!IsNullID(owner_player->get_ship_id()))
	{
		pub::AI::lock_maneuvers(owner_player->get_ship_id(), false);
	}

	for (std::map<unsigned int, MissionTrigger>::iterator trigger : active_triggers)
	{
		trigger->second.condition->deactivate();
	}

	end_rtcs();
	friendly_fire_excused.clear();
	random_encounters.clear();
	g_dialogs.clear();
	g_att_clamp = false;
	g_scan_clamp = false;

	// The random population as it is without a mission.
	SetTradelaneAttacks(true);
	SetRandomPop(true);
	ClearEncounterZones();
	SetHostileClamp(true);

	// The player may dock and use the trade lanes again; his music ends.
	if (FindPlayer(owner_client))
	{
		owner_player->set_dock(true, nullptr);
		owner_player->set_trade_lanes(true, nullptr);
		pub::Audio::CancelMusic(owner_client);
	}

	invulnerables.clear();
	decloaked_objects.clear();
	marked_objects.clear();
	Mission::end_mission();
}

int MissionBase::parse_state(const char* state)
{
	if (!_stricmp(state, "FAIL"))
	{
		return 0;
	}
	if (!_stricmp(state, "SUCCEED"))
	{
		return 1;
	}
	if (!_stricmp(state, "NO_STATE"))
	{
		return 2;
	}
	return -1;
}

// Makes a trigger active (once): its condition starts, and a condition that
// holds at once fires the trigger.
void MissionBase::activate_trigger(const unsigned int& id)
{
	std::map<unsigned int, MissionTrigger>::iterator trigger = triggers.find(id);
	if (trigger == triggers.end())
	{
		return;
	}

	for (std::map<unsigned int, MissionTrigger>::iterator active : active_triggers)
	{
		if (active->first == id)
		{
			return;
		}
	}

	MissionTrigger& value = trigger->second;
	value.activate();

	if (value.state == MissionTrigger::ACTIVE && value.condition->test(-1, nullptr))
	{
		value.state = MissionTrigger::COMPLETE;
		for (TriggerAction* action : value.actions)
		{
			action->execute();
		}

		if (value.repeatable)
		{
			value.activate();
		}
	}

	if (value.state != MissionTrigger::COMPLETE)
	{
		active_triggers.push_back(trigger);
	}
}

// Makes a trigger inactive again and drops its pending activation.
void MissionBase::deactivate_trigger(const unsigned int& id)
{
	for (std::list<std::map<unsigned int, MissionTrigger>::iterator>::iterator it = active_triggers.begin();
		it != active_triggers.end(); ++it)
	{
		if ((*it)->first == id && (*it)->second.state != MissionTrigger::COMPLETE)
		{
			(*it)->second.state = MissionTrigger::INACTIVE;
			active_triggers.erase(it);
			break;
		}
	}

	for (std::map<unsigned int, unsigned int>::iterator pending = pending_triggers.begin(); pending != pending_triggers.end();)
	{
		if (pending->first == id)
		{
			pending = pending_triggers.erase(pending);
		}
		else
		{
			++pending;
		}
	}
}

void MissionBase::on_message(int message, const void* data)
{
	if (!FindPlayer(owner_client))
	{
		return;
	}

	const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
	const unsigned int* values = static_cast<const unsigned int*>(data);

	switch (message)
	{
	case CONTROLLER_MSG_HEARTBEAT:
	{
		float time = *static_cast<const float*>(data);

		script_time += time;
		update_timers(time);
		fire_event(CONTROLLER_MSG_HEARTBEAT, &time);
		fire_event(CONTENT_MSG_SHIP_TETHER, nullptr);
		Mission::on_message(message, data);
		break;
	}

	case CONTROLLER_MSG_LOGOUT:
		reset_triggers();
		owner_player = FindPlayer(owner_client);
		if (!owner_player)
		{
			ended = true;
			set_client(0);
		}
		else
		{
			Mission::on_message(message, data);
		}
		break;

	case CONTROLLER_MSG_BASE_ENTER:
		if (args->client == owner_client)
		{
			base_enter(*args);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_BASE_EXIT:
		if (args->client == owner_client)
		{
			base_exit(*args);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_LOGIN:
	case CONTROLLER_MSG_SYSTEM_LOADED:
	case CONTROLLER_MSG_LOAD_GAME:
		break;

	case CONTROLLER_MSG_SCAN_CARGO:
	case CONTROLLER_MSG_COMM_COMPLETE:
	case CONTROLLER_MSG_DAMAGE:
	case CONTROLLER_MSG_TRADELANE_ENTER:
	case CONTROLLER_MSG_TRADELANE_LEAVE:
	case CONTROLLER_MSG_RTC_DONE:
	case CONTROLLER_MSG_JUMP_IN_COMPLETE:
	case CONTROLLER_MSG_LAUNCH_COMPLETE:
	case CONTROLLER_MSG_MANEUVER:
	case CONTENT_MSG_JUMPGATE_ACTIVATED:		// DockDenial
	case CONTENT_MSG_NPC_SYSTEM_EXIT:
	case CONTENT_MSG_ENCOUNTER_LAUNCHED:
	case CONTENT_MSG_RUMOR_HEARD:				// BaseSupport
	case CONTENT_MSG_SHIP_TETHER:
		fire_event(message, data);
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_MISSION_RESPONSE:
	{
		const MissionResponseMessage* response = static_cast<const MissionResponseMessage*>(data);
		if (response->client == owner_client && response->id == id)
		{
			on_mission_response(data);
		}
		Mission::on_message(message, data);
		break;
	}

	case CONTROLLER_MSG_POPUP_DIALOG:
		if (values[0] == owner_client)
		{
			// The answer to the dialog of the reputation offer (show_reputation_offer):
			// "yes" makes the player a friend of the groups.
			if (rep_request.offered)
			{
				if (values[1] & 1)
				{
					int rep = -1;

					pub::Player::GetRep(owner_client, rep);
					for (unsigned int group : rep_request.groups)
					{
						pub::Reputation::SetReputation(rep, group, REP_FRIENDLY);
					}
					rep_request.pending = false;
				}
				rep_request.offered = false;
			}
			fire_event(CONTROLLER_MSG_POPUP_DIALOG, data);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_OBJECT_DESTROYED:
		object_destroyed(data);
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_TRACTORED:
	{
		fire_event(CONTROLLER_MSG_TRACTORED, data);

		MissionLoot* loot = find_loot(static_cast<const TractoredMessage*>(data)->loot);
		if (loot)
		{
			loot->cargo_id = static_cast<const TractoredMessage*>(data)->id;
		}
		Mission::on_message(message, data);
		break;
	}

	case CONTROLLER_MSG_SYSTEM_EXIT:
		if (static_cast<const SystemExitMessage*>(data)->client == owner_client)
		{
			fire_event(CONTROLLER_MSG_SYSTEM_EXIT, data);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_PLAYER_LAUNCH:
		if (static_cast<const PlayerLaunchMessage*>(data)->client == owner_client)
		{
			fire_event(CONTROLLER_MSG_PLAYER_LAUNCH, data);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_LOCATION_ENTER:
		if (owner_client == args->client && FindPlayer(owner_client))
		{
			if (owner_player->get_base())
			{
				location = args->id;
			}
			fire_event(CONTROLLER_MSG_LOCATION_ENTER, data);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_LOCATION_EXIT:
		if (owner_client == args->client)
		{
			location_exit(*args);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_GF_OBJ_SELECTED:
		if (owner_client == args->client)
		{
			obj_select(*args);
		}
		Mission::on_message(message, data);
		break;

	case CONTROLLER_MSG_SYSTEM_ENTER:
		Mission::on_message(message, data);
		on_system_enter(data);
		show_reputation_offer(data);
		break;

	case CONTROLLER_MSG_WRITE_SAVE:
	{
		const ContentSaveData* save_data = static_cast<const ContentSaveData*>(data);

		if (save_data->client == owner_client && pub::SinglePlayer())
		{
			fprintf(save_data->file, "\n[MissionState]\n");
			save(save_data->file);
			Mission::on_message(message, data);
			fprintf(save_data->file, "\n[BStoryMissionDone]\n");
			at_save_point = false;
		}
		break;
	}

	case CONTROLLER_MSG_CHARACTER_LOADED:
	{
		const ContentLoadData* load_data = static_cast<const ContentLoadData*>(data);

		owner_player = FindPlayer(owner_client);
		if (!owner_player)
		{
			ended = true;
			set_client(0);
		}
		else if (load_data->client == owner_client)
		{
			INI_Reader::State state;

			load_data->ini->get_state(state);
			load_data->ini->reset();
			load(*load_data->ini);
			load_data->ini->set_state(state);
		}

		if (FindPlayer(owner_client))
		{
			Mission::on_message(message, data);
		}
		break;
	}

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
		Mission::on_message(message, data);
		if (static_cast<const PlayerLaunchedMessage*>(data)->client == owner_client)
		{
			on_player_launched(data);
		}
		break;

	case CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
		Mission::on_message(message, data);
		if (static_cast<const ShipDestroyedMessage*>(data)->client == owner_client)
		{
			fire_event(CONTROLLER_MSG_PLAYER_SHIP_DESTROYED, data);
		}
		break;

	case CONTROLLER_MSG_ABORT_MISSION:
		Mission::on_message(message, data);
		on_abort_mission(data);
		break;

	case CONTENT_MSG_MISSION_START:				// the story starts the mission
		activate_start_triggers();
		break;

	case CONTENT_MSG_MISSION_STARTED:			// a mission of the player starts (MPlayer)
		on_mission_started(data);
		Mission::on_message(message, data);
		break;

	case CONTENT_MSG_NPC_CREATED:
	{
		NpcShip* ship = *static_cast<NpcShip* const*>(data);

		if (ship->get_controller() == id)
		{
			add_ship(ship);
			set_pilot_params(ship, 0);
			fire_event(CONTENT_MSG_NPC_CREATED, data);
		}
		Mission::on_message(message, data);
		break;
	}

	case CONTENT_MSG_SHIP_TARGET:				// the text of the mission's result
	{
		const ShipTargetMessage* target = static_cast<const ShipTargetMessage*>(data);

		if (!target->unknown04)
		{
			if (target->target == 1)
			{
				result_text = 21602;
			}
			else
			{
				result_text = target->target;
			}
		}
		Mission::on_message(message, data);
		break;
	}

	case CONTENT_MSG_FRIENDLY_FIRE:				// the player's ship hit an object (SpaceSupport)
		if (FindPlayer(owner_client) && owner_player->get_mission() == id)
		{
			on_friendly_fire(static_cast<const AngerMessage*>(data));
		}
		break;

	default:
		Mission::on_message(message, data);
		break;
	}

	if (!ended)
	{
		if (!state_loaded && nav_path.active &&
			(owner_player->get_mission() == id || IsNullID(owner_player->get_mission())))
		{
			nav_path.handle_message(message, data);
		}
		nags.handle_message(message, data);
	}

	update_result();
}

// The mission's result (0 failed, 1 succeeded) and its text; a mission that
// has succeeded fails no more.
void MissionBase::set_result(int state, int text)
{
	if (unknown2B0 != true || state != 0)
	{
		new_state_num = state;
		result_text = text;
	}
}

void MissionBase::succeed()
{
	if (result_text && FindPlayer(owner_client))
	{
		if (result_text == 1)
		{
			result_text = 1231;
		}

		FmtStr text;

		text.begin_mad_lib(result_text);
		text.end_mad_lib();
		pub::Player::DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_SUCCEEDED, true);
		owner_player->add_rm_completed(7);
		reset_solars();
	}

	Mission::succeed();
}

void MissionBase::fail()
{
	if (result_text == 1)
	{
		result_text = 1042;
	}

	FmtStr text;

	text.begin_mad_lib(result_text);
	text.end_mad_lib();
	pub::Player::DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_FAILED, true);

	for (std::map<unsigned int, NpcShip*>::value_type& ship : npc_ships)
	{
		ship.second->set_quiet(true);
	}

	reset_solars();
	Mission::fail();
}

// The player's ship hit another object: an attack on a friend fails the
// mission (21600), one on a neutral as well (21603); the objects of
// "friendly_fire_excused" do not count.
void MissionBase::on_friendly_fire(const AngerMessage* args)
{
	if (FindPlayer(owner_client) && owner_player->ship && args->playerShip == owner_player->ship->get_id() && args->hostile == 1)
	{
		for (const TString<48>& name : friendly_fire_excused)
		{
			if (find_object_id(name) == args->object)
			{
				return;
			}
		}

		int target_rep;
		int attacker_rep;
		float attitude = 0.0f;

		pub::SpaceObj::GetRep(args->object, target_rep);
		pub::SpaceObj::GetRep(args->playerShip, attacker_rep);
		pub::Reputation::GetAttitude(target_rep, attacker_rep, attitude);
		if (attitude > ATTITUDE_NEUTRAL_MAX)
		{
			set_result(0, 21600);
		}
		else if (attitude >= ATTITUDE_NEUTRAL_MIN)
		{
			set_result(0, 21603);
		}
	}
}

// The result changed: succeeded (the owner hears of it) or failed.
void MissionBase::update_result()
{
	if (new_state_num == state_num)
	{
		return;
	}

	state_num = new_state_num;
	if (state_num == 0)
	{
		fail();
	}
	else if (state_num == 1)
	{
		succeed();
		if (story)
		{
			story->mission_event(MISSION_EVENT_END, story_state, id);
		}
	}
}

// An event for the active triggers that listen to it (a trigger that
// completes leaves the active list), then the triggers that were to be
// activated meanwhile (Act_ActTrig).
void MissionBase::fire_event(const int& event, const void* data)
{
	std::list<std::map<unsigned int, MissionTrigger>::iterator>::iterator it = active_triggers.begin();

	while (it != active_triggers.end())
	{
		MissionTrigger& trigger = (*it)->second;
		bool completed = false;

		for (int listened : trigger.events)
		{
			if (listened == event)
			{
				if (trigger.state == MissionTrigger::ACTIVE)
				{
					trigger.fire(event, data);
					completed = trigger.state == MissionTrigger::COMPLETE;
				}
				break;
			}
		}

		if (completed)
		{
			it = active_triggers.erase(it);
		}
		else
		{
			++it;
		}
	}

	while (!pending_triggers.empty())
	{
		activate_pending_trigger(pending_triggers.begin());
	}

	pending_triggers.clear();
}

// Counts the timers down; an expired one executes its action and goes.
void MissionBase::update_timers(float time)
{
	for (std::list<MissionTimer>::iterator timer = timers.begin(); timer != timers.end();)
	{
		timer->time -= time;
		if (timer->time <= 0.0f)
		{
			if (timer->action != nullptr)
			{
				timer->action->execute();
			}
			timer = timers.erase(timer);
		}
		else
		{
			++timer;
		}
	}
}

// CONTROLLER_MSG_ABORT_MISSION: the player abandoned the mission: its text,
// then the mission goes.
void MissionBase::on_abort_mission(const void* data)
{
	if (FindPlayer(owner_client) && *static_cast<const unsigned int*>(data) == owner_client && owner_player->get_mission() == id)
	{
		FmtStr text;

		text.begin_mad_lib(result_text);
		text.end_mad_lib();
		pub::Player::DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_FAILED, true);
		ended = true;
	}
}

void MissionBase::update_objective_resend(int message, const void* data)
{
	if (nav_path.active)
	{
		return;
	}
	Mission::update_objective_resend(message, data);
}

// CONTROLLER_MSG_MISSION_RESPONSE: the player accepted the mission offered
// (the story hears of it, a running mission of his ends, the reputation
// request is cleared, the attack and scan clamps go on) or declined it.
void MissionBase::on_mission_response(const void* data)
{
	const MissionResponseMessage* args = static_cast<const MissionResponseMessage*>(data);

	if (args->accepted && FindPlayer(owner_client))
	{
		{
			FmtStr text;

			pub::Player::DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_START, true);
		}

		fire_event(CONTROLLER_MSG_MISSION_RESPONSE, args);
		if (story)
		{
			story->mission_event(MISSION_EVENT_STATE, story_state, id);
		}

		unsigned int mission = owner_player->get_mission();
		if (!IsNullID(mission) && mission != id)
		{
			pub::Controller::Destroy(mission);
			owner_player->end_mission(mission, MISSION_ABORTED, true);
		}

		rep_request.offered = false;
		rep_request.pending = false;
		rep_request.system = 0;
		rep_request.groups.clear();

		g_att_clamp = true;
		SetTradelaneAttacks(false);
		g_scan_clamp = true;

		ID_String npc;
		owner_player->start_mission(id, 0, &npc, true, save_strid);
	}
	else
	{
		fire_event(CONTROLLER_MSG_MISSION_RESPONSE, args);
	}
}

// CONTROLLER_MSG_SYSTEM_ENTER: the dialog of the reputation offer (21700 /
// 21701) when the player comes into the request's system.
void MissionBase::show_reputation_offer(const void* data)
{
	const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);

	if (rep_request.pending && enter->system == rep_request.system && enter->client == owner_client)
	{
		FmtStr title;

		title.begin_mad_lib(21700);
		title.end_mad_lib();

		FmtStr text;

		text.begin_mad_lib(21701);
		text.end_mad_lib();
		pub::Player::PopUpDialog(owner_client, title, text, 5);
		rep_request.offered = true;
	}
}

// CONTROLLER_MSG_SYSTEM_ENTER: the triggers hear it, and with event
// CONTENT_MSG_SHIP_SYSTEM_ENTER the player's ship has entered the system
// (through a gate: its object).
void MissionBase::on_system_enter(const void* data)
{
	const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);

	if (enter->client == owner_client && FindPlayer(owner_client))
	{
		fire_event(CONTROLLER_MSG_SYSTEM_ENTER, data);

		PlayerShip* ship = owner_player->ship;
		if (ship != nullptr)
		{
			ShipSystemEnterEvent event;

			event.ship = ship->get_id();
			if (!IsNullID(enter->fromSystem))
			{
				event.gate = enter->gate;
			}
			else
			{
				event.gate = 0;
			}
			event.system = enter->system;
			fire_event(CONTENT_MSG_SHIP_SYSTEM_ENTER, &event);
		}
	}
}

// CONTROLLER_MSG_OBJECT_DESTROYED: a destroyed object is no more excused;
// with the player's ship gone the mission ends.
void MissionBase::object_destroyed(const void* data)
{
	fire_event(CONTROLLER_MSG_OBJECT_DESTROYED, data);

	for (std::list<TString<48>>::iterator name = friendly_fire_excused.begin(); name != friendly_fire_excused.end(); ++name)
	{
		if (find_object_id(*name) == *static_cast<const unsigned int*>(data))
		{
			friendly_fire_excused.erase(name);
			break;
		}
	}

	if (!is_docked_client(owner_client) && FindPlayer(owner_client) && !owner_player->ship)
	{
		ended = true;
	}
}

void MissionBase::on_ship_system_enter(const void* data)
{
	fire_event(CONTENT_MSG_SHIP_SYSTEM_ENTER, data);
}

// The player's ship is moved to 'position' when it is farther away than the
// root of 'range'.
void MissionBase::move_player(const Vector& position, float range)
{
	if (!FindPlayer(owner_client) || !owner_player->ship)
	{
		return;
	}

	Vector distance = owner_player->get_ship()->get_position() - position;

	if (distance.magnitude_squared() > range)
	{
		Vector location;
		Matrix orientation;

		pub::SpaceObj::GetLocation(owner_player->get_ship()->get_id(), location, orientation);

		unsigned int system = owner_player->get_system()->get_id();
		unsigned int ship = owner_player->get_ship()->get_id();

		RelocateShip(ship, system, position, orientation);
	}
}

// The personality of a mission ship: mode 0 never flees, mode 1 flees as its
// pilot does.
void MissionBase::set_pilot_params(NpcShip* ship, int mode)
{
	if (!ship)
	{
		return;
	}

	pub::AI::Personality personality;

	if (!pub::AI::get_personality(ship->get_id(), personality))
	{
		return;
	}

	switch (mode)
	{
	case 1:
	{
		pub::AI::Personality pilot;
		bool loaded;

		if (ship->pilot.IsEmpty())
		{
			const NpcShipArch* arch = FindNpcShipArchByShip(ship->ship_arch, g_npc_ship_archs);
			if (!arch)
			{
				break;
			}
			loaded = LoadPilotPersonality(arch->pilot.id, pilot);
		}
		else
		{
			loaded = LoadPilotPersonality(ship->pilot.id, pilot);
		}

		if (loaded == true)
		{
			personality.job.flee_scene_threat_style = pilot.job.flee_scene_threat_style;
			personality.job.flee_when_hull_damaged_percent = pilot.job.flee_when_hull_damaged_percent;
			personality.job.flee_when_leader_flees_style = pilot.job.flee_when_leader_flees_style;
			personality.job.flee_no_weapons_style = pilot.job.flee_no_weapons_style;
			personality.job.scene_toughness_threshold = pilot.job.scene_toughness_threshold;
			personality.job.range_threshold = pilot.job.range_threshold;
			personality.job.loot_preference = pilot.job.loot_preference;
		}
		break;
	}

	case 0:
		personality.job.flee_scene_threat_style = pub::AI::Personality::HARDEST;
		personality.job.flee_when_hull_damaged_percent = 0.0f;
		personality.job.flee_when_leader_flees_style = false;
		personality.job.flee_no_weapons_style = false;
		personality.job.scene_toughness_threshold = pub::AI::Personality::HARDEST;
		personality.job.range_threshold = 0;
		personality.job.loot_preference = 0;
		break;
	}

	pub::AI::SetPersonalityParams params;

	params.personalityValid = true;
	params.personality = personality;
	params.stateGraph = pub::AI::get_state_graph_id(ship->get_id());
	params.contentCallback = ship;
	params.directiveCallback = ship;
	pub::AI::SubmitState(ship->get_id(), &params);
}

// The player's ship is the camera's (Act_StaticCam): the player is
// invulnerable, the nags, the mission's NPC ships and the comm lines are
// quiet.
void MissionBase::hold_player()
{
	if (FindPlayer(owner_client))
	{
		player_held = true;

		unsigned int ship = owner_player->get_ship_id();
		if (!IsNullID(ship))
		{
			pub::SpaceObj::SetInvincible(ship, true, false, 0.0f);
		}

		nags.quiet = true;
		for (std::map<unsigned int, NpcShip*>::value_type& npc : npc_ships)
		{
			npc.second->set_quiet(true);
		}

		SetGcsDisabled(true);
	}
}

// The reverse of hold_player (Act_RevertCam): the player's ship is his
// again, with a directive to avoid collisions.
void MissionBase::release_player()
{
	if (!FindPlayer(owner_client))
	{
		return;
	}

	player_held = false;
	pub::SpaceObj::SetInvincible(owner_player->get_ship_id(), false, true, 0.0f);
	nags.quiet = false;

	for (std::map<unsigned int, NpcShip*>::value_type& npc : npc_ships)
	{
		npc.second->set_quiet(false);
	}

	NpcDirectives* ship = owner_player->ship;
	if (ship)
	{
		DirectiveList directives;
		COMPTR<NpcDirective> directive;

		CreateDirective(NPC_DIRECTIVE_AVOIDANCE, directive);
		static_cast<NpcAvoidanceDirective*>(directive.ptr)->set(true);
		directives.add(directive);
		ship->set_directives(directives, static_cast<pub::AI::DirectivePriority>(0));
	}

	SetGcsDisabled(false);
}
