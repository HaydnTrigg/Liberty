#include <math.h>
#include <stdio.h>
#include <string.h>

#include <algorithm>

#include <Common/AIOps.h>
#include <Common/ObjectType.h>
#include <Common/StateGraph.h>
#include <Server/Space/SpaceMessages.h>

#include "Mission/Mission.h"
#include "PlayerClasses.h"

/*
 * Mission/MissionObjects.cpp
 *
 * The objects of a mission: the ships of its [MsnShip] / [MsnFormation]
 * records, its [MsnSolar]s and [MsnLoot], found by nickname or id; their
 * creation; the wings of its random encounters (each new ship joins the
 * group of its leader, a complete wing forms up and is announced with
 * CONTENT_MSG_ENCOUNTER_LAUNCHED); the ships that follow the player through
 * a jump gate (owned objects).
 */

namespace
{
	// What ActivateEquipment does to the cloak of a decloaked object.
	const int EQ_CLOAK = 2;

	// GetEmptyPos's search around a jump gate or hole, and around a place.
	const pub::SpaceObj::PosSelectionType POS_NEAR_JUMP = static_cast<pub::SpaceObj::PosSelectionType>(0);
	const pub::SpaceObj::PosSelectionType POS_NEAR_PLACE = static_cast<pub::SpaceObj::PosSelectionType>(3);

	// The height above a jump gate the ships that followed the player come
	// out at.
	const float JUMP_GATE_EXIT_HEIGHT = 700.0f;

	// Whether an NPC ship leads its group (or has none).
	bool IsLeader(const NpcShip* npc)
	{
		return npc->formation_position == 0 || npc->leader == -1;
	}

	// The invulnerables and the decloaked objects of the mission get their
	// state when they are made.
	void ApplyInvulnerable(const std::list<MissionInvulnerable>& invulnerables, const TString<48>& name, unsigned int object)
	{
		for (const MissionInvulnerable& invulnerable : invulnerables)
		{
			if (name == invulnerable.name)
			{
				pub::SpaceObj::SetInvincible(object, true, invulnerable.allow_player_damage, invulnerable.max_hp_loss);
			}
		}
	}

	void ApplyDecloaked(const std::list<TString<48>>& decloaked, const TString<48>& name, unsigned int object)
	{
		for (const TString<48>& entry : decloaked)
		{
			if (name == entry)
			{
				pub::SpaceObj::EQInfo info = {};
				info.type = EQ_CLOAK;
				info.activate = false;
				pub::SpaceObj::ActivateEquipment(object, &info);
			}
		}
	}
}

MissionFormation::MissionFormation() : system(nullptr), rel_angle(0.0f), rel_distance(2500.0f), rel_pos(false),
	has_orientation(false), arrival_obj(0), arrival_index(-1), formation("transport_liberty")
{
	transform.set_identity();
}

// ---- The mission's ships -----------------------------------------------------

// A new NPC ship of the mission, invulnerable / decloaked as the lists say.
void Mission::add_ship(NpcShip* const& ship)
{
	npc_ships.insert(std::map<unsigned int, NpcShip*>::value_type(ship->id, ship));
	ApplyInvulnerable(invulnerables, ship->nickname, ship->id);
	ApplyDecloaked(decloaked_objects, ship->nickname, ship->get_id());
}

// The controller messages go to the random encounters that wait for one;
// one that starts spawns its ships.
void Mission::update_wings(int message, const void* data)
{
	if (!FindPlayer(owner_client) || !owner_player->ship)
	{
		return;
	}

	for (MissionRandomEncounter& encounter : random_encounters)
	{
		if (encounter.enabled && encounter.pzr->handle_event(encounter.params, message, const_cast<void*>(data)))
		{
			encounter.ships_joined = 0;
			encounter.params->spawn(true);
			encounter.enabled = false;
		}
	}
}

MissionOwnedObject* Mission::find_owned_ship(const TString<48>& nickname)
{
	for (MissionOwnedObject& owned : jumpers)
	{
		if (nickname == owned.object->nickname)
		{
			return &owned;
		}
	}
	return nullptr;
}

void Mission::remove_owned_ship(const unsigned int& ship)
{
	for (std::list<MissionOwnedObject>::iterator it = jumpers.begin(); it != jumpers.end(); ++it)
	{
		if (it->object->id == ship)
		{
			jumpers.erase(it);
			return;
		}
	}
}

// A ship went into a jump gate. The player's: the ships that follow him go
// with him (they jump in after a delay, update_jumpers). Another ship of
// the mission that follows him: it appears next to him once he is through
// (on_player_jumped).
void Mission::on_jump_gate(const unsigned int& ship)
{
	if (!FindPlayer(owner_client) || !owner_player->ship)
	{
		return;
	}

	if (ship == owner_player->ship->id)
	{
		if (pub::SpaceObj::GetJumpTarget(owner_player->ship->target, jump_system, jump_gate) == 0)
		{
			for (MissionOwnedObject& owned : jumpers)
			{
				if (owned.owned == 0)
				{
					owned.owned = 2;
					static_cast<NpcShip*>(owned.object)->relocate(nullptr, nullptr, nullptr);
				}
			}
		}
		return;
	}

	NpcShip* npc = find_ship(ship);
	if (npc)
	{
		MissionOwnedObject* owned = find_owned_ship(npc->nickname);
		if (owned)
		{
			owned->owned = 1;
			static_cast<NpcShip*>(owned->object)->relocate(nullptr, nullptr, nullptr);
		}
	}
}

// The heartbeat: once the player's jump is complete, the ships that went
// with him jump in at the gate after jump_in_delay seconds.
void Mission::update_jumpers(float delta)
{
	if (!jumpers_waiting || jump_in_timer == -1.0f)
	{
		return;
	}

	if (jump_in_timer < jump_in_delay)
	{
		jump_in_timer += delta;
		return;
	}

	for (MissionOwnedObject& owned : jumpers)
	{
		if (owned.owned != 2)
		{
			continue;
		}

		NpcShip* npc = static_cast<NpcShip*>(owned.object);
		SystemInfo* system = GetSystemInfo(jump_system);
		system->jump_in(npc, jump_gate);
		npc->cancel_directives();
		npc->set_behavior(nullptr, false, false);

		ShipSystemEnterEvent event;
		event.ship = npc->id;
		event.system = system->get_id();
		event.gate = 0;
		on_ship_system_enter(&event);
		owned.owned = 0;
	}
	jumpers_waiting = false;
	jump_in_timer = -1.0f;
}

// The player came into a system: the ships that follow him appear next to
// the jump gate (above it) or hole he came through, else next to him; the
// ships still waiting for his jump to complete start counting.
void Mission::on_player_jumped(const SystemEnterMessage& message)
{
	for (MissionOwnedObject& owned : jumpers)
	{
		if (owned.owned == 2)
		{
			jumpers_waiting = true;
			continue;
		}
		if (owned.owned != 1)
		{
			continue;
		}

		// (The type is 0 when the player did not come through a gate: the
		// shipped code read it uninitialised then, BUGS.md.)
		unsigned int type = 0;
		pub::SpaceObj::GetType(message.gate, type);

		Transform transform;
		pub::SpaceObj::PosSelectionType selection = POS_NEAR_PLACE;
		Vector position;
		Matrix orientation;

		if (type & OBJ_JUMP_GATE)
		{
			pub::SpaceObj::GetLocation(message.gate, position, orientation);
			position += Vector(0.0f, 0.0f, JUMP_GATE_EXIT_HEIGHT);
			selection = POS_NEAR_JUMP;
			transform.translation = position;
			transform.set_orientation(orientation);
		}
		else if (type & OBJ_JUMP_HOLE)
		{
			pub::SpaceObj::GetLocation(message.gate, position, orientation);
			selection = POS_NEAR_JUMP;
			transform.translation = position;
			transform.set_orientation(orientation);
		}
		else if (FindPlayer(owner_client))
		{
			pub::SpaceObj::GetLocation(owner_player->get_ship_id(), position, orientation);
			selection = POS_NEAR_PLACE;
			transform.translation = position;
			transform.set_orientation(orientation);
		}

		float radius = 0.0f;
		pub::SpaceObj::GetRadius(message.gate, radius, position);
		float ship_radius = 0.0f;
		Vector center;
		pub::SpaceObj::GetRadius(owned.object->get_id(), ship_radius, center);
		const float distance = radius * 1.25f;

		if (pub::SpaceObj::GetEmptyPos(message.system, transform, distance, ship_radius, selection, position) == 0)
		{
			NpcShip* npc = static_cast<NpcShip*>(owned.object);
			npc->relocate(GetSystemInfo(message.system), &position, &orientation);
			npc->cancel_directives();

			ShipSystemEnterEvent event;
			event.ship = npc->id;
			event.system = message.system;
			event.gate = message.gate;
			on_ship_system_enter(&event);
			owned.owned = 0;
		}
	}
}

// ---- The wings of the random encounters ----------------------------------------

// A new ship with the label of a wing joins it: the group of its leader, or
// a new group "<wing>_frm<n>" (the group's label goes to the ship). When the
// wing has all the ships its encounter made, they form up (a formation of
// the encounter's groups, picked by weight; a lone ship breaks formation)
// and the wing is announced.
void Mission::add_to_wing(NpcShip* const& ship)
{
	for (MissionRandomEncounter& wing : random_encounters)
	{
		if (!ship->has_label(wing.id.id))
		{
			continue;
		}

		ship->set_despawn_time(NPC_IN_WING);

		const int leader = ship->leader;
		bool found = false;
		for (MissionWingGroup& group : wing.groups)
		{
			if (leader == group.leader)
			{
				ship->labels.push_back(group.member_label.id);
				group.ships.push_back(ship->get_id());
				found = true;
				break;
			}
		}

		if (!found)
		{
			char name[64];
			sprintf(name, "%s_frm%d", static_cast<const char*>(wing.name), wing.next_group);

			MissionWingGroup group;
			group.label = ID_String(name);
			group.member_label = ID_String(name);
			group.leader = leader;
			group.ships.push_back(ship->get_id());
			ship->labels.push_back(group.member_label.id);
			wing.groups.push_back(group);
			wing.next_group++;
		}

		++wing.ships_joined;
		if (wing.params->ships_created == wing.ships_joined)
		{
			if ((wing.params->flags & 0x3FFFFFFF) != 0)
			{
				NpcList ships;
				for (const MissionWingGroup& group : wing.groups)
				{
					std::multimap<unsigned int, unsigned int>::iterator last = label_objects.upper_bound(group.member_label.id);
					for (std::multimap<unsigned int, unsigned int>::iterator member = label_objects.lower_bound(group.member_label.id);
						member != last; ++member)
					{
						ships.push_back(find_ship(member->second));
					}
				}

				weighted_list<RandomEncounterParams::ShipGroup>::iterator group = wing.params->groups.Pick();
				if (!ships.empty() && group != wing.params->groups.end())
				{
					FormShips(ships, group->first.formation, false);
				}
				else
				{
					BreakFormation(ship);
				}
			}

			std::list<unsigned int> wings;
			wings.push_back(wing.id.id);
			SendContentMessage(id, CONTENT_MSG_ENCOUNTER_LAUNCHED, &wings);
			wing.ships_joined = 0;
		}
		return;
	}
}

// A ship leaves its group (a group without ships goes; a wing without
// groups starts its numbering again).
void Mission::remove_from_groups(const unsigned int& ship)
{
	for (MissionRandomEncounter& wing : random_encounters)
	{
		for (std::list<MissionWingGroup>::iterator group = wing.groups.begin(); group != wing.groups.end();
			++group)
		{
			std::list<int>::iterator it = std::find(group->ships.begin(), group->ships.end(), static_cast<int>(ship));
			if (it != group->ships.end())
			{
				group->ships.erase(it);
				if (group->ships.empty())
				{
					wing.groups.erase(group);
				}
				break;
			}
		}

		if (wing.groups.empty())
		{
			wing.groups.clear();
			wing.next_group = 0;
		}
	}
}

// ---- Finding the mission's objects -----------------------------------------------

// The first ship of a group label that leads (only the first ship of the
// group that is still known counts).
NpcShip* Mission::find_group_ship(const TString<48>& label)
{
	for (MissionRandomEncounter& wing : random_encounters)
	{
		for (MissionWingGroup& group : wing.groups)
		{
			if (_stricmp(group.label.get_string(), label) != 0)
			{
				continue;
			}

			for (int id : group.ships)
			{
				for (std::map<unsigned int, NpcShip*>::iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
				{
					if (it->second->id == static_cast<unsigned int>(id))
					{
						NpcShip* npc = it->second;
						if (npc && IsLeader(npc))
						{
							return npc;
						}
						break;
					}
				}
			}
		}
	}
	return nullptr;
}

// The [MsnShip] record of a nickname (any formation).
MissionShip* Mission::find_msn_ship(const TString<48>& nickname)
{
	for (MissionFormation& formation : formations)
	{
		for (MissionShip& ship : formation.ships)
		{
			if (_stricmp(ship.nickname, nickname) == 0)
			{
				return &ship;
			}
		}
	}
	return nullptr;
}

MissionSolar* Mission::find_solar(const TString<48>& nickname)
{
	for (MissionSolar& solar : solars)
	{
		if (_stricmp(solar.name, nickname) == 0)
		{
			return &solar;
		}
	}
	return nullptr;
}

// The costume of a ship's [NPC], or of a solar.
Costume* Mission::find_costume(const TString<48>& nickname)
{
	MissionShip* ship = find_msn_ship(nickname);
	if (ship)
	{
		std::map<unsigned int, SpaceNpc>::iterator it = npcs.find(ship->npc_nickname.id);
		return it != npcs.end() ? &it->second.costume : nullptr;
	}

	MissionSolar* solar = find_solar(nickname);
	return solar ? &solar->costume : nullptr;
}

NpcShip* Mission::find_ship(const unsigned int& ship)
{
	std::map<unsigned int, NpcShip*>::const_iterator it = npc_ships.find(ship);
	return it != npc_ships.end() ? it->second : nullptr;
}

// A ship by nickname (one in space only while the player is), else the
// leading ship of a formation or group of that name.
NpcShip* Mission::find_ship(const TString<48>& nickname)
{
	if (FindPlayer(owner_client) && owner_player->ship)
	{
		for (std::map<unsigned int, NpcShip*>::const_iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
		{
			if (_stricmp(it->second->nickname, nickname) == 0)
			{
				if (it->second)
				{
					return it->second;
				}
				break;
			}
		}
	}
	return find_formation_ship(nickname);
}

// The formation of a nickname, or the one with a ship of that nickname.
MissionFormation* Mission::find_formation(const TString<48>& nickname)
{
	for (MissionFormation& formation : formations)
	{
		if (_stricmp(formation.nickname, nickname) == 0)
		{
			return &formation;
		}

		for (const MissionShip& ship : formation.ships)
		{
			if (_stricmp(ship.nickname, nickname) == 0)
			{
				return &formation;
			}
		}
	}
	return nullptr;
}

// The leading ship of the formation of a nickname (the first of its ships
// in space that leads), else of the group of that label.
NpcShip* Mission::find_formation_ship(const TString<48>& nickname)
{
	for (MissionFormation& formation : formations)
	{
		if (_stricmp(formation.nickname, nickname) != 0)
		{
			continue;
		}

		for (const MissionShip& ship : formation.ships)
		{
			for (std::map<unsigned int, NpcShip*>::iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
			{
				if (_stricmp(it->second->nickname, ship.nickname) == 0)
				{
					if (it->second && IsLeader(it->second))
					{
						return it->second;
					}
					break;
				}
			}
		}
	}
	return find_group_ship(nickname);
}

// The id of a ship by nickname ("Player": the player's ship); 0 while the
// player has no ship.
unsigned int Mission::find_ship_id(const TString<48>& nickname)
{
	if (FindPlayer(owner_client) == nullptr || owner_player->ship == nullptr)
	{
		return 0;
	}

	if (_stricmp(nickname, PLAYER_NICKNAME) == 0)
	{
		return owner_player->ship->get_id();
	}

	NpcShip* npc = find_ship(nickname);
	return npc != nullptr ? npc->get_id() : 0;
}

MissionSolar* Mission::find_solar(const unsigned int& solar)
{
	for (MissionSolar& entry : solars)
	{
		if (entry.id == solar)
		{
			return &entry;
		}
	}
	return nullptr;
}

// The id of a [MsnSolar], else of a solar of the player's system by
// nickname (0 while the player has no ship).
unsigned int Mission::find_solar_id(const TString<48>& nickname)
{
	if (!FindPlayer(owner_client) || !owner_player->ship)
	{
		return 0;
	}

	unsigned int id = 0;
	for (const MissionSolar& solar : solars)
	{
		if (solar.name == nickname)
		{
			id = solar.id;
			break;
		}
	}

	if (IsNullID(id))
	{
		id = pub::GetNicknameId(nickname);
		if (!IsSolar(id, owner_player->get_system()))
		{
			id = 0;
		}
	}
	return id;
}

MissionLoot* Mission::find_loot(const unsigned int& loot)
{
	for (MissionLoot& entry : loots)
	{
		if (entry.id == loot)
		{
			return &entry;
		}
	}
	return nullptr;
}

unsigned int Mission::find_loot_id(const TString<48>& nickname)
{
	for (const MissionLoot& loot : loots)
	{
		if (loot.name == nickname)
		{
			return loot.id;
		}
	}
	return 0;
}

// The id of a ship, loot or solar of a nickname (0 while the player has no
// ship).
unsigned int Mission::find_object_id(const TString<48>& name)
{
	if (!FindPlayer(owner_client) || !owner_player->ship)
	{
		return 0;
	}

	unsigned int object = find_ship_id(name);
	if (IsNullID(object))
	{
		object = find_loot_id(name);
	}
	if (IsNullID(object))
	{
		object = find_solar_id(name);
	}
	return object;
}

// The nickname of a ship, solar, the player's ship or loot of the mission
// (empty if none).
TString<48> Mission::get_object_name(const unsigned int& object)
{
	TString<48> name;

	if (NpcShip* ship = find_ship(object))
	{
		name = ship->nickname;
	}
	else if (MissionSolar* solar = find_solar(object))
	{
		name = solar->name;
	}
	else if (FindPlayer(owner_client))
	{
		if (owner_player->ship && object == owner_player->ship->id)
		{
			name = PLAYER_NICKNAME;
		}
		else if (MissionLoot* loot = find_loot(object))
		{
			name = loot->name;
		}
	}
	return name;
}

// Whether a client is one whose ship docked.
bool Mission::is_docked_client(unsigned int id)
{
	return std::find(docked_clients.begin(), docked_clients.end(), id) != docked_clients.end();
}

// ---- Making the mission's objects --------------------------------------------------

// The ships of a [MsnFormation] / [MsnShip] record. Each comes from its
// [NPC] (a random name of the NPC's faction - the gender by the NPC's voice
// - or the NPC's own; its [NPCShipArch] from the mission's npc_ship_file or
// the global ones; the faction's looks where the NPC has none) and is
// placed at the record's position or relative to the player or a ship of
// the mission, moved to a free place of its radius. The first ship's place
// is the formation's; the ships fly in the record's formation and are made
// in the record's system (or the player's) at its arrival object.
void Mission::spawn_formation(MissionFormation& formation)
{
	Transform leader = formation.transform;
	std::list<NpcShipInfo> created;

	for (std::vector<MissionShip>::iterator ship = formation.ships.begin(); ship != formation.ships.end();
		++ship)
	{
		std::map<unsigned int, SpaceNpc>::iterator it = npcs.find(ship->npc_nickname.id);
		if (it == npcs.end())
		{
			continue;
		}

		created.push_back(NpcShipInfo());
		NpcShipInfo& info = created.back();
		SpaceNpc& npc = it->second;
		NpcRepInfo name;

		if (ship->random_name)
		{
			VoiceInfo* voice = npc.voice ? FindVoiceInfo(npc.voice) : nullptr;
			if (voice && voice->has(VOICE_MALE))
			{
				name.gender = 1;
			}
			else if (voice && voice->has(VOICE_FEMALE))
			{
				name.gender = 2;
			}
			else
			{
				PickNpcGender(npc.affiliation, name);
			}

			CreateNpcName(npc.affiliation, NpcNameInfo(), name, false);
			CreateNpcRep(name, info.rep);
		}
		else
		{
			CreateNpcRep(npc, info.rep);
		}

		info.nickname = ship->nickname;

		const NpcShipArch* arch = FindNpcShipArch(npc.npc_ship_arch.id, npc_ship_archs);
		if (arch)
		{
			ApplyNpcShipArch(info, arch, nullptr, nullptr);
		}
		else if (!SetNpcShipArch(info, npc.npc_ship_arch.id, nullptr, nullptr))
		{
			created.pop_back();
			continue;
		}

		info.voice = npc.voice;
		info.costume = npc.costume;

		if (IsNullID(npc.costume.head) || IsNullID(npc.voice))
		{
			FactionProps* props = FindFactionProps(npc.affiliation);
			if (props)
			{
				if (IsNullID(npc.costume.head))
				{
					props->pick_costume(name.gender, info.costume);
				}
				if (IsNullID(npc.voice))
				{
					props->pick_voice(name.gender, info.voice);
				}
			}
		}

		Transform transform;
		if (!formation.rel_pos)
		{
			transform = formation.transform;
		}
		else
		{
			Transform origin;
			if (_stricmp(formation.rel_object, PLAYER_NICKNAME) == 0)
			{
				if (FindPlayer(owner_client) && owner_player->ship)
				{
					origin.translation = owner_player->ship->get_position();
					origin.set_orientation(owner_player->ship->get_orientation());
				}
			}
			else if (NpcShip* object = find_ship(formation.rel_object))
			{
				origin.translation = object->get_position();
				origin.set_orientation(object->get_orientation());
			}

			if (!formation.has_orientation)
			{
				GetRandomPlacement(origin, formation.rel_angle, formation.rel_distance, transform);
			}
			else
			{
				// As shipped: only the place is relative; the ship keeps no
				// orientation of its own.
				const Vector offset(static_cast<float>(cos(formation.rel_angle) * formation.rel_distance), 0.0f,
					static_cast<float>(-(sin(formation.rel_angle) * formation.rel_distance)));
				transform.translation = origin.rotate_translate(offset);
			}
		}

		if (FindPlayer(owner_client))
		{
			SystemInfo* system = owner_player->get_system();
			if (system && ship->radius > 0.0f)
			{
				bool empty = true;
				pub::SpaceObj::IsPosEmpty(system->get_id(), transform.translation, ship->radius, empty);
				if (!empty)
				{
					pub::SpaceObj::GetEmptyPos(system->get_id(), transform, ship->radius, ship->radius,
						POS_NEAR_PLACE, transform.translation);
				}
			}
		}

		if (ship == formation.ships.begin())
		{
			leader.set_position(transform.get_position());
			leader.set_orientation(transform.get_orientation());
		}

		info.position = transform.translation;
		info.orientation = transform;
		info.creation_type = 0;
		info.controller = id;
		info.labels = ship->labels;
		info.dock_index = formation.arrival_index;
		info.cargo = ship->cargo;
		info.priority = static_cast<pub::AI::DirectivePriority>(ship->ol_priority);
		info.hit_points = ship->hit_points;

		MissionShip* record = find_msn_ship(info.nickname);
		if (record)
		{
			record->jumper = ship->jumper;
		}

		std::map<unsigned int, RefList>::iterator objectives = obj_lists.find(ship->init_objectives.id);
		if (objectives != obj_lists.end())
		{
			info.directives = ToDirectiveList(objectives->second);
		}

		std::map<unsigned int, RefList>::iterator behavior = meta_behaviors.find(ship->init_metabehavior.id);
		if (behavior != meta_behaviors.end())
		{
			info.directives.release_all();
			info.behavior = static_cast<MetaBehaviorInfo*>(behavior->second.items.front());
		}
	}

	bool failed = false;
	if (!formation.formation.IsEmpty())
	{
		const Formation* shape = FindFormation(formation.formation.id);
		if (shape)
		{
			FormUpShips(created, shape, leader);
		}
		else
		{
			failed = true;
		}
	}

	unsigned int queue = formation.arrival_obj;
	if (formation.arrival_object.len != 0)
	{
		queue = find_solar_id(formation.arrival_object);
	}

	SystemInfo* system = formation.system;
	if (system == nullptr && FindPlayer(owner_client))
	{
		system = owner_player->get_system();
	}
	if (system && !failed)
	{
		system->create_ships(created, queue, nullptr);
	}
}

// The solar of a [MsnSolar] in the player's system, moved to a free place
// of its radius: its reputation (the faction's looks where it has none),
// no state graph but its pilot, its labels, invulnerability, cloak and mark.
bool Mission::spawn_solar(MissionSolar& solar)
{
	if (!FindPlayer(owner_client))
	{
		return false;
	}

	SystemInfo* system = owner_player->get_system();
	if (system == nullptr)
	{
		return false;
	}

	pub::SpaceObj::SolarInfo info;
	strcpy(info.nickname, solar.name);
	solar.id = pub::GetNicknameId(info.nickname);
	info.unknown00 = id;
	info.archID = solar.archetype;
	info.system = system->get_id();

	Vector position = solar.transform.translation;
	if (solar.radius > 0.0f)
	{
		bool empty = true;
		pub::SpaceObj::IsPosEmpty(system->get_id(), solar.transform.translation, solar.radius, empty);
		if (!empty)
		{
			pub::SpaceObj::GetEmptyPos(system->get_id(), solar.transform, solar.radius, solar.radius, POS_NEAR_PLACE,
				position);
		}
	}

	info.position = position;
	info.orientation = solar.transform;
	info.vibe = solar.vibe;
	info.loadout = solar.loadout;
	info.base = solar.base;
	info.voiceID = solar.voice;
	info.unknown80 = solar.visit != 0;
	info.costume = solar.costume;

	pub::Reputation::Alloc(info.vibe, solar.text, FmtStr());
	pub::Reputation::SetAffiliation(info.vibe, solar.faction);

	if (IsNullID(solar.costume.head) || IsNullID(solar.voice))
	{
		FactionProps* props = FindFactionProps(solar.faction);
		if (props)
		{
			int gender = 0;
			props->pick_gender(gender);
			if (IsNullID(solar.costume.head))
			{
				props->pick_costume(gender, info.costume);
			}
			if (IsNullID(solar.voice))
			{
				props->pick_voice(gender, info.voiceID);
			}
		}
	}

	if (pub::SpaceObj::CreateSolar(solar.id, info) != 0)
	{
		return false;
	}

	pub::AI::SetPersonalityParams params;
	params.stateGraph = pub::StateGraph::get_state_graph("NOTHING", static_cast<pub::StateGraph::Type>(0));
	params.directiveCallback = nullptr;
	params.contentCallback = nullptr;
	if (solar.has_pilot)
	{
		params.personalityValid = true;
		params.personality = solar.personality;
	}
	pub::AI::SubmitState(solar.id, &params);
	solar.state = 1;

	for (unsigned int label : solar.labels)
	{
		label_objects.insert(std::multimap<unsigned int, unsigned int>::value_type(label, solar.id));
	}
	ApplyInvulnerable(invulnerables, solar.name, solar.id);
	ApplyDecloaked(decloaked_objects, solar.name, solar.id);

	if (std::find(marked_objects.begin(), marked_objects.end(), solar.name) != marked_objects.end())
	{
		pub::Player::MarkObj(owner_client, solar.id, 1);
	}

	system->add_solar(solar.id);
	return true;
}

// The loot of a [MsnLoot] in the player's system (relative to an object of
// the mission with "rel_pos_obj"), its labels and invulnerability.
void Mission::spawn_loot(MissionLoot& loot)
{
	if (!FindPlayer(owner_client) || !owner_player->get_system())
	{
		return;
	}

	loot.loot.system = owner_player->get_system()->get_id();
	loot.loot.canAITractor = false;
	loot.loot.isMissionLoot = loot.mission_loot;

	if (loot.rel_pos)
	{
		const unsigned int object = find_object_id(loot.rel_object);
		if (IsNullID(object))
		{
			return;
		}

		Vector position;
		Matrix orientation;
		if (pub::SpaceObj::GetLocation(object, position, orientation) != 0)
		{
			return;
		}
		loot.loot.position = position + loot.rel_offset;
	}

	if (pub::SpaceObj::CreateLoot(loot.id, loot.loot) != 0)
	{
		return;
	}

	loot.state = 1;
	for (unsigned int label : loot.labels)
	{
		label_objects.insert(std::multimap<unsigned int, unsigned int>::value_type(label, loot.id));
	}
	ApplyInvulnerable(invulnerables, loot.name, loot.id);
}

// The solars are to be made again: the system forgets the ones it spawned.
void Mission::reset_solars()
{
	for (MissionSolar& solar : solars)
	{
		solar.state = 0;
	}

	SystemInfo* system = owner_player->get_system();
	if (system)
	{
		system->destroy_solars();
	}
}

// The solar of a nickname, made at 'transform' if one is given (the record
// keeps its own place).
bool Mission::spawn_solar(const TString<48>& nickname, const Transform* transform)
{
	bool created = false;
	for (MissionSolar& solar : solars)
	{
		if (_stricmp(solar.name, nickname) != 0)
		{
			continue;
		}

		const Transform saved = solar.transform;
		if (transform)
		{
			solar.transform.set_position(transform->get_position());
			solar.transform.set_orientation(transform->get_orientation());
		}
		created = spawn_solar(solar);
		solar.transform.set_position(saved.get_position());
		solar.transform.set_orientation(saved.get_orientation());
	}
	return created;
}
