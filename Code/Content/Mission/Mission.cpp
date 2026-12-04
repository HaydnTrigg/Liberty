#include <algorithm>

#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Server/Space/SpaceMessages.h>

#include "Mission/Mission.h"
#include "PlayerClasses.h"

/*
 * Mission/Mission.cpp
 *
 * The base of every mission: its life (the controller is destroyed once
 * ended is set), the controller messages it handles itself (the
 * players coming and going, saving and loading, the ships, solars and loot
 * of the mission appearing and being destroyed), how it ends (success,
 * failure), its players' records and their objectives.
 */

namespace
{
	// The heartbeat of a mission: 30 times a second.
	const float HEARTBEAT_INTERVAL = 1.0f / 30.0f;

	// The objectives are sent again after this long without a change.
	const float OBJECTIVE_RESEND_TIME = 180.0f;

	// The heartbeat resends the objectives while this is set: it is cleared
	// when the mission's player leaves a base and set again once his ship is
	// in space. (As shipped: one switch for every mission.)
	bool s_resend_objectives = true;

	// Removes the first entry of a client.
	void EraseClient(std::vector<unsigned int>& clients, unsigned int client)
	{
		std::vector<unsigned int>::iterator it = std::find(clients.begin(), clients.end(), client);
		if (it != clients.end())
		{
			clients.erase(it);
		}
	}
}

Mission::Mission(const unsigned int& id, const pub::Controller::CreateParms* parms) : id(id), owner_player(nullptr),
	owner_client(0), reward(0), heartbeat(HEARTBEAT_INTERVAL), at_save_point(false), ended(false), jump_system(0),
	jump_gate(0), jumpers_waiting(false), jump_in_timer(-1.0f), mission_type(7), destroyed(false), resend_timer(0.0f), unknown88(0),
	jump_in_delay(3)
{
	(void)parms;

	pub::Controller::SetHeartbeatInterval(this->id, HEARTBEAT_INTERVAL);
}

Mission::~Mission()
{
	random_encounters.clear();

	for (MissionPlayer* player = first_player(); player != nullptr; player = first_player())
	{
		remove_player_id(player->id);
	}

	for (MissionOwnedObject& owned : jumpers)
	{
		if (owned.object != nullptr && owned.owned != 0)
		{
			delete owned.object;
			owned.object = nullptr;
			owned.owned = 0;
		}
	}
}

void Mission::handle_message(int message, const void* data)
{
	if (destroyed)
	{
		return;
	}

	if (!ended)
	{
		on_message(message, data);
	}
	if (ended)
	{
		pub::Controller::Destroy(id);
		destroyed = true;
	}
}

// ---- The messages -----------------------------------------------------------

void Mission::on_message(int message, const void* data)
{
	if (FindPlayer(owner_client) == nullptr)
	{
		return;
	}

	if (message != CONTROLLER_MSG_LOGOUT && message != CONTROLLER_MSG_GROUP_MEMBER_REMOVED)
	{
		update_wings(message, data);
	}

	switch (message)
	{
	case CONTROLLER_MSG_GROUP_MEMBER_ADDED:
	{
		// A new member of the owner's group joins the mission.
		const unsigned int client = *static_cast<const unsigned int*>(data);
		if (FindPlayer(owner_client) && owner_player->is_group_member(client))
		{
			FindPlayer(client)->set_mission(id, owner_client, false, 0);
		}
		break;
	}

	case CONTROLLER_MSG_LOGOUT:
	case CONTROLLER_MSG_GROUP_MEMBER_REMOVED:
	{
		const unsigned int client = *static_cast<const unsigned int*>(data);
		remove_player_id(client);
		EraseClient(docked_clients, client);
		on_player_left(client);
		break;
	}

	case CONTROLLER_MSG_WRITE_SAVE:
	{
		const ContentSaveData* save_data = static_cast<const ContentSaveData*>(data);
		if (FindPlayer(owner_client) && save_data->client == owner_client && pub::SinglePlayer() && !at_save_point)
		{
			if (owner_player->ship)
			{
				store_objects();
			}
			save(save_data->file);
			save_random_encounters(save_data->file);
		}
		break;
	}

	case CONTROLLER_MSG_CHARACTER_LOADED:
	{
		// The mission's sections of the save game; the reader is left where
		// it was.
		const ContentLoadData* load_data = static_cast<const ContentLoadData*>(data);
		if (FindPlayer(owner_client) && load_data->client == owner_client)
		{
			INI_Reader::State state;
			load_data->ini->get_state(state);
			load_data->ini->reset();
			load(*load_data->ini);
			load_data->ini->set_state(state);
		}
		break;
	}

	case CONTROLLER_MSG_PLAYER_LAUNCH:
		// The solars the save game kept come back.
		if (pub::SinglePlayer() && static_cast<const PlayerLaunchMessage*>(data)->client == owner_client)
		{
			for (const TString<48>& name : stored_solars)
			{
				spawn_solar(name, nullptr);
			}
			stored_solars.clear();
		}
		break;

	case CONTROLLER_MSG_HEARTBEAT:
		update_jumpers(*static_cast<const float*>(data));
		break;

	case CONTROLLER_MSG_SHIP_JUMPED:
		on_jump_gate(static_cast<const ShipJumpedMessage*>(data)->ship);
		break;

	case CONTROLLER_MSG_JUMP_IN_COMPLETE:
		if (jumpers_waiting)
		{
			jump_in_timer = 0.0f;
		}
		break;

	case CONTROLLER_MSG_DOCKED:
	{
		// A player's ship docked: its loss is no failure.
		MPlayer* player = FindPlayerByShip(static_cast<const DockedMessage*>(data)->ship);
		if (player)
		{
			docked_clients.push_back(player->get_client());
		}
		break;
	}

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
	{
		const PlayerLaunchedMessage* launched = static_cast<const PlayerLaunchedMessage*>(data);
		EraseClient(docked_clients, launched->client);
		on_launch(*launched);
		break;
	}

	case CONTROLLER_MSG_ABORT_MISSION:
		if (*static_cast<const unsigned int*>(data) == owner_client && FindPlayer(owner_client) &&
			owner_player->get_mission() == id)
		{
			fail();
		}
		break;

	case CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
		if (pub::SinglePlayer() && static_cast<const ShipDestroyedMessage*>(data)->client == owner_client)
		{
			store_objects();
		}
		break;

	case CONTROLLER_MSG_SYSTEM_ENTER:
		on_player_jumped(*static_cast<const SystemEnterMessage*>(data));
		break;

	case CONTROLLER_MSG_OBJECT_DESTROYED:
		on_object_destroyed(*static_cast<const ObjectDestroyedMessage*>(data));
		break;

	case CONTENT_MSG_SHIP_TARGET:
		// As shipped: a target report of a ship of the mission fails it
		// (NpcShip::report_target always sends 0 here).
		if (static_cast<const ShipTargetMessage*>(data)->unknown04 == 0)
		{
			fail();
		}
		break;

	case CONTENT_MSG_NPC_CREATED:
		on_npc_created(static_cast<NpcShip*>(*static_cast<ObjDistance* const*>(data)));
		break;

	case CONTENT_MSG_NEW_LEADER:
		on_new_leader(static_cast<NpcShip* const*>(data));
		break;
	}

	if (FindPlayer(owner_client) && owner_player->get_mission() == id)
	{
		update_objective_resend(message, data);
	}
}

// A player left the game or the owner's group: when it is the owner, the
// mission ends (fail_on_owner_left) or goes to its first other player; a member of the
// group may end it (fail_on_member_left). With no player left the controller goes.
void Mission::on_player_left(unsigned int client)
{
	if (owner_client == client)
	{
		if (fail_on_owner_left())
		{
			fail();
			set_client(0);
		}
		else
		{
			MissionPlayer* player = first_player();
			set_client(player != nullptr ? player->id : 0);
		}
	}
	else if (FindPlayer(owner_client) && owner_player->is_group_member(client) && fail_on_member_left(client))
	{
		fail();
		set_client(0);
	}

	if (owner_player == nullptr)
	{
		ended = true;
	}
}

// The player launched (single player): the ships the save game or the dock
// kept come back - with the hit points they had, unless he launched from a
// docking ring or a station - and the vibes are set again.
void Mission::on_launch(const PlayerLaunchedMessage& message)
{
	if (message.client != owner_client || !pub::SinglePlayer())
	{
		return;
	}

	bool keep_hit_points = true;
	if (!IsNullID(message.dockObject))
	{
		unsigned int type;
		pub::SpaceObj::GetType(message.dockObject, type);
		if ((type & OBJ_DOCKING_RING) || (type & OBJ_STATION))
		{
			keep_hit_points = false;
		}
	}
	restore_objects(keep_hit_points);
	apply_vibes();
}

// An object was destroyed: an NPC ship, solar or loot of the mission is
// forgotten, and the loss of the player's ship (or a group member's) may
// fail the mission.
void Mission::on_object_destroyed(const ObjectDestroyedMessage& message)
{
	NpcShip* npc = find_ship(message.object);
	if (npc)
	{
		MissionShip* record = find_msn_ship(npc->nickname);
		if (record)
		{
			record->jumper = record->original_jump_flag;
		}
	}

	remove_owned_ship(message.object);
	remove_from_groups(message.object);

	if (pub::SinglePlayer() && FindPlayer(owner_client))
	{
		SystemInfo* system = owner_player->get_system();
		if (system)
		{
			system->remove_solar(message.object);
		}
	}

	std::map<unsigned int, NpcShip*>::iterator ship = npc_ships.find(message.object);
	if (ship != npc_ships.end())
	{
		// A ship removed outside a star system is deleted here.
		if (IsNullID(message.system) && ship->second)
		{
			delete ship->second;
		}
		npc_ships.erase(ship);
	}
	else if (MissionSolar* solar = find_solar(message.object))
	{
		solar->state = 2;
		solar->id = 0;
	}
	else if (MissionLoot* loot = find_loot(message.object))
	{
		loot->state = 2;
		loot->id = 0;
	}

	for (std::multimap<unsigned int, unsigned int>::iterator label = label_objects.begin(); label != label_objects.end();)
	{
		if (label->second == message.object)
		{
			label = label_objects.erase(label);
		}
		else
		{
			++label;
		}
	}

	// A docked player's ship is not lost.
	if (is_docked_client(message.ownerPlayer) || !FindPlayer(owner_client))
	{
		return;
	}

	const unsigned int own_ship = owner_player->ship ? owner_player->ship->id : 0;
	const bool own_ship_lost = owner_client == message.ownerPlayer && own_ship == message.object;
	if (own_ship_lost && fail_on_ship_lost())
	{
		fail();
	}
	else if (owner_player->is_group_member(message.ownerPlayer) && fail_on_member_ship_lost(message.ownerPlayer))
	{
		fail();
	}
	else if (own_ship_lost && owner_player->get_group_size() == 1 && fail_on_solo_ship_lost())
	{
		fail();
	}
}

// An NPC ship of this mission was made: a marked one gets its mark, a
// jumper follows the player (an owned object), it joins its wing and its
// labels are known.
void Mission::on_npc_created(NpcShip* npc)
{
	if (npc->controller != id || !FindPlayer(owner_client))
	{
		return;
	}

	if (std::find(marked_objects.begin(), marked_objects.end(), npc->nickname) != marked_objects.end())
	{
		pub::Player::MarkObj(owner_client, npc->get_id(), 1);
	}

	MissionShip* record = find_msn_ship(npc->nickname);
	if (record && record->jumper)
	{
		jumpers.push_back(MissionOwnedObject(npc));
	}

	add_to_wing(npc);

	for (unsigned int label : npc->labels)
	{
		label_objects.insert(std::multimap<unsigned int, unsigned int>::value_type(label, npc->get_id()));
	}
}

// A group of this mission has a new leader (leaders[0]; leaders[1] the old
// one): a player shown an objective on the new leader gets every player's
// objectives again.
void Mission::on_new_leader(NpcShip* const* leaders)
{
	if (leaders[1]->controller != id)
	{
		return;
	}

	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		MissionPlayer* player = it->second;
		if (player == nullptr)
		{
			continue;
		}

		for (MissionObjective* objective : player->objectives)
		{
			if (!objective->hidden && objective->get_type() == 4)
			{
				const unsigned int target = find_object_id(static_cast<RepInstObjective*>(objective)->object);
				if (!IsNullID(target) && target == leaders[0]->id)
				{
					update_objectives();
					break;
				}
			}
		}
	}
}

// The objectives' resend timer (the messages of the mission's player).
void Mission::update_objective_resend(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_BASE_EXIT:
		if (static_cast<const ControllerArgs*>(data)->client == owner_client && !IsNullID(owner_client))
		{
			s_resend_objectives = false;
		}
		break;

	case CONTROLLER_MSG_HEARTBEAT:
		if (s_resend_objectives)
		{
			// send_objectives sets the time back to 0.
			resend_timer += *static_cast<const float*>(data);
			if (resend_timer >= OBJECTIVE_RESEND_TIME)
			{
				for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
				{
					MissionPlayer* player = find_player(it->first);
					if (player != nullptr)
					{
						player->set_resending(true);
						player->send_objectives();
						player->set_resending(false);
					}
				}
			}
		}
		break;

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
		if (static_cast<const PlayerLaunchedMessage*>(data)->client == owner_client && !IsNullID(owner_client))
		{
			s_resend_objectives = true;
		}
		break;
	}
}

void Mission::set_client(unsigned int client)
{
	owner_client = client;
	owner_player = FindPlayer(client);
}

// ---- The end of a mission ----------------------------------------------------

void Mission::end_mission()
{
	for (MissionPlayer* player = first_player(); player != nullptr; player = first_player())
	{
		remove_player_id(player->id);
	}

	mission_title.clear();
	mission_offer.clear();

	npcs.clear();
	npc_ships.clear();
	formations.clear();
	obj_lists.clear();
	meta_behaviors.clear();
	solars.clear();
	random_encounters.clear();

	ended = true;
}

// Success: the reward is shared by the owner's group.
void Mission::succeed()
{
	MPlayer* owner = FindPlayer(owner_client);
	if (owner == nullptr)
	{
		end_mission();
		return;
	}

	owner->reward_group(reward / owner->get_group_size());

	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		it->second->clear_objectives();
		it->second->send_objectives();
	}

	end_mission();
	owner->end_mission(id, MISSION_SUCCEEDED, true);
}

// Failure.
void Mission::fail()
{
	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		it->second->clear_objectives();
		it->second->send_objectives();
	}

	MPlayer* owner = FindPlayer(owner_client);
	if (owner && owner->get_mission() == id)
	{
		end_mission();
		owner->end_mission(id, MISSION_FAILED, true);
	}
	else
	{
		end_mission();
	}
}

// ---- The players -------------------------------------------------------------

// The record of a player, made for a player of single player or one in a
// star system.
MissionPlayer* Mission::get_player(unsigned int id)
{
	std::map<unsigned int, MissionPlayer*>::iterator it = players.find(id);
	if (it != players.end())
	{
		return it->second;
	}

	MPlayer* record = FindPlayer(id);
	if (record == nullptr || (!pub::SinglePlayer() && record->get_system() == nullptr))
	{
		return nullptr;
	}

	MissionPlayer* player = new MissionPlayer(id, this);
	players.insert(std::map<unsigned int, MissionPlayer*>::value_type(id, player));
	return player;
}

MissionPlayer* Mission::find_player(unsigned int id)
{
	std::map<unsigned int, MissionPlayer*>::iterator it = players.find(id);
	return it != players.end() ? it->second : nullptr;
}

MissionPlayer* Mission::first_player()
{
	std::map<unsigned int, MissionPlayer*>::iterator it = players.begin();
	return it != players.end() ? it->second : nullptr;
}

void Mission::remove_player_id(unsigned int id)
{
	remove_player(find_player(id));
}

// The player's objectives go (he is sent the empty list), then the record.
void Mission::remove_player(MissionPlayer* player)
{
	if (player == nullptr)
	{
		return;
	}

	player->objectives.delete_all();
	player->send_objectives();
	players.erase(player->id);
	delete player;
}

// ---- The players' objectives ---------------------------------------------------

// Shows / hides an objective of every player (true: a player has it).
bool Mission::show_objective(const ID_String& objective, bool show)
{
	bool found = false;
	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		MissionPlayer* player = it->second;
		if (player == nullptr)
		{
			continue;
		}

		for (MissionObjective* shown : player->objectives)
		{
			if (objective.id == shown->id.id)
			{
				shown->hidden = !show;
				found = true;
				break;
			}
		}
	}
	return found;
}

// The state of an objective of every player (sent to those who are shown
// it).
void Mission::set_objective_state(const ID_String& objective, int state)
{
	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		MissionPlayer* player = it->second;
		if (player == nullptr)
		{
			continue;
		}

		for (MissionObjective* shown : player->objectives)
		{
			if (objective.id == shown->id.id)
			{
				shown->objective.unknown00 = state;
				if (shown->index > -1)
				{
					pub::Player::SetMissionObjectiveState(player->id, id, shown->index, state);
				}
			}
		}
	}
}

// Every player's objectives deleted; the empty lists are sent.
void Mission::clear_objectives()
{
	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		it->second->objectives.delete_all();
		it->second->send_objectives();
	}
}

void Mission::hide_objectives()
{
	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		MissionPlayer* player = it->second;
		if (player == nullptr)
		{
			continue;
		}

		for (MissionObjective* objective : player->objectives)
		{
			objective->hidden = true;
		}
	}
}

void Mission::update_objectives()
{
	for (std::map<unsigned int, MissionPlayer*>::iterator it = players.begin(); it != players.end(); ++it)
	{
		update_player_objectives(it->first);
	}
}

// The shown objectives of a player are numbered (all but the first get
// state 10), then sent.
void Mission::update_player_objectives(unsigned int id)
{
	MissionPlayer* player = find_player(id);
	int index = 0;

	for (MissionObjective* objective : player->objectives)
	{
		if (objective->hidden)
		{
			objective->index = -1;
			continue;
		}

		if (index != 0)
		{
			objective->objective.unknown00 = 10;
		}
		objective->index = index++;
	}
	player->send_objectives();
}

// ---- Marks and labels ------------------------------------------------------------

// Marks (1) / unmarks (0) an object for the mission's player; the names of
// the marked objects are kept for the save game. Another mark: false.
bool Mission::mark_obj(unsigned int object, int mark, TString<48> name)
{
	if (FindPlayer(owner_client) == nullptr)
	{
		return true;
	}

	bool result = pub::Player::MarkObj(owner_player->get_client(), object, mark) == 0;

	std::list<TString<48>>::iterator it = std::find(marked_objects.begin(), marked_objects.end(), name);
	if (mark == 0)
	{
		if (it != marked_objects.end())
		{
			marked_objects.erase(it);
		}
	}
	else if (mark == 1)
	{
		if (it == marked_objects.end())
		{
			marked_objects.push_back(name);
		}
	}
	else
	{
		return false;
	}
	return result;
}

// Whether a ship, solar or loot of the mission has a label.
bool Mission::has_label(unsigned int object, const unsigned int& label)
{
	NpcShip* ship = find_ship(object);
	MissionSolar* solar = find_solar(object);
	MissionLoot* loot = find_loot(object);

	if (ship != nullptr && ship->has_label(label))
	{
		return true;
	}
	if (solar != nullptr && solar->has_label(label))
	{
		return true;
	}
	return loot != nullptr && loot->has_label(label);
}

bool MissionSolar::has_label(const unsigned int& label)
{
	return std::find(labels.begin(), labels.end(), label) != labels.end();
}

bool MissionLoot::has_label(const unsigned int& label)
{
	return std::find(labels.begin(), labels.end(), label) != labels.end();
}
