#include <stdio.h>
#include <string.h>

#include <list>
#include <map>

#include <Common/BehaviorTypes.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Server/ControllerMessages.h>
#include <Server/Space/SpaceMessages.h>
#include <Server/pub.h>

#include "ContentInternal.h"
#include "MissionScript/MissionScript.h"

/*
 * ConditionsSpace.cpp
 *
 * The conditions on what happens to ships and objects in space: scans, hits,
 * damage, destruction, loot, comm lines, maneuvers, launches, jumps, trade
 * lanes, the systems the player and the mission's NPCs come into and leave,
 * and the random encounters of the mission.
 */

namespace
{
	// "ANY" or a system's nickname.
	void ReadSystem(const char* name, unsigned int& system)
	{
		if (_stricmp(name, "ANY"))
		{
			pub::GetSystemID(system, name);
		}
	}

	// An id that is not set matches anything.
	bool Matches(unsigned int id, unsigned int expected)
	{
		return IsNullID(expected) || id == expected;
	}
}

// ---- Scans, hits, damage, destruction, loot --------------------------------

// "Cnd_CargoScanned = scanner, scanned" ("none": any)
void Cnd_CargoScanned::read(INI_Reader& ini)
{
	if (!ini.is_value_empty(0) && !ini.is_value_empty(1))
	{
		scanner = ini.get_value_string(0);
		scanned = ini.get_value_string(1);
	}
}

void Cnd_CargoScanned::activate()
{
	if (strcmp(scanner, "none"))
	{
		scanner_id = mission->find_ship_id(scanner);
	}
	if (strcmp(scanned, "none"))
	{
		scanned_id = mission->find_ship_id(scanned);
	}
}

// CONTROLLER_MSG_SCAN_CARGO (the scanner, the scanned object). As shipped,
// the condition never holds without a scanner.
bool Cnd_CargoScanned::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	bool missing = false;

	if (strcmp(scanner, "none") && IsNullID(scanner_id))
	{
		scanner_id = mission->find_ship_id(scanner);
		if (IsNullID(scanner_id))
		{
			missing = true;
		}
	}

	if (strcmp(scanned, "none") && IsNullID(scanned_id))
	{
		scanned_id = mission->find_ship_id(scanned);
		if (IsNullID(scanned_id))
		{
			return false;
		}
	}

	if (missing || IsNullID(scanner_id))
	{
		return false;
	}

	const unsigned int* ids = static_cast<const unsigned int*>(data);

	if (!IsNullID(scanned_id))
	{
		return scanner_id == ids[0] && scanned_id == ids[1];
	}
	return scanner_id == ids[0];
}

// "Cnd_Destroyed = label [, count [, EXPLODE / SILENT / ALL /
// ALL_IGNORE_LANDING [, killer]]]"
void Cnd_Destroyed::read(INI_Reader& ini)
{
	object.id = CreateID(ini.get_value_string(0));

	if (!ini.is_value_empty(1) && ini.get_value_int(1) >= -1)
	{
		expected = ini.get_value_int(1);
	}

	if (!ini.is_value_empty(2))
	{
		const char* how = ini.get_value_string(2);

		if (!_stricmp(how, "EXPLODE"))
		{
			kind = FUSE;
		}
		else if (!_stricmp(how, "SILENT"))
		{
			kind = VANISH;
		}
		else if (!_stricmp(how, "ALL"))
		{
			kind = 999;
		}
		else if (!_stricmp(how, "ALL_IGNORE_LANDING"))
		{
			kind = 998;
		}
	}

	if (!ini.is_value_empty(3))
	{
		killer = ini.get_value_string(3);
	}
}

void Cnd_Destroyed::activate()
{
	count = 0;
	if (killer.len != 0)
	{
		killer_id = mission->find_ship_id(killer);
	}
}

// An object of the label is destroyed (by the killer, the way the line
// says; ALL_IGNORE_LANDING: any way while the player is in space): the count
// is reached, or (-1) it was the last one of the label.
bool Cnd_Destroyed::test(int event, const void* data)
{
	const ObjectDestroyedMessage* destroyed = static_cast<const ObjectDestroyedMessage*>(data);

	if (data == nullptr || !FindPlayer(mission->owner_client))
	{
		return false;
	}

	if (!(static_cast<int>(destroyed->type) == kind || kind == 999 ||
		(mission->owner_player->ship != nullptr && kind == 998)))
	{
		return false;
	}

	if (!mission->has_label(destroyed->object, object.id))
	{
		return false;
	}

	if (killer.len != 0 && IsNullID(killer_id))
	{
		killer_id = mission->find_ship_id(killer);
	}

	if (!Matches(destroyed->killer, killer_id))
	{
		return false;
	}

	if (expected == -1)
	{
		return static_cast<int>(mission->label_objects.count(object.id)) <= 1;
	}
	return ++count == expected;
}

void Cnd_Destroyed::save(FILE* file)
{
	fprintf(file, "Cnd_Destroyed = %d\n", count);
}

void Cnd_Destroyed::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_Destroyed"))
		{
			count = ini.get_value_int(0);
		}
	}
}

// "Cnd_HealthDec = object, health [, attacker]"
void Cnd_HealthDec::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	health = ini.get_value_float(1);
	if (!ini.is_value_empty(2))
	{
		attacker = ini.get_value_string(2);
	}
}

void Cnd_HealthDec::activate()
{
	if (object.len != 0)
	{
		object_id = mission->find_object_id(object);
	}
	if (attacker.len != 0)
	{
		attacker_id = mission->find_object_id(attacker);
	}
}

// The object's health fell to 'health' or below: with the data of
// CONTROLLER_MSG_DAMAGE (a hit of the hull, from the attacker if one is
// given), without data the current health (only when no attacker is given).
bool Cnd_HealthDec::test(int event, const void* data)
{
	if (data != nullptr)
	{
		const DamageMessage* damage = static_cast<const DamageMessage*>(data);
		bool missing = false;

		if (IsNullID(object_id) && object.len != 0)
		{
			object_id = mission->find_object_id(object);
			if (IsNullID(object_id))
			{
				missing = true;
			}
		}

		if (IsNullID(attacker_id) && attacker.len != 0)
		{
			attacker_id = mission->find_object_id(attacker);
			if (IsNullID(attacker_id))
			{
				missing = true;
			}
		}

		return !missing && object_id == damage->object && damage->equipType == 0 && damage->groupType == 0 &&
			damage->relativeHealth <= health && (attacker.len == 0 || attacker_id == damage->inflictor);
	}

	if (object.len != 0 && attacker.len == 0 && FindPlayer(mission->owner_client) && mission->owner_player->ship != nullptr)
	{
		object_id = mission->find_object_id(object);
		if (!IsNullID(object_id))
		{
			float relative = 0.0f;

			pub::SpaceObj::GetRelativeHealth(object_id, relative);
			return relative <= health;
		}
	}
	return false;
}

// "Cnd_ProjHit = target, hits [, source]"
void Cnd_ProjHit::read(INI_Reader& ini)
{
	target = ini.get_value_string(0);
	hits = ini.get_value_int(1);
	if (!ini.is_value_empty(2))
	{
		source = ini.get_value_string(2);
	}
}

void Cnd_ProjHit::activate()
{
	target_id = mission->find_object_id(target);
	if (source.len != 0)
	{
		source_id = mission->find_object_id(source);
	}
	count = 0;
}

// The target is hit (by the source) the number of times.
bool Cnd_ProjHit::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const DamageMessage* hit = static_cast<const DamageMessage*>(data);

	if (IsNullID(target_id))
	{
		target_id = mission->find_object_id(target);
	}
	if (source.len != 0 && IsNullID(source_id))
	{
		source_id = mission->find_object_id(source);
	}

	return !IsNullID(target_id) && hit->object == target_id && Matches(hit->inflictor, source_id) && ++count >= hits;
}

void Cnd_ProjHit::save(FILE* file)
{
	fprintf(file, "Cnd_ProjHit = %d\n", count);
}

void Cnd_ProjHit::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_ProjHit"))
		{
			count = ini.get_value_int(0);
		}
	}
}

// "Cnd_ProjHitShipToLbl = label, hits [, source]"
void Cnd_ProjHitShipToLbl::read(INI_Reader& ini)
{
	label.id = CreateID(ini.get_value_string(0));
	hits = ini.get_value_int(1);
	if (!ini.is_value_empty(2))
	{
		source = ini.get_value_string(2);
	}
}

void Cnd_ProjHitShipToLbl::activate()
{
	if (source.len != 0)
	{
		source_id = mission->find_object_id(source);
	}
	count = 0;
}

// The objects of the label are hit (by the source) the number of times.
bool Cnd_ProjHitShipToLbl::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const DamageMessage* hit = static_cast<const DamageMessage*>(data);

	if (source.len != 0)
	{
		source_id = mission->find_object_id(source);
	}

	if (!mission->has_label(hit->object, label.id))
	{
		return false;
	}

	return Matches(hit->inflictor, source_id) && ++count >= hits;
}

void Cnd_ProjHitShipToLbl::save(FILE* file)
{
	fprintf(file, "Cnd_ProjHitShipToLbl = %d\n", count);
}

void Cnd_ProjHitShipToLbl::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_ProjHitShipToLbl"))
		{
			count = ini.get_value_int(0);
		}
	}
}

// "Cnd_LootAcquired = loot label, ship [, amount]"
void Cnd_LootAcquired::read(INI_Reader& ini)
{
	loot.id = CreateID(ini.get_value_string(0));
	ship = ini.get_value_string(1);
	if (!ini.is_value_empty(2))
	{
		amount = ini.get_value_int(2);
	}
}

void Cnd_LootAcquired::activate()
{
	count = 0;
}

// CONTROLLER_MSG_TRACTORED (the loot, the ship): the ship picked up loot of
// the label - 'amount' of them, or all the objects of the label (-1).
bool Cnd_LootAcquired::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const TractoredMessage* acquired = static_cast<const TractoredMessage*>(data);
	const unsigned int ship_id = mission->find_ship_id(ship);

	if (mission->has_label(acquired->loot, loot.id) && ship_id == acquired->ship)
	{
		count++;
	}

	return (ship_id == acquired->ship && amount == -1 && count == static_cast<int>(mission->label_objects.count(loot.id))) ||
		amount == count;
}

void Cnd_LootAcquired::save(FILE* file)
{
	fprintf(file, "Cnd_LootAcquired = %d\n", count);
}

void Cnd_LootAcquired::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_LootAcquired"))
		{
			count = ini.get_value_int(0);
		}
	}
}

// ---- Comm lines and maneuvers ---------------------------------------------

// "Cnd_CommComplete = comm [, sender]"
void Cnd_CommComplete::read(INI_Reader& ini)
{
	comm = pub::GetNicknameId(ini.get_value_string(0));
	if (!ini.is_value_empty(1))
	{
		sender = ini.get_value_string(1);
	}
}

void Cnd_CommComplete::activate()
{
	if (sender.len != 0)
	{
		sender_id = mission->find_ship_id(sender);
	}
}

// The comm line is complete (from the sender).
bool Cnd_CommComplete::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const CommCompleteMessage* done = static_cast<const CommCompleteMessage*>(data);

	if (sender.len == 0)
	{
		return done->arg3 == comm;
	}

	sender_id = mission->find_ship_id(sender);
	return !IsNullID(sender_id) && done->arg3 == comm && done->arg1 == sender_id;
}

// "Cnd_PlayerManeuver = maneuver [, target]" (a target containing
// "inverse": the player does not fly it)
void Cnd_PlayerManeuver::read(INI_Reader& ini)
{
	maneuver = BehaviorTypes::get_behavior_id(ini.get_value_string(0));

	if (!ini.is_value_empty(1))
	{
		target = ini.get_value_string(1);
		if (strstr(target, "inverse"))
		{
			inverse = true;
		}
	}
}

void Cnd_PlayerManeuver::activate()
{
	if (target.len != 0)
	{
		target_id = mission->find_ship_id(target);
	}
}

// The player's ship flies the maneuver (at the target; the formation
// maneuver: in the formation of the ship it targets).
bool Cnd_PlayerManeuver::test(int event, const void* data)
{
	bool result = false;

	if (FindPlayer(mission->owner_client))
	{
		const unsigned int ship = mission->owner_player->get_ship_id();
		const int behavior = pub::AI::get_behavior_id(ship);
		unsigned int targeted = 0;

		pub::SpaceObj::GetTarget(ship, targeted);
		if (behavior == maneuver)
		{
			if (behavior == BEHAVIOR_FORMATION)
			{
				PlayerShip* player = mission->owner_player->ship;
				NpcShip* other = mission->find_ship(targeted);

				if (other != nullptr && player != nullptr && other->leader == player->leader)
				{
					result = true;
				}
			}
			else if (target_id == 0 || targeted == target_id)
			{
				result = true;
			}
		}
	}

	return inverse ? !result : result;
}

// ---- Launches, jumps, systems, trade lanes ----------------------------------

// CONTROLLER_MSG_PLAYER_LAUNCH (the client).
bool Cnd_PlayerLaunch::test(int event, const void* data)
{
	return data != nullptr && *static_cast<const unsigned int*>(data) == mission->owner_client;
}

// "Cnd_LaunchComplete = ship [, base]"
void Cnd_LaunchComplete::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	if (!ini.is_value_empty(1))
	{
		base = ini.get_value_string(1);
		base_id = pub::GetNicknameId(base);
	}
}

void Cnd_LaunchComplete::activate()
{
	ship_id = mission->find_ship_id(ship);
}

// The ship launched (from the base, if one is given).
bool Cnd_LaunchComplete::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const ShipEventMessage* launch = static_cast<const ShipEventMessage*>(data);

	if (IsNullID(ship_id))
	{
		ship_id = mission->find_ship_id(ship);
	}

	return !IsNullID(ship_id) && launch->ship == ship_id && Matches(launch->param, base_id);
}

// "Cnd_JumpgateAct = gate"
void Cnd_JumpgateAct::read(INI_Reader& ini)
{
	gate = ini.get_value_string(0);
	gate_id = pub::GetNicknameId(gate);
}

// CONTENT_MSG_JUMPGATE_ACTIVATED (the gate's nickname id).
bool Cnd_JumpgateAct::test(int event, const void* data)
{
	return data != nullptr && *static_cast<const unsigned int*>(data) == gate_id;
}

// "Cnd_JumpInComplete = system" (ANY: every system)
void Cnd_JumpInComplete::read(INI_Reader& ini)
{
	ReadSystem(ini.get_value_string(0), system);
}

// The player's ship completed its jump into the system.
bool Cnd_JumpInComplete::test(int event, const void* data)
{
	const ShipEventMessage* jump = static_cast<const ShipEventMessage*>(data);

	return jump != nullptr && Matches(jump->param, system) && FindPlayer(mission->owner_client) &&
		jump->ship == mission->owner_player->get_ship_id();
}

// "Cnd_SpaceEnter = system" (none or "no_params": any)
void Cnd_SpaceEnter::read(INI_Reader& ini)
{
	TString<64> name(ini.get_value_string(0));

	if (!ini.is_value_empty(0) && strcmp(name, "no_params"))
	{
		pub::GetSystemID(system, ini.get_value_string(0));
	}
}

// The player launched into the system.
bool Cnd_SpaceEnter::test(int event, const void* data)
{
	return data != nullptr && Matches(*static_cast<const unsigned int*>(data), system);
}

// "Cnd_SpaceExit = system" (none or "no_params": any)
void Cnd_SpaceExit::read(INI_Reader& ini)
{
	TString<64> name(ini.get_value_string(0));

	if (!ini.is_value_empty(0) && strcmp(name, "no_params"))
	{
		pub::GetSystemID(system, ini.get_value_string(0));
	}
}

// The player's ship left space in the system.
bool Cnd_SpaceExit::test(int event, const void* data)
{
	return data != nullptr && Matches(*static_cast<const unsigned int*>(data), system);
}

// "Cnd_SystemEnter = system [, from]" (ANY: any)
void Cnd_SystemEnter::read(INI_Reader& ini)
{
	ReadSystem(ini.get_value_string(0), system);

	if (!ini.is_value_empty(1))
	{
		ReadSystem(ini.get_value_string(1), from_system);
	}
}

// The player enters the system (from the other one); without data: the
// player is in the system.
bool Cnd_SystemEnter::test(int event, const void* data)
{
	if (data != nullptr)
	{
		const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);

		return Matches(enter->system, system) && Matches(enter->fromSystem, from_system);
	}
	return mission->owner_player->get_system_id() == system;
}

// "Cnd_SystemExit = system [, to]" (ANY: any)
void Cnd_SystemExit::read(INI_Reader& ini)
{
	ReadSystem(ini.get_value_string(0), system);

	if (!ini.is_value_empty(1))
	{
		ReadSystem(ini.get_value_string(1), to_system);
	}
}

// The player leaves the system (for the other one).
bool Cnd_SystemExit::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const SystemExitMessage* exit = static_cast<const SystemExitMessage*>(data);

	return Matches(exit->system, system) && Matches(exit->toSystem, to_system);
}

Cnd_TLEntered::Cnd_TLEntered(MissionBase* mission) : TriggerCondition(mission), ship(""), ring(""), other_ring(""),
	ship_id(0), ring_id(0), other_ring_id(0)
{
}

// "Cnd_TLEntered = ship, ring, other ring": the ship enters the trade lane
// between the rings.
void Cnd_TLEntered::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	ring = ini.get_value_string(1);
	other_ring = ini.get_value_string(2);
	ring_id = pub::GetNicknameId(ring);
	other_ring_id = pub::GetNicknameId(other_ring);
}

void Cnd_TLEntered::activate()
{
	ship_id = mission->find_ship_id(ship);
}

bool Cnd_TLEntered::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const TradelaneMessage* lane = static_cast<const TradelaneMessage*>(data);

	ship_id = mission->find_ship_id(ship);
	return !IsNullID(ship_id) && lane->ship == ship_id && lane->ring1 == ring_id && lane->ring2 == other_ring_id;
}

Cnd_TLExited::Cnd_TLExited(MissionBase* mission) : TriggerCondition(mission), ship(""), ring(""), ship_id(0),
	other_ring_id(0), ring_id(0)
{
}

// "Cnd_TLExited = ship, ring [, other ring]" (ANY: any ring): the ship
// leaves the trade lane at the ring. The rings are matched crosswise with
// the event's (its second ring with "ring", its first with "other ring").
void Cnd_TLExited::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	ring = ini.get_value_string(1);
	if (_stricmp(ring, "ANY"))
	{
		ring_id = pub::GetNicknameId(ring);
	}

	if (!ini.is_value_empty(2))
	{
		other_ring = ini.get_value_string(2);
		other_ring_id = pub::GetNicknameId(other_ring);
	}
}

void Cnd_TLExited::activate()
{
	ship_id = mission->find_ship_id(ship);
}

bool Cnd_TLExited::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const TradelaneMessage* lane = static_cast<const TradelaneMessage*>(data);

	ship_id = mission->find_ship_id(ship);
	return !IsNullID(ship_id) && lane->ship == ship_id && Matches(lane->ring2, ring_id) &&
		Matches(lane->ring1, other_ring_id);
}

// ---- The mission's NPCs and encounters ------------------------------------

Cnd_NPCSystemEnter::Cnd_NPCSystemEnter(MissionBase* mission) : TriggerCondition(mission), system(0), any(false),
	waiting(false), start(0.0f), elapsed(0.0f), delay(0.0f), same_system(false)
{
}

// "Cnd_NPCSystemEnter = system, npc, npc ..." (ANY: every system; the
// player is always one of them, the last).
void Cnd_NPCSystemEnter::read(INI_Reader& ini)
{
	if (!_stricmp(ini.get_value_string(0), "ANY"))
	{
		any = true;
	}
	else
	{
		pub::GetSystemID(system, ini.get_value_string(0));
	}

	for (int i = 1; !ini.is_value_empty(i) && i < 50; i++)
	{
		if (_stricmp(ini.get_value_string(i), PLAYER_NICKNAME))
		{
			npcs.push_back(CndNpcEntry(ini.get_value_string(i)));
		}
	}
	npcs.push_back(CndNpcEntry(PLAYER_NICKNAME));
}

void Cnd_NPCSystemEnter::activate()
{
	tracked = npcs;
}

// CONTENT_MSG_SHIP_SYSTEM_ENTER (a ship entered a system): the tracked NPCs
// are all in the system (an NPC that does not exist and is not still expected
// is dropped); when the player came through a jump gate or hole, the
// condition holds 10 s later. CONTENT_MSG_NPC_CREATED: when the last NPC of a
// save game is created in the system, the condition holds 2 s later. The
// heartbeat runs those delays.
bool Cnd_NPCSystemEnter::test(int event, const void* data)
{
	bool result = false;

	if (event == CONTENT_MSG_SHIP_SYSTEM_ENTER)
	{
		const ShipSystemEnterEvent* jump = static_cast<const ShipSystemEnterEvent*>(data);

		result = true;
		for (std::list<CndNpcEntry>::iterator it = tracked.begin(); it != tracked.end();)
		{
			const unsigned int ship = mission->find_ship_id(it->name);

			if (!IsNullID(ship))
			{
				if (ship == jump->ship)
				{
					if (!IsNullID(jump->system) && (jump->system == system || any))
					{
						it->system = jump->system;
					}
					else
					{
						result = false;
					}
				}
				else if (it->system != jump->system)
				{
					result = false;
				}
			}
			else if (expected.empty())
			{
				it = tracked.erase(it);
				continue;
			}
			else
			{
				result = false;
			}
			++it;
		}

		if (result && FindPlayer(mission->owner_client) && mission->owner_player->ship != nullptr &&
			mission->owner_player->ship->get_id() == jump->ship && !IsNullID(jump->gate))
		{
			unsigned int type;

			pub::SpaceObj::GetType(jump->gate, type);
			if (type & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE))
			{
				waiting = true;
				start = mission->script_time;
				elapsed = 0.0f;
				delay = 10.0f;
				result = false;
			}
		}
	}
	else if (event == CONTENT_MSG_NPC_CREATED)
	{
		if (!expected.empty() && (mission->owner_player->get_system_id() == system || any))
		{
			const NpcShip* created = *static_cast<NpcShip* const*>(data);

			for (std::list<CndNpcEntry>::iterator it = expected.begin(); it != expected.end(); ++it)
			{
				if (created->nickname == it->name.data)
				{
					expected.erase(it);
					break;
				}
			}

			if (expected.empty() || (expected.size() == 1 && !strcmp(expected.front().name, PLAYER_NICKNAME)))
			{
				expected.clear();
				waiting = true;
				start = mission->script_time;
				elapsed = 0.0f;
				delay = 2.0f;
			}
		}
	}
	else if (event == CONTROLLER_MSG_HEARTBEAT && waiting)
	{
		elapsed = mission->script_time - start;
		if (elapsed >= delay)
		{
			result = true;
		}
	}
	return result;
}

// As shipped, the pairs are written without a line end.
void Cnd_NPCSystemEnter::save(FILE* file)
{
	fprintf(file, "Cnd_NPCSystemEnter = ");
	for (const CndNpcEntry& npc : tracked)
	{
		fprintf(file, "%s,%u, ", static_cast<const char*>(npc.name), npc.system);
	}
}

// The tracked NPCs of the save game ("name, system" pairs); they are all
// expected to be created again.
void Cnd_NPCSystemEnter::load(INI_Reader& ini)
{
	unsigned int first = 0;

	same_system = true;
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_NPCSystemEnter"))
		{
			tracked.clear();

			for (int i = 0; !ini.is_value_empty(i) && i < 50; i += 2)
			{
				CndNpcEntry entry(ini.get_value_string(i));

				entry.system = ini.get_value_int(i + 1);
				tracked.push_back(entry);

				if (IsNullID(first))
				{
					first = ini.get_value_int(i + 1);
				}
				if (first != static_cast<unsigned int>(ini.get_value_int(i + 1)))
				{
					same_system = false;
				}
			}
			expected = tracked;
		}
	}
}

Cnd_NPCSystemExit::Cnd_NPCSystemExit(MissionBase* mission) : TriggerCondition(mission), system(0), any(false)
{
}

// "Cnd_NPCSystemExit = system, npc, npc ..." (ANY: every system)
void Cnd_NPCSystemExit::read(INI_Reader& ini)
{
	if (!_stricmp(ini.get_value_string(0), "ANY"))
	{
		any = true;
	}
	else
	{
		pub::GetSystemID(system, ini.get_value_string(0));
	}

	for (int i = 1; !ini.is_value_empty(i) && i < 50; i++)
	{
		npcs.push_back(CndNpcEntry(ini.get_value_string(i)));
	}
}

void Cnd_NPCSystemExit::activate()
{
	tracked = npcs;
}

// CONTENT_MSG_NPC_SYSTEM_EXIT (the ship, the system it went to): the tracked NPCs
// are all in the same system.
bool Cnd_NPCSystemExit::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	const ShipSystemMessage* exit = static_cast<const ShipSystemMessage*>(data);
	bool result = true;

	for (std::list<CndNpcEntry>::iterator it = tracked.begin(); it != tracked.end();)
	{
		const unsigned int ship = mission->find_ship_id(it->name);

		if (!IsNullID(ship))
		{
			for (std::list<CndNpcEntry>::iterator met = expected.begin(); met != expected.end(); ++met)
			{
				if (it->name == met->name.data)
				{
					expected.erase(met);
					break;
				}
			}

			if (ship == exit->ship)
			{
				if (!IsNullID(exit->system) && (exit->system == system || any))
				{
					it->system = exit->system;
				}
			}
			else if (it->system != exit->system)
			{
				result = false;
			}
			++it;
		}
		else if (expected.empty())
		{
			it = tracked.erase(it);
		}
		else
		{
			result = false;
			++it;
		}
	}
	return result;
}

// As shipped, the pairs are written without a line end.
void Cnd_NPCSystemExit::save(FILE* file)
{
	fprintf(file, "Cnd_NPCSystemExit = ");
	for (const CndNpcEntry& npc : tracked)
	{
		fprintf(file, "%s,%u, ", static_cast<const char*>(npc.name), npc.system);
	}
}

// The tracked NPCs of the save game ("name, system" pairs).
void Cnd_NPCSystemExit::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_NPCSystemExit"))
		{
			tracked.clear();

			for (int i = 0; i < 50; i += 2)
			{
				const char* name = ini.get_value_string(i);
				if (name == nullptr || *name == '\0')
				{
					break;
				}

				CndNpcEntry entry(name);

				entry.system = ini.get_value_int(i + 1);
				tracked.push_back(entry);
			}
			expected = tracked;
		}
	}
}

// "Cnd_EncLaunched = encounter"
void Cnd_EncLaunched::read(INI_Reader& ini)
{
	encounter.id = CreateID(ini.get_value_string(0));
}

// CONTENT_MSG_ENCOUNTER_LAUNCHED (the ids of the encounters launched).
bool Cnd_EncLaunched::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	for (unsigned int launched : *static_cast<const std::list<unsigned int>*>(data))
	{
		if (launched == encounter.id)
		{
			return true;
		}
	}
	return false;
}
