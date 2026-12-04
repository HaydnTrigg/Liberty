#include <string>
#include <vector>

#include <Common/FmtStr.h>
#include <Common/SMControllerEvent.h>
#include <Server/pub.h>
#include <Server/Space/SpaceMessages.h>

#include "MissionClasses.h"
#include "MissionDifficulty/MissionDifficulty.h"
#include "PlayerClasses.h"

/*
 * RandomMission.cpp
 *
 * The random missions of the mission board. The players of a mission are its
 * owner's group: they share the objectives, the reward and the failure. The
 * controller's messages go to the mission's state machines (on_message); while the
 * mission has players, its own handler (handle_event for "any state") keeps
 * the group, the players' locations and the clock, and fails the mission when
 * the last of the players' ships (at most eight count) is destroyed or the
 * last player leaves the group.
 */

namespace
{
	// The cross fade of the music at the end of a mission.
	const float MUSIC_FADE = 0.25f;

	// The players' names counted into the players left.
	const unsigned int MAX_COUNTED_PLAYERS = 8;

	// What ends a mission for a player (mission_failed / player_failed; DestroyMission::get_failure_text
	// has their texts): it was aborted, the players' ships were destroyed
	// (single player / multiplayer), the player left the game.
	const int RESULT_ABORTED = 1;
	const int RESULT_SHIP_DESTROYED_SP = 2;
	const int RESULT_SHIP_DESTROYED_MP = 3;
	const int RESULT_LEFT_GAME = 14;


	// The objectives: "n players left" (type 8), "go to the position" (type 2,
	// while docked), the way to the mission's system (type 5: one of five
	// texts for the first waypoint, then the lanes and points).
	const unsigned int IDS_PLAYERS_LEFT = 13082;
	const unsigned int IDS_GO_TO_POSITION = 13081;
	const int IDS_ROUTE_FIRST = 13070;
	const int IDS_ROUTE_FIRST_COUNT = 5;
	const int IDS_ROUTE_LANE = 1;
	const int IDS_ROUTE_POINT = 13080;

	// The objective states the client is sent (MissionObjective's state
	// bits).
	const unsigned int STATE_PLAYERS_LEFT = 0x58;
	const unsigned int STATE_CHANGED = 0x50;
	const unsigned int STATE_GO_TO_POSITION = 0x10;
	const int STATE_ROUTE_FIRST = 90;
	const int STATE_ROUTE_LANE = 9;
	const int STATE_ROUTE_POINT = 26;

	// The legs of the way to the mission's system at most, and how near (the
	// square) the player has to come to the first waypoint while he is in a
	// trade lane for it to go.
	const int MAX_ROUTE_LEGS = 25;
	const float WAYPOINT_REACHED_SQUARED = 1000000.0f;

	// The player's position is not known while it is the origin.
	bool IsKnownPosition(const Vector& position)
	{
		return !position.equal(Vector(0.0f, 0.0f, 0.0f), 1.0f);
	}

	// A player's name.
	std::wstring GetPlayerName(unsigned int client)
	{
		std::wstring name;
		pub::Player::GetName(client, name);
		return name;
	}

	// The music of the end of a mission.
	pub::Audio::Tryptich EndMusic(const char* music)
	{
		pub::Audio::Tryptich tryptich;
		tryptich.overrideMusic = pub::GetNicknameId(music);
		tryptich.crossFadeDuration = MUSIC_FADE;
		tryptich.playOnce = true;
		return tryptich;
	}

	// The mission instances (counted, as shipped; nothing reads the count).
	int s_random_missions = 0;
}

std::list<unsigned int> RandomMission::loaded_systems;

// The owner is the info's player: his group joins; each player is told about
// the new mission and gets the single temporary objective.
RandomMission::RandomMission(const unsigned int& id, const pub::Controller::CreateParms* parms)
	: Mission(id, parms), StateMachineGroup(g_message_router),
	info(static_cast<RandomMissionInfo*>(const_cast<pub::Controller::CreateParms*>(parms))), players_left(0),
	elapsed(0.0f), unknown238(0), failure_reason(0)
{
	const RandomMissionInfo* description = static_cast<const RandomMissionInfo*>(parms);

	mission_offer = info->text;
	heartbeat = 1.0f;
	pub::Controller::SetHeartbeatInterval(Mission::id, heartbeat);
	set_client(description->player);
	++s_random_missions;

	for (MPlayer* player : player_list)
	{
		get_player(player->client)->send_temporary_objective();
	}

	pub::Player::DisplayMissionMessage(description->player, FmtStr(), MISSION_MESSAGE_START, true);
	pub::Player::DisplayMissionMessage(description->player, mission_offer, MISSION_MESSAGE_HISTORY, true);
}

RandomMission::~RandomMission()
{
	--s_random_missions;
}

MissionPlayer* RandomMission::get_player(unsigned int id)
{
	MissionPlayer* player = Mission::get_player(id);
	if (player->is_resending())
	{
		player->set_resending(false);
	}
	return player;
}

void RandomMission::on_message(int message, const void* data)
{
	const SMControllerEvent event(message, data);
	process(&event);
}

std::vector<MPlayer*>& RandomMission::get_players()
{
	return player_list;
}

std::map<unsigned int, MPlayer*>& RandomMission::get_player_map()
{
	return player_map;
}

void RandomMission::refresh_objectives()
{
	for (MPlayer* player : player_list)
	{
		refresh_player_objectives(player->client);
	}
}

// The objectives of a player are sent again if one of them changed.
void RandomMission::refresh_player_objectives(unsigned int client)
{
	MissionPlayer* player = get_player(client);
	if (player == nullptr)
	{
		return;
	}

	bool route = false;
	bool position = false;
	bool left = false;

	update_route_objectives(player, route);
	update_position_objective(player, position);
	if (!pub::SinglePlayer())
	{
		update_players_left_objective(player, left);
	}

	if (position || route || left)
	{
		player->send_objectives();
	}
}

// Not while the mission's players have one name only.
bool RandomMission::update_players_left_objective(MissionPlayer* player, bool& changed)
{
	if (player_names.size() == 1)
	{
		return changed;
	}

	ObjectiveList::List::iterator it;
	for (it = player->objectives.begin(); it != player->objectives.end(); ++it)
	{
		if ((*it)->get_type() == 8)
		{
			NumberObjective* objective = static_cast<NumberObjective*>(*it);
			if (players_left > 0 && objective->number != static_cast<unsigned int>(players_left - 1))
			{
				objective->number = players_left - 1;
				objective->objective.unknown00 |= STATE_CHANGED;
				objective->update_text();
				changed = true;
			}
			break;
		}
	}

	if (it == player->objectives.end())
	{
		NumberObjective* objective = static_cast<NumberObjective*>(player->objectives.create(8, this));
		objective->objective.unknown00 = STATE_PLAYERS_LEFT;
		objective->hidden = false;
		objective->ids = IDS_PLAYERS_LEFT;
		objective->number = players_left - 1;
		objective->update_text();
		changed = true;
	}

	return changed;
}

// While the player is docked he is shown his position (a nav marker) first;
// it goes when he is in space.
bool RandomMission::update_position_objective(MissionPlayer* player, bool& changed)
{
	changed = false;

	MissionObjective* front = player->objectives.front();

	if (player->record->ship == nullptr)
	{
		if (front == nullptr || front->ids != IDS_GO_TO_POSITION)
		{
			MPlayer* record = FindPlayer(player->id);
			if (record == nullptr)
			{
				return false;
			}

			const Vector position = record->get_position();
			if (!IsKnownPosition(position))
			{
				return false;
			}

			MissionObjective* objective;
			CreateObjective(2, this, &objective);

			NavMarkerObjective* marker = static_cast<NavMarkerObjective*>(objective);
			marker->hidden = false;
			marker->ids = IDS_GO_TO_POSITION;
			marker->objective.unknown00 = STATE_GO_TO_POSITION;
			marker->marker.system = record->get_system_id();
			marker->marker.idsName = 0;
			marker->marker.pos = position;
			player->objectives.push_front(marker);
			changed = true;
		}
	}
	else if (front != nullptr && front->ids == IDS_GO_TO_POSITION)
	{
		player->objectives.delete_front();
		changed = true;
	}

	return changed;
}

// While the player is outside the mission's system: the waypoints of the way
// to the jump object towards it (Mission::set_route_objectives, built again each time he is
// out of a trade lane). In a trade lane the first waypoint goes once he is
// near it.
bool RandomMission::update_route_objectives(MissionPlayer* player, bool& changed)
{
	const unsigned int target = static_cast<unsigned int>(get_mission_system());
	if (target == 0)
	{
		changed = false;
		return false;
	}

	MPlayer* record = FindPlayer(player->id);
	if (record == nullptr)
	{
		return false;
	}

	const Vector position = record->get_position();
	if (!IsKnownPosition(position))
	{
		return false;
	}

	SystemInfo* system = record->get_system();
	if (system == nullptr || system->get_id() == target)
	{
		changed = false;
		return false;
	}

	ObjectiveListEx& objectives = player->objectives;

	if (record->has_ship() && record->ship->in_trade_lane())
	{
		if (!player->in_trade_lane)
		{
			player->in_trade_lane = true;
			if (!objectives.empty())
			{
				ObjectObjective* first = static_cast<ObjectObjective*>(objectives.front());
				if (first->get_type() == 5 &&
					(record->get_position() - first->marker.pos).magnitude_squared() < WAYPOINT_REACHED_SQUARED)
				{
					objectives.delete_front();
					changed = true;
				}
			}
		}
	}
	else
	{
		player->in_trade_lane = false;

		const unsigned int jump = GetNextJump(system->get_id(), target, get_jump_pref());
		Vector destination;
		GetJumpPosition(system->get_id(), jump, destination);

		std::list<GuideWaypoint> route;
		PlanWaypoints(system, position, destination, route, MAX_ROUTE_LEGS, 0.0f, true);
		changed = set_route_objectives(system, &route, &objectives, RandomIndex(IDS_ROUTE_FIRST_COUNT) + IDS_ROUTE_FIRST,
			IDS_ROUTE_LANE, IDS_ROUTE_POINT, jump, STATE_ROUTE_FIRST, STATE_ROUTE_LANE, STATE_ROUTE_POINT, nullptr);
	}

	return changed;
}

int RandomMission::dec_players_left()
{
	return --players_left;
}

int RandomMission::inc_players_left()
{
	return ++players_left;
}

int RandomMission::get_players_left()
{
	return players_left;
}

// A player of the mission is loaded: his record takes the mission and
// replaces the old one in the players' lists.
void RandomMission::add_player(unsigned int client)
{
	MPlayer* player = FindPlayer(client);

	if (owner_client == client)
	{
		owner_player = player;
	}

	player->set_mission(Mission::id, player->client, false, 0);
	player_map[client] = player;

	player_list.clear();
	for (const std::pair<const unsigned int, MPlayer*>& entry : player_map)
	{
		player_list.push_back(FindPlayer(entry.first));
	}

	MissionPlayer* record = find_player(client);
	if (record != nullptr)
	{
		record->record = player;
		remove_player(record);
	}
}

// The location flags of a player in space: 4 and 8 in the mission's system,
// 4 in the system of the offering base, neither elsewhere.
void RandomMission::update_location(unsigned int client, unsigned int system)
{
	std::map<unsigned int, MPlayer*>::iterator it = player_map.find(client);
	if (it == player_map.end())
	{
		return;
	}

	MPlayer* player = it->second;

	if (system == info->system)
	{
		if (player->has_ship())
		{
			player->set_flags(player->get_flags() | 0xC);
		}
		return;
	}

	unsigned int base_system;
	pub::GetSystem(base_system, info->offer_base);
	if (player->has_ship())
	{
		if (system == base_system)
		{
			player->set_flags(player->get_flags() | 4);
		}
		else
		{
			player->set_flags(player->get_flags() & ~0xCu);
		}
	}
}

void RandomMission::player_leaves(unsigned int client, int reason)
{
	if (player_map.find(client) != player_map.end())
	{
		player_failed(client, reason);
	}
}

// The mission's own handling of the controller messages ("any state"), while
// it has players. The clock runs on the heartbeat while the owner has a ship
// (multiplayer: always) up to the info's time limit; then it has run out (-1)
// and the players lose location flag 4.
bool RandomMission::handle_event(const SMEventData* event, const int& state)
{
	if (player_list.empty() || state >= 0 || event->get_event_type() != SM_EVENT_USER)
	{
		return false;
	}

	const SMControllerEvent* controller = static_cast<const SMControllerEvent*>(event);
	const void* data = controller->data;

	switch (controller->event)
	{
	case CONTROLLER_MSG_SYSTEM_ENTER:
	{
		const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);
		if (elapsed <= info->time_limit)
		{
			update_location(enter->client, enter->system);
		}
		return true;
	}

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
	{
		const PlayerLaunchedMessage* launched = static_cast<const PlayerLaunchedMessage*>(data);
		const unsigned int client = launched->client;

		if (player_map.find(client) != player_map.end())
		{
			get_player(client)->clear_objectives();
			refresh_player_objectives(client);
		}

		if (elapsed <= info->time_limit)
		{
			update_location(client, launched->system);
		}
		return true;
	}

	case CONTROLLER_MSG_HEARTBEAT:
		if ((!pub::SinglePlayer() || owner_player->ship != nullptr) && elapsed != -1.0f)
		{
			if (elapsed >= info->time_limit)
			{
				elapsed = -1.0f;
				for (MPlayer* player : player_list)
				{
					player->set_flags(player->get_flags() & ~4u);
				}
			}
			else
			{
				elapsed += *static_cast<const float*>(data);
			}
		}
		Mission::on_message(controller->event, data);
		break;

	case CONTROLLER_MSG_ABORT_MISSION:
		group_left(*static_cast<const unsigned int*>(data));
		break;

	case CONTROLLER_MSG_OBJECT_DESTROYED:
	{
		// A player's ship.
		const ObjectDestroyedMessage* destroyed = static_cast<const ObjectDestroyedMessage*>(data);
		if (player_map.find(destroyed->ownerPlayer) != player_map.end() && dec_players_left() <= 0)
		{
			mission_failed(pub::SinglePlayer() ? RESULT_SHIP_DESTROYED_SP : RESULT_SHIP_DESTROYED_MP);
		}
		break;
	}

	case CONTENT_MSG_NEW_LEADER:
		break;

	case CONTROLLER_MSG_CHARACTER_LOADED:
	{
		const unsigned int client = static_cast<const ContentLoadData*>(data)->client;
		if (player_map.find(client) != player_map.end())
		{
			add_player(client);
		}
		break;
	}

	case CONTROLLER_MSG_GROUP_MEMBER_ADDED:
		join(*static_cast<const unsigned int*>(data));
		break;

	case CONTROLLER_MSG_LOGOUT:
		player_leaves(*static_cast<const unsigned int*>(data), RESULT_LEFT_GAME);
		Mission::on_message(controller->event, data);
		break;

	case CONTROLLER_MSG_GROUP_MEMBER_REMOVED:
		player_leaves(*static_cast<const unsigned int*>(data), RESULT_ABORTED);
		Mission::on_message(controller->event, data);
		break;

	default:
		Mission::on_message(controller->event, data);
		break;
	}

	return true;
}

// The owner and his group are the players; at most eight names count into
// the players left.
void RandomMission::set_client(unsigned int client)
{
	player_map.clear();
	player_list.clear();
	Mission::set_client(client);

	if (client == 0)
	{
		owner_client = 0;
		owner_player = nullptr;
		return;
	}

	std::vector<unsigned int> members;
	owner_player->get_group_members(members);
	for (unsigned int member : members)
	{
		MPlayer* player = FindPlayer(member);
		player_map.insert(std::map<unsigned int, MPlayer*>::value_type(member, player));
		player_list.push_back(player);

		const std::wstring name = player->get_name();
		if (!player_names.contains(name))
		{
			if (player_names.size() < MAX_COUNTED_PLAYERS)
			{
				++players_left;
			}
			player_names.insert(name);
		}
	}
}

// A player of the mission left his group: out of it, unless he was the last
// one - then the mission is aborted.
void RandomMission::group_left(const unsigned int& client)
{
	std::map<unsigned int, MPlayer*>::iterator it = player_map.find(client);
	if (it == player_map.end())
	{
		return;
	}

	std::vector<unsigned int> members;
	it->second->get_group_members(members);
	if (members.size() > 1)
	{
		pub::Player::RemoveFromGroup(client);
	}
	else
	{
		mission_failed(RESULT_ABORTED);
	}
}

// The mission failed: statistics, music, reputation, the end.
void RandomMission::mission_failed(int result)
{
	const pub::Audio::Tryptich music = EndMusic("music_failure");

	for (MPlayer* player : player_list)
	{
		player->set_flags(0);
		if (result == RESULT_ABORTED)
		{
			player->add_rm_aborted(mission_type);
		}
		else
		{
			player->add_rm_failed(mission_type);
		}
		if (player->ship != nullptr)
		{
			pub::Audio::SetMusic(player->client, music);
		}
	}

	const float amount = GetEmpathyEvent(info->offer_group, result == RESULT_ABORTED ? EMPATHY_ABORTION : EMPATHY_FAILURE);
	change_all_players_rep_once(info->offer_group, amount, result != RESULT_ABORTED);

	clear_objectives();
	end_mission();

	MPlayer* owner = FindPlayer(owner_client);
	if (owner != nullptr && owner->get_mission() == Mission::id)
	{
		owner->end_mission(Mission::id, MISSION_FAILED, true);
	}
}

// A player leaves the mission; the first player left is the owner.
void RandomMission::player_failed(unsigned int client, int reason)
{
	const float amount = GetEmpathyEvent(info->offer_group, reason == RESULT_ABORTED ? EMPATHY_ABORTION : EMPATHY_FAILURE);
	change_player_rep_once(client, info->offer_group, amount, false, true);
	remove_player_id(client);

	player_map.erase(player_map.find(client));
	player_list.clear();
	for (const std::pair<const unsigned int, MPlayer*>& entry : player_map)
	{
		player_list.push_back(entry.second);
	}

	Mission::set_client(player_map.empty() ? 0 : player_map.begin()->first);

	MPlayer* player = FindPlayer(client);
	if (player == nullptr)
	{
		return;
	}
	player->set_flags(0);

	switch (reason)
	{
	case RESULT_ABORTED:
		player->add_rm_aborted(mission_type);
		player->end_mission(Mission::id, MISSION_ABORTED, false);
		break;

	case RESULT_LEFT_GAME:
		break;

	default:
		player->add_rm_failed(mission_type);
		player->end_mission(Mission::id, MISSION_FAILED, false);
		break;
	}
}

// The mission succeeded.
void RandomMission::succeed()
{
	const pub::Audio::Tryptich music = EndMusic("music_victory");

	for (MPlayer* player : player_list)
	{
		player->add_rm_completed(mission_type);
		if (player->ship != nullptr)
		{
			pub::Audio::SetMusic(player->client, music);
		}
	}

	change_all_players_rep(info->offer_group, GetEmpathyEvent(info->offer_group, EMPATHY_SUCCESS));
	Mission::succeed();
}

// A member of the first player's group joins the mission.
void RandomMission::join(unsigned int client)
{
	if (player_map.find(client) != player_map.end() || player_list.empty() || !player_list.front()->is_group_member(client))
	{
		return;
	}

	MPlayer* player = player_map.insert(std::map<unsigned int, MPlayer*>::value_type(client, FindPlayer(client))).first->second;
	player_list.push_back(player);

	const std::wstring name = player->get_name();
	if (!player_names.contains(name))
	{
		if (player_names.size() < MAX_COUNTED_PLAYERS)
		{
			++players_left;
		}
		player_names.insert(name);
	}

	player->set_mission(Mission::id, 0, false, 0);

	get_player(player->get_client())->send_temporary_objective();
	pub::Player::DisplayMissionMessage(player->get_client(), FmtStr(), MISSION_MESSAGE_START, false);
	pub::Player::DisplayMissionMessage(player->get_client(), mission_offer, MISSION_MESSAGE_HISTORY, false);
}

void RandomMission::end_mission()
{
	Mission::end_mission();
}

// The reputation change of a player with a faction: once per player name and
// faction, unless 'always'.
void RandomMission::change_player_rep_once(unsigned int client, unsigned int faction, float amount, bool always, bool empathy)
{
	if (!always && has_rep_change(client, faction))
	{
		return;
	}

	rep_changes.insert(std::pair<const std::wstring, int>(GetPlayerName(client), faction));

	int rep;
	pub::Player::GetRep(client, rep);
	ApplyBribe(rep, amount, faction, empathy);
}

void RandomMission::change_player_rep(unsigned int client, unsigned int faction, float amount)
{
	int rep;
	pub::Player::GetRep(client, rep);
	ApplyBribe(rep, amount, faction, true);
}

void RandomMission::change_all_players_rep_once(unsigned int faction, float amount, bool empathy)
{
	for (const std::pair<const unsigned int, MPlayer*>& entry : player_map)
	{
		change_player_rep_once(entry.first, faction, amount, false, empathy);
	}
}

void RandomMission::change_all_players_rep(unsigned int faction, float amount)
{
	for (const std::pair<const unsigned int, MPlayer*>& entry : player_map)
	{
		change_player_rep(entry.first, faction, amount);
	}
}

bool RandomMission::has_rep_change(unsigned int client, unsigned int faction)
{
	const auto range = rep_changes.equal_range(GetPlayerName(client));
	for (auto it = range.first; it != range.second; ++it)
	{
		if (static_cast<unsigned int>(it->second) == faction)
		{
			return true;
		}
	}
	return false;
}
