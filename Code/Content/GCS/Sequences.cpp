#include <Common/ObjectType.h>

#include "GCS/GcsInternal.h"

/*
 * Sequences.cpp
 *
 * The sequences of lines (GcsSequence) and those the manager builds for the
 * docks, the hails, the scans and the fidget talk. (The combat sequence is
 * in CombatSequence.cpp.)
 */

namespace
{
	// How long (game seconds) a hailed NPC ship blows off the player who
	// hailed it last.
	const double HAIL_REPEAT_TIME = 15.0;

	// A wing asked for its status: the leader asks, every other ship of the
	// wing answers.
	void AddStatusLines(GcsSequence& sequence, SystemInfo*& system, NpcShip* npc, const std::vector<NpcDirectives*>& wing)
	{
		if (!AddSequenceLine(sequence, system, new GcsAskStatus(system, npc->get_id(), 0)))
		{
			return;
		}

		for (std::vector<NpcDirectives*>::const_iterator it = wing.begin() + 1; it != wing.end(); ++it)
		{
			if (!AddSequenceLine(sequence, system, new GcsSayStatus(system, (*it)->get_id(), npc->get_id())))
			{
				return;
			}
		}
	}
}

// ---- GcsSequence --------------------------------------------------------

GcsSequence::~GcsSequence()
{
	for (GcsLine* line : lines)
	{
		delete line;
	}
}

void GcsSequence::start()
{
	if (!lines.empty())
	{
		lines.front()->send();
	}
}

// Drops the line the comm was and sends the next one; the sequence is done
// when there is none or it cannot be sent. False if the comm was none of its
// lines.
bool GcsSequence::comm_done(const CommCompleteMessage& comm)
{
	for (std::vector<GcsLine*>::iterator it = lines.begin(); it != lines.end(); ++it)
	{
		if ((*it)->is_done(comm))
		{
			delete *it;
			it = lines.erase(it);

			if (it != lines.end() && (*it)->can_send())
			{
				(*it)->send();
			}
			else
			{
				done = true;
			}
			return true;
		}
	}
	return false;
}

bool AddSequenceLine(GcsSequence& sequence, SystemInfo*& system, GcsLine* line)
{
	if (!line->can_send())
	{
		delete line;
		system = nullptr;
		return false;
	}

	sequence.lines.push_back(line);
	return true;
}

// ---- The dock hail ------------------------------------------------------

// The patrol hails the ship; an NPC of the random population answers: a
// friendly one with its id and its route (a trader its home and its cargo,
// or else its destination; a patrol its home, its destination and its
// waypoints; a wanderer its home and destination), a hostile one angrily.
GcsDockHailSequence::GcsDockHailSequence(const GcsCommEvent* event)
	: system(event->system), sender(event->sender), receiver(event->receiver)
{
	lines.reserve(4);

	int rep;
	pub::SpaceObj::GetRep(receiver, rep);

	ObjDistance* station = system->find_object(sender);
	if (station == nullptr)
	{
		system = nullptr;
		return;
	}

	RepInstance* instance = station->rep;
	if (instance == nullptr)
	{
		return;
	}

	float attitude;
	pub::Reputation::GetAttitude(instance->get_rep(), rep, attitude);

	if (!AddSequenceLine(*this, system, new GcsDockHail(system, sender, receiver, attitude)))
	{
		return;
	}

	NpcShip* npc = system->find_npc_ship(receiver);
	if (npc == nullptr || !npc->is_space_pop())
	{
		return;
	}

	if (!(attitude > REP_HOSTILE))
	{
		AddSequenceLine(*this, system, new GcsDockHailAngry(system, receiver, sender));
		return;
	}

	if (!AddSequenceLine(*this, system, new GcsDockHailAnswer(system, receiver, sender)) ||
		!AddSequenceLine(*this, system, new GcsDockHailReceived(system, sender, receiver)))
	{
		return;
	}

	switch (npc->get_behavior_type())
	{
	case MB_TRADE:
		if (AddSequenceLine(*this, system, new GcsTradeHome(system, receiver, sender)))
		{
			GcsLine* cargo = new GcsTradeCargo(system, receiver, sender);
			if (cargo->can_send())
			{
				lines.push_back(cargo);
			}
			else
			{
				delete cargo;
				AddSequenceLine(*this, system, new GcsGoingTo(system, receiver, sender));
			}
		}
		break;

	case MB_PATROL_PATH:
		if (AddSequenceLine(*this, system, new GcsPatrolHome(system, receiver, sender)) &&
			AddSequenceLine(*this, system, new GcsGoingTo(system, receiver, sender)))
		{
			AddSequenceLine(*this, system, new GcsPatrolWaypoints(system, receiver, sender));
		}
		break;

	case MB_WANDER:
		if (AddSequenceLine(*this, system, new GcsPatrolHome(system, receiver, sender)))
		{
			AddSequenceLine(*this, system, new GcsGoingTo(system, receiver, sender));
		}
		break;
	}
}

// The patrol and the ship it hails are still there.
bool GcsDockHailSequence::is_valid()
{
	return system != nullptr && system->find_ship(receiver) != nullptr && system->find_object(sender) != nullptr;
}

// ---- A player's hail ----------------------------------------------------

// The leader of the NPC's group answers, if it is no enemy of the player and
// belongs to the random population.
GcsPlayerHailSequence::GcsPlayerHailSequence(const GcsPlayerHailEvent* event)
	: system(event->system), player(event->player), npc(event->npc)
{
	lines.reserve(2);

	// The NPC itself answers when its leader is a player's ship (or none).
	NpcShip* speaker = npc;
	if (npc->leader != -1)
	{
		NpcDirectives* leader = FindGroupLeader(npc->leader);
		if (leader != nullptr && FindPlayerByShip(leader->get_id()) == nullptr)
		{
			speaker = static_cast<NpcShip*>(leader);
		}
	}

	float attitude;
	pub::Reputation::GetAttitude(speaker->rep->get_rep(), player->get_rep(), attitude);
	if (!(attitude >= REP_HOSTILE) || !speaker->is_space_pop())
	{
		return;
	}

	const unsigned int ship = player->get_ship()->get_id();
	if (speaker->is_in_combat())
	{
		AddSequenceLine(*this, system, new GcsHailCombatBlowoff(system, speaker->get_id(), ship));
		return;
	}

	if (player == speaker->get_hailed_by() &&
		GetTimeDifference(speaker->get_hail_time(), GetGameTime()) < HAIL_REPEAT_TIME)
	{
		speaker->set_hailed_by(player);
		AddSequenceLine(*this, system, new GcsHailBlowoff(system, speaker->get_id(), ship));
		return;
	}

	speaker->set_hailed_by(player);
	if (!AddSequenceLine(*this, system, new GcsThisIs(system, speaker->get_id(), player->get_ship_id())))
	{
		return;
	}

	switch (speaker->get_behavior_type())
	{
	case MB_TRADE:
		if (AddSequenceLine(*this, system, new GcsTradeHome(system, speaker->get_id(), ship)))
		{
			GcsLine* cargo = new GcsTradeCargo(system, speaker->get_id(), ship);
			if (cargo->can_send())
			{
				lines.push_back(cargo);
			}
			else
			{
				delete cargo;
				AddSequenceLine(*this, system, new GcsGoingTo(system, speaker->get_id(), ship));
			}
		}
		break;

	case MB_PATROL_PATH:
		if (AddSequenceLine(*this, system, new GcsPatrolHome(system, speaker->get_id(), ship)) &&
			AddSequenceLine(*this, system, new GcsGoingTo(system, speaker->get_id(), ship)))
		{
			AddSequenceLine(*this, system, new GcsPatrolWaypoints(system, speaker->get_id(), ship));
		}
		break;

	case MB_WANDER:
		AddSequenceLine(*this, system, new GcsPatrolHome(system, speaker->get_id(), ship));
		break;
	}
}

// ---- Scans --------------------------------------------------------------

// Kind 17 the announcement, 18 nothing found, 19 the order to drop the cargo,
// 20 the cargo dropped (an NPC complies first), 21 a refusal (NPCs only), 22
// the scanner is angry, 24 the loot was destroyed.
GcsScanSequence::GcsScanSequence(const GcsScanEvent* event)
	: system(event->system), scanner(event->receiver), target(event->target)
{
	lines.reserve(2);

	GcsLine* line = nullptr;
	switch (event->get_type())
	{
	case 17:
		line = new GcsScanAnnounce(system, scanner, target);
		break;

	case 18:
		line = new GcsScanNothingFound(system, scanner, target);
		break;

	case 19:
		line = new GcsScanOrderDrop(system, scanner, target);
		break;

	case 20:
		if (FindPlayerByShip(target) != nullptr)
		{
			line = new GcsScanHappy(system, scanner, target);
		}
		else
		{
			line = new GcsScanComply(system, target, scanner);
			if (line->can_send())
			{
				lines.push_back(line);
				line = new GcsScanHappy(system, scanner, target);
			}
		}
		break;

	case 21:
		if (FindPlayerByShip(target) == nullptr)
		{
			line = new GcsScanRefuse(system, target, scanner);
		}
		break;

	case 22:
		line = new GcsScanAngry(system, scanner, target);
		break;

	case 24:
		line = new GcsScanLootDestroyed(system, scanner, event->loot);
		break;
	}

	// Kind 23, and kind 21 for a player's ship, leave no line (the manager
	// drops the sequence).
	if (line != nullptr)
	{
		AddSequenceLine(*this, system, line);
	}
}

// ---- Docking ------------------------------------------------------------

GcsDockSequence::GcsDockSequence(const GcsDockEvent* event)
	: system(event->system), station(event->sender), ship(event->receiver), number(event->number),
	dock_type(event->dock_type), response(event->response), cleared(event->cleared)
{
	lines.reserve(2);

	unsigned int type = 0;
	pub::SpaceObj::GetType(station, type);
	switch (type)
	{
	case OBJ_TRADELANE_RING:
		{
			NpcShip* npc = system->find_npc_ship(ship);
			if (npc != nullptr && npc->is_space_pop() && InGroup(npc) && IsFormationLeader(npc))
			{
				AddSequenceLine(*this, system, new GcsTradeLaneStart(system, ship, 0));
			}
		}
		break;

	case OBJ_AIRLOCK_GATE:
		break;

	case OBJ_JUMP_GATE:
	case OBJ_JUMP_HOLE:
		{
			NpcShip* npc = system->find_npc_ship(ship);
			if (npc == nullptr || !npc->is_space_pop() || !InGroup(npc) || !IsFormationLeader(npc))
			{
				break;
			}

			unsigned int destination, gate;
			pub::SpaceObj::GetJumpTarget(station, destination, gate);
			if (response != 4)
			{
				AddSequenceLine(*this, system, new GcsJumpGateDelayed(system, ship, 0, destination));
			}
			else if (!cleared || AddSequenceLine(*this, system, new GcsJumpGateReady(system, ship, 0)))
			{
				AddSequenceLine(*this, system, new GcsJumpGateOpen(system, ship, 0, destination));
			}
		}
		break;

	default:
		{
			// A station: a ship that is cleared is told so; otherwise an NPC
			// of the random population asks (the speaker of a group says
			// first that it leaves the trade lane) and the station answers.
			NpcShip* npc = system->find_npc_ship(ship);
			if (cleared)
			{
				AddSequenceLine(*this, system, new GcsDockCleared(system, station, ship, dock_type));
				return;
			}

			if (npc != nullptr && npc->is_space_pop())
			{
				if (InGroup(npc) && IsFormationLeader(npc) &&
					!AddSequenceLine(*this, system, new GcsTradeLaneStop(system, ship, 0)))
				{
					return;
				}
				if (!AddSequenceLine(*this, system, new GcsDockRequest(system, ship, station, dock_type)))
				{
					return;
				}
			}

			switch (response)
			{
			case 4:
				AddSequenceLine(*this, system, new GcsDockGranted(system, station, ship, dock_type, number));
				break;

			case 3:
				AddSequenceLine(*this, system, new GcsDockStandby(system, station, ship));
				break;

			case 2:
				AddSequenceLine(*this, system, new GcsDockDenied(system, station, ship, dock_type));
				break;

			case 0:
				AddSequenceLine(*this, system, new GcsDockHostile(system, station, ship));
				break;
			}
		}
		break;
	}
}

// The station and the ship are still there.
bool GcsDockSequence::is_valid()
{
	return system != nullptr && system->find_ship(ship) != nullptr && system->find_object(station) != nullptr;
}

// ---- Fidget talk --------------------------------------------------------

// Topic 0: small talk (a trader about the good it carries, by chance), 1:
// the leader asks its wing for its status (a patrol by chance asks one
// wingman for the waypoints instead; alone: small talk), 2: a rumour.
GcsTalkSequence::GcsTalkSequence(const GcsChatterEvent* event) : system(event->system), npc(event->npc), topic(event->variant)
{
	lines.reserve(1);

	const int type = npc->get_behavior_type();
	if (type == MB_TRADE)
	{
		switch (topic)
		{
		case 0:
			{
				const unsigned int good = static_cast<TradeBehavior*>(npc->get_behavior())->get_good();
				if (good != 0 && RandomIndex(2) == 0)
				{
					AddSequenceLine(*this, system, new GcsTalkCargo(system, npc->get_id(), 0, good));
				}
				else
				{
					AddSequenceLine(*this, system, new GcsTradeSimple(system, npc->get_id(), 0));
				}
			}
			break;

		case 1:
			{
				std::vector<NpcDirectives*> wing;
				CollectWing(wing, npc->leader);
				if (wing.size() > 1)
				{
					AddStatusLines(*this, system, npc, wing);
				}
				else
				{
					AddSequenceLine(*this, system, new GcsTradeSimple(system, npc->get_id(), 0));
				}
			}
			break;

		case 2:
			AddSequenceLine(*this, system, new GcsTradeRumor(system, npc->get_id(), 0));
			break;
		}
	}
	else if (type == MB_PATROL_PATH || type == MB_WANDER)
	{
		switch (topic)
		{
		case 0:
			AddSequenceLine(*this, system, new GcsFidgetPatrol(system, npc->get_id(), 0));
			break;

		case 1:
			{
				std::vector<NpcDirectives*> wing;
				CollectWing(wing, npc->leader);
				if (wing.size() <= 1)
				{
					AddSequenceLine(*this, system, new GcsFidgetPatrol(system, npc->get_id(), 0));
				}
				else if (type == MB_WANDER || RandomIndex(2) != 0)
				{
					AddStatusLines(*this, system, npc, wing);
				}
				else if (AddSequenceLine(*this, system, new GcsWaypointQuery(system, wing[1]->get_id(), npc->get_id())))
				{
					AddSequenceLine(*this, system, new GcsWaypointAnswer(system, npc->get_id(), wing[1]->get_id()));
				}
			}
			break;

		case 2:
			AddSequenceLine(*this, system, new GcsPatrolRumor(system, npc->get_id(), 0));
			break;
		}
	}
}

// ---- Launch -------------------------------------------------------------

GcsLaunchSequence::GcsLaunchSequence(const GcsLaunchEvent* event)
	: system(event->system), station(event->sender), ship(event->receiver), number(event->number),
	dock_type(event->dock_type)
{
	lines.reserve(2);

	if (AddSequenceLine(*this, system, new GcsDockLaunch(system, station, ship, dock_type)) &&
		FindPlayerByShip(ship) == nullptr)
	{
		AddSequenceLine(*this, system, new GcsAcknowledge(system, ship, station));
	}
}
