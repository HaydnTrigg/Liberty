#include <stdio.h>
#include <string.h>

#include <map>

#include <Common/BehaviorTypes.h>
#include <Common/ObjectType.h>
#include <Server/Space/SpaceMessages.h>

#include "MissionScript/MissionScript.h"

/*
 * Nags.cpp
 *
 * The nags of the story missions (MissionBase::nags): an NPC ship
 * that greets the player when he launches near it (Act_NagGreet,
 * MissionGreetNag), and the lines that tell the player he is too far from
 * where the mission wants him (Act_NagDistLeaving / Act_NagDistTowards,
 * MissionDistNag) - the fourth of those fails the mission. Act_NagOff ends a
 * nag, Act_NagClamp quiets them all.
 */

namespace
{
	// How long a nag waits for the player to come nearer, and by how much.
	const float NAG_TIME = 20.0f;
	const float NAG_APPROACH = 900.0f;

	// The nags a MissionDistNag has.
	const int NAG_COUNT = 4;


	// The [NPC] of a ship of the mission ('object': a [MsnShip], "none"), or
	// null.
	SpaceNpc* FindNagNpc(MissionBase* mission, const TString<48>& object)
	{
		if (!_stricmp(object, "none"))
		{
			return nullptr;
		}

		MissionShip* ship = mission->find_msn_ship(object);
		if (ship == nullptr)
		{
			return nullptr;
		}

		std::map<unsigned int, SpaceNpc>::iterator it = mission->npcs.find(ship->npc_nickname.id);
		if (it == mission->npcs.end())
		{
			return nullptr;
		}
		return &it->second;
	}

	// The object, the player, the system and the looks of a nag.
	void SetNagSpeaker(MissionBaseObject* nag, MissionBase* mission, const SpaceNpc* npc)
	{
		nag->client = mission->owner_client;
		nag->system = mission->owner_player->get_system()->get_id();
		nag->costume = npc != nullptr ? &npc->costume : nullptr;
		nag->voice = npc != nullptr ? npc->voice : 0;
		nag->name = npc != nullptr ? npc->individual_name : 1;
	}

	// Reads a NAG_IN_COMBAT / NAG_OUT_OF_COMBAT / NAG_ALWAYS value.
	void ReadNagCombat(INI_Reader& ini, unsigned int index, bool& in_combat, bool& out_of_combat)
	{
		if (ini.is_value_empty(index))
		{
			return;
		}

		const char* value = ini.get_value_string(index);
		if (!_stricmp(value, "NAG_IN_COMBAT"))
		{
			in_combat = true;
			out_of_combat = false;
		}
		else if (!_stricmp(value, "NAG_OUT_OF_COMBAT"))
		{
			in_combat = false;
			out_of_combat = true;
		}
		else if (!_stricmp(value, "NAG_ALWAYS"))
		{
			in_combat = true;
			out_of_combat = true;
		}
	}
}

// ---- MissionBaseObjects ---------------------------------------------------

// A player that changed systems takes his nags along. A nag that is done
// after the event leaves the map. Nothing while the nags are clamped.
void MissionBaseObjects::handle_message(int message, const void* data)
{
	if (message == CONTROLLER_MSG_SYSTEM_ENTER)
	{
		const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);
		for (std::map<unsigned int, MissionBaseObject*>::iterator it = objects.begin(); it != objects.end(); ++it)
		{
			if (it->second->client == enter->client)
			{
				it->second->system = enter->system;
			}
		}
	}

	if (quiet)
	{
		return;
	}

	std::map<unsigned int, MissionBaseObject*>::iterator it = objects.begin();
	while (it != objects.end())
	{
		MissionBaseObject* object = it->second;
		if (object->wants(message))
		{
			object->handle_event(message, data);
			if (object->done)
			{
				delete object;
				it = objects.erase(it);
				continue;
			}
		}
		++it;
	}
}

// An old nag of the id is deleted; the new one is deleted if it cannot go
// in.
void MissionBaseObjects::add(unsigned int id, MissionBaseObject* object)
{
	std::map<unsigned int, MissionBaseObject*>::iterator it = objects.find(id);
	if (it != objects.end())
	{
		delete it->second;
		objects.erase(it);
	}

	if (!objects.insert(std::map<unsigned int, MissionBaseObject*>::value_type(id, object)).second)
	{
		delete object;
	}
}

// ---- MissionBaseObject ----------------------------------------------------

// Nothing while the player's ship docks.
void MissionBaseObject::say(const char* line_name)
{
	MPlayer* player = FindPlayer(client);
	if (player == nullptr)
	{
		return;
	}

	unsigned int ship = player->get_ship_id();
	if (!IsNullID(ship) && pub::AI::get_behavior_id(ship) == BEHAVIOR_DOCK)
	{
		return;
	}

	if (IsNullID(object))
	{
		char nickname[64];
		sprintf(nickname, "%s_0%d-", line_name, 1);
		line = pub::GetNicknameId(nickname);
		pub::Player::SendNNMessage(client, line);
		return;
	}

	TString<64> variant;
	if (GetLineVariant(line_name, "-", voice, variant) != 0)
	{
		return;
	}
	line = pub::GetNicknameId(variant.data);

	MPlayer* receiver = FindPlayer(client);
	SystemInfo* info = GetSystemInfo(system);
	if (info == nullptr || receiver == nullptr || IsNullID(receiver->get_ship_id()))
	{
		return;
	}

	// The object says it when it is in the player's system; otherwise the
	// line comes from nowhere in the [NPC]'s voice.
	unsigned int object_system = 0;
	pub::SpaceObj::GetSystem(object, object_system);
	if (!IsNullID(object_system) && object_system == receiver->get_system_id())
	{
		info->send_comm(object, receiver->get_ship_id(), line, 0, 0, nullptr, 0.5f);
	}
	else
	{
		info->send_comm(0, receiver->get_ship_id(), line, voice, name, costume, 0.5f);
	}
}

// ---- MissionGreetNag ------------------------------------------------------

// The player's ship has launched: the ship greets it (a line of its own when
// it fights).
bool MissionGreetNag::handle_event(int event, const void* data)
{
	const ShipEventMessage* launch = static_cast<const ShipEventMessage*>(data);
	SystemInfo* info = GetSystemInfo(system);
	MPlayer* player = FindPlayer(client);

	if (!IsNullID(object) && info != nullptr && player != nullptr && player->get_ship_id() == launch->ship &&
		!IsNullID(player->get_ship_id()))
	{
		NpcShip* npc = info->find_npc_ship(object);
		if (npc != nullptr)
		{
			if (npc->is_in_combat())
			{
				say("nag_greet_combat");
			}
			else
			{
				say("nag_greet_normal");
			}
		}
	}
	return true;
}

// ---- MissionDistNag -------------------------------------------------------

MissionDistNag::MissionDistNag() : mission(nullptr), target(0), distance(2000.0f), failure(1),
	position(0.0f, 0.0f, 0.0f), last(0.0f, 0.0f, 0.0f), has_position(false), in_combat(false), out_of_combat(true),
	at_position(false), timer(0), timing(false), count(NAG_COUNT)
{
	events.push_back(CONTROLLER_MSG_HEARTBEAT);
	events.push_back(CONTROLLER_MSG_COMM_COMPLETE);
	events.push_back(CONTROLLER_MSG_TIMER_EXPIRED);
	events.push_back(CONTROLLER_MSG_TRADELANE_ENTER);
	events.push_back(CONTROLLER_MSG_JUMP_OUT);
	events.push_back(CONTROLLER_MSG_DOCKED);
}

// The position's lines while the object does not fly with the player (no
// object, no ship, or not in the player's formation). The Neural Net's nags
// count here; the object's when their comm is complete.
void MissionDistNag::say(const char* line_name)
{
	MPlayer* player = FindPlayer(client);
	NpcShip* npc = !IsNullID(object) ? mission->find_ship(object) : nullptr;
	PlayerShip* ship = player != nullptr ? player->ship : nullptr;

	if (npc == nullptr || ship == nullptr || npc->leader != ship->leader || npc->leader == -1)
	{
		if (!has_position)
		{
			MissionBaseObject::say(line_name);
		}
		else if (!at_position)
		{
			MissionBaseObject::say("nag_pos");
		}
		else
		{
			MissionBaseObject::say("nag_leaving_mission_area");
		}
	}

	if (IsNullID(object))
	{
		count_nag();
	}
}

bool MissionDistNag::count_nag()
{
	if (--count == 0)
	{
		mission->set_result(0, failure);
		return false;
	}
	return true;
}

// The heartbeat follows the target; when the player is farther away than
// 'distance', the timer starts. When it expires and the player has neither
// come nearer by 'approach' nor near enough, the target (or the Neural Net)
// nags and the timer starts again; otherwise the nags start over. A comm of
// the nag that is complete counts (false: the mission failed). The player
// docking with the target, going through it or into its lane ends the nag.
bool MissionDistNag::handle_event(int event, const void* data)
{
	SystemInfo* info = GetSystemInfo(system);
	if (info == nullptr)
	{
		return true;
	}

	MPlayer* player = FindPlayer(client);
	if (player == nullptr || IsNullID(player->get_ship_id()))
	{
		return true;
	}

	switch (event)
	{
	case CONTROLLER_MSG_HEARTBEAT:
		if (!IsNullID(target))
		{
			Matrix orientation;
			pub::SpaceObj::GetLocation(target, position, orientation);
		}

		if (!timing && (position - player->get_position()).magnitude_squared() > distance * distance)
		{
			last = player->get_position();
			timing = true;
			approach = NAG_APPROACH;
			timer = NextTimerId();
			pub::SetTimer(mission->id, pub::Controller::TimerExpired(timer), NAG_TIME);
		}
		break;

	case CONTROLLER_MSG_COMM_COMPLETE:
	{
		const CommCompleteMessage* comm = static_cast<const CommCompleteMessage*>(data);
		if ((object == comm->arg1 || IsNullID(comm->arg1)) && line == comm->arg3 && comm->result == 0)
		{
			if (!count_nag())
			{
				return false;
			}
		}
		break;
	}

	case CONTROLLER_MSG_TIMER_EXPIRED:
	{
		const pub::Controller::TimerExpired* expired = static_cast<const pub::Controller::TimerExpired*>(data);
		if (!timing || expired->id != timer)
		{
			break;
		}

		float moved = (last - position).magnitude();
		float current = (player->get_position() - position).magnitude();
		if (moved - current >= approach || current <= distance)
		{
			timer = 0;
			timing = false;
			count = NAG_COUNT;
			break;
		}

		last = player->get_position();

		if (!IsNullID(target))
		{
			unsigned int type;
			if (pub::SpaceObj::GetType(target, type) == 0)
			{
				if (type & OBJ_SHIPS)
				{
					NpcShip* npc = info->find_npc_ship(target);
					if (npc != nullptr)
					{
						if (npc->is_in_combat() && in_combat)
						{
							say("nag_dst_ship");
						}
						else if (!npc->is_in_combat() && out_of_combat)
						{
							say("nag_pos");
						}
						else
						{
							timing = false;
						}
					}
				}
				else if ((type & OBJ_STATION) || (type & OBJ_DOCKING_RING))
				{
					say("nag_dst_base");
				}
				else if (type & OBJ_JUMP_HOLE)
				{
					say("nag_dst_hole");
				}
				else if (type & OBJ_GATES)
				{
					say("nag_dst_gate");
				}
				else if (type & OBJ_TRADELANE_RING)
				{
					say("nag_dst_tl");
				}
			}
		}
		else
		{
			say("nag_pos");
		}

		if (timing)
		{
			last = player->get_position();
			approach = NAG_APPROACH;
			timer = NextTimerId();
			pub::SetTimer(mission->id, pub::Controller::TimerExpired(timer), NAG_TIME);
		}
		break;
	}

	case CONTROLLER_MSG_JUMP_OUT:
	{
		const JumpOutMessage* jump = static_cast<const JumpOutMessage*>(data);
		unsigned int type;
		if (pub::SpaceObj::GetType(target, type) == 0 && (type & OBJ_GATES) && target == jump->gate &&
			player->get_ship_id() == jump->ship)
		{
			done = true;
		}
		break;
	}

	case CONTROLLER_MSG_TRADELANE_ENTER:
	{
		const TradelaneMessage* lane = static_cast<const TradelaneMessage*>(data);
		if (target == lane->ring1 && player->get_ship_id() == lane->ship)
		{
			done = true;
		}
		break;
	}

	case CONTROLLER_MSG_DOCKED:
	{
		const DockedMessage* dock = static_cast<const DockedMessage*>(data);
		unsigned int type;
		if (dock->ship == player->get_ship_id() && !IsNullID(dock->ship) && pub::SpaceObj::GetType(target, type) == 0)
		{
			unsigned int docking_target = 0;
			pub::SpaceObj::GetDockingTarget(target, docking_target);
			if (((type & OBJ_STATION) && !IsNullID(dock->target) && docking_target == dock->target) ||
				((type & OBJ_DOCKING_RING) && target == dock->host))
			{
				done = true;
			}
		}
		break;
	}
	}
	return true;
}

// ---- The nag actions ------------------------------------------------------

Act_NagClamp::Act_NagClamp(MissionBase* mission) : TriggerAction(mission), clamp(false), unknown0D(true),
	unknown0E(true)
{
}

void Act_NagClamp::read(INI_Reader& ini)
{
	clamp = ini.get_value_bool(0);
}

// Quiets the mission's NPC ships (or no longer) and its nags.
bool Act_NagClamp::execute()
{
	for (std::map<unsigned int, NpcShip*>::iterator it = mission->npc_ships.begin(); it != mission->npc_ships.end(); ++it)
	{
		it->second->set_quiet(clamp);
	}
	mission->nags.quiet = clamp;
	return true;
}

Act_NagDistLeaving::Act_NagDistLeaving(MissionBase* mission) : TriggerAction(mission), position(0.0f, 0.0f, 0.0f),
	has_position(false), distance(NAG_DISTANCE), failure(1), in_combat(false), out_of_combat(true)
{
}

// "Act_NagDistLeaving = nag, ship ("none"), object [, failure [, distance
// (-1: the default) [, kind]]]", or with the object "position": "..., x, y,
// z [, failure ...]".
void Act_NagDistLeaving::read(INI_Reader& ini)
{
	nag.id = CreateID(ini.get_value_string(0));
	object = ini.get_value_string(1);
	target = ini.get_value_string(2);

	unsigned int index = 3;
	if (!_stricmp(target, "position"))
	{
		position = Vector(ini.get_value_float(3), ini.get_value_float(4), ini.get_value_float(5));
		has_position = true;
		index = 6;
	}

	if (!ini.is_value_empty(index))
	{
		failure = ini.get_value_int(index);
	}

	if (!ini.is_value_empty(index + 1))
	{
		distance = ini.get_value_float(index + 1);
		if (distance == -1.0f)
		{
			distance = NAG_DISTANCE;
		}
	}

	ReadNagCombat(ini, index + 2, in_combat, out_of_combat);
}

// A nag of the player while he is away from the object (or the position).
bool Act_NagDistLeaving::execute()
{
	if (FindPlayer(mission->owner_client) == nullptr)
	{
		return true;
	}

	// The [NPC] of the ship. (The shipped code did not test that the ship's
	// [NPC] is there and read the end of the map then.)
	SpaceNpc* npc = FindNagNpc(mission, object);

	MissionDistNag* nag_object = new MissionDistNag;
	nag_object->object = _stricmp(object, "none") ? mission->find_object_id(object) : 0;
	SetNagSpeaker(nag_object, mission, npc);
	nag_object->mission = mission;

	if (target.len == 0 || !_stricmp(target, "position"))
	{
		nag_object->object = 0;
		nag_object->at_position = true;
		nag_object->target = 0;
	}
	else
	{
		nag_object->target = mission->find_object_id(target);
	}

	nag_object->distance = distance;
	nag_object->failure = failure;
	nag_object->in_combat = in_combat;
	nag_object->out_of_combat = out_of_combat;
	nag_object->has_position = has_position;
	if (has_position)
	{
		nag_object->position = position;
	}

	mission->nags.add(nag.id, nag_object);
	return true;
}

Act_NagDistTowards::Act_NagDistTowards(MissionBase* mission) : TriggerAction(mission), distance(NAG_DISTANCE),
	failure(1), position(0.0f, 0.0f, 0.0f), in_combat(false), out_of_combat(true)
{
}

// "Act_NagDistTowards = OBJ, nag, ship ("none"), object [, failure [,
// distance (-1: the default) [, kind]]]" or "POS, nag, ship, x, y, z [,
// failure [, distance [, kind]]]".
void Act_NagDistTowards::read(INI_Reader& ini)
{
	bool to_object = !_stricmp(ini.get_value_string(0), "OBJ");

	nag.id = CreateID(ini.get_value_string(1));
	object = ini.get_value_string(2);

	if (to_object)
	{
		target = ini.get_value_string(3);

		if (!ini.is_value_empty(4))
		{
			failure = ini.get_value_int(4);
		}

		if (!ini.is_value_empty(5))
		{
			distance = ini.get_value_float(5);
			if (distance == -1.0f)
			{
				distance = NAG_DISTANCE;
			}
		}

		ReadNagCombat(ini, 6, in_combat, out_of_combat);
	}
	else
	{
		position = Vector(ini.get_value_float(3), ini.get_value_float(4), ini.get_value_float(5));

		if (!ini.is_value_empty(6))
		{
			failure = ini.get_value_int(6);
		}

		if (!ini.is_value_empty(7))
		{
			distance = ini.get_value_float(7);
			if (distance == -1.0f)
			{
				distance = NAG_DISTANCE;
			}
		}

		ReadNagCombat(ini, 8, in_combat, out_of_combat);
	}
}

// A nag of the player until he is near the object (or the position).
bool Act_NagDistTowards::execute()
{
	if (FindPlayer(mission->owner_client) == nullptr)
	{
		return true;
	}

	SpaceNpc* npc = FindNagNpc(mission, object);

	MissionDistNag* nag_object = new MissionDistNag;
	nag_object->object = _stricmp(object, "none") ? mission->find_object_id(object) : 0;
	SetNagSpeaker(nag_object, mission, npc);
	nag_object->mission = mission;
	nag_object->in_combat = in_combat;
	nag_object->out_of_combat = out_of_combat;
	nag_object->has_position = true;

	if (target.len != 0)
	{
		Matrix orientation;
		nag_object->target = mission->find_object_id(target);
		pub::SpaceObj::GetLocation(nag_object->target, nag_object->position, orientation);
	}
	else
	{
		nag_object->position = position;
		nag_object->target = 0;
	}

	nag_object->distance = distance;
	nag_object->failure = failure;
	mission->nags.add(nag.id, nag_object);
	return true;
}

Act_NagGreet::Act_NagGreet(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_NagGreet::read(INI_Reader& ini)
{
	nag.id = CreateID(ini.get_value_string(0));
	object = ini.get_value_string(1);
}

// The greeting of the ship; a second one of the nag id is dropped.
bool Act_NagGreet::execute()
{
	if (FindPlayer(mission->owner_client) == nullptr)
	{
		return true;
	}

	// (The shipped code did not test that the ship's [NPC] is there.)
	SpaceNpc* npc = FindNagNpc(mission, object);

	MissionGreetNag* greet = new MissionGreetNag;
	greet->object = mission->find_object_id(object);
	SetNagSpeaker(greet, mission, npc);

	if (!mission->nags.objects.insert(std::map<unsigned int, MissionBaseObject*>::value_type(nag.id, greet)).second)
	{
		delete greet;
	}
	return true;
}

Act_NagOff::Act_NagOff(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_NagOff::read(INI_Reader& ini)
{
	nag.id = CreateID(ini.get_value_string(0));
}

bool Act_NagOff::execute()
{
	std::map<unsigned int, MissionBaseObject*>::iterator it = mission->nags.objects.find(nag.id);
	if (it != mission->nags.objects.end())
	{
		delete it->second;
		mission->nags.objects.erase(it);
	}
	return true;
}
