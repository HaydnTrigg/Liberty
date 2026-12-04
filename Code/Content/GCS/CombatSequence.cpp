#include <Common/ObjectType.h>

#include "GCS/GcsInternal.h"

/*
 * CombatSequence.cpp
 *
 * The lines of a fight (event kinds 6 - 16). In a group only its leader's
 * talker speaks for the group (IsTalker), the wingmen of the random
 * population acknowledge its orders by chance; a follower speaks only when
 * its leader is no talker. Stations announce the fight and its end.
 */

namespace
{
	// The first ship of the leader's group after the leader that is no
	// player's; null if there is none.
	NpcDirectives* FindFreeWingman(NpcShip* npc)
	{
		std::vector<NpcDirectives*> group;
		CollectFollowers(group, npc->get_leader_id());

		for (std::vector<NpcDirectives*>::iterator it = group.begin() + 1; it != group.end(); ++it)
		{
			if (FindPlayerByShip((*it)->get_id()) == nullptr)
			{
				return *it;
			}
		}
		return nullptr;
	}

	// Every wingman of the leader's group that is no player's acknowledges.
	void AddAcknowledgements(GcsSequence& sequence, SystemInfo*& system, NpcShip* npc)
	{
		std::vector<NpcDirectives*> group;
		CollectFollowers(group, npc->get_leader_id());

		for (std::vector<NpcDirectives*>::iterator it = group.begin() + 1; it != group.end(); ++it)
		{
			if (FindPlayerByShip((*it)->get_id()) == nullptr &&
				!AddSequenceLine(sequence, system, new GcsAcknowledge(system, (*it)->get_id(), npc->get_id())))
			{
				return;
			}
		}
	}

	// A group's talker spots the enemy: by chance it asks a free wingman
	// whether to engage, otherwise (or without one) it announces the enemy.
	bool AddEnemySighted(GcsSequence& sequence, SystemInfo*& system, NpcShip* npc)
	{
		if (RandomIndex(2) != 0)
		{
			NpcDirectives* wingman = FindFreeWingman(npc);
			if (wingman != nullptr)
			{
				return AddSequenceLine(sequence, system, new GcsCombatAskEngage(system, wingman->get_id(), 0));
			}
		}
		return AddSequenceLine(sequence, system, new GcsCombatEnemySighted(system, npc->get_id(), 0));
	}
}

GcsCombatSequence::GcsCombatSequence(const GcsCombatEvent* event) : system(event->system)
{
	switch (event->get_type())
	{
	// Damage: a ship that hits another says so, or the one hit does; a
	// solar's victim complains.
	case 6:
		{
			unsigned int target_type, ship_type;
			if (pub::SpaceObj::GetType(event->receiver, target_type) != 0)
			{
				target_type = 0;
			}
			if (pub::SpaceObj::GetType(event->sender, ship_type) != 0)
			{
				ship_type = 0;
			}

			if (!(target_type & OBJ_SHIPS))
			{
				return;
			}

			if (ship_type & OBJ_SHIPS)
			{
				if (RandomIndex(2) != 0)
				{
					AddSequenceLine(*this, system, new GcsCombatInflictingDamage(system, event->sender, 0, event->health));
				}
				else
				{
					AddSequenceLine(*this, system, new GcsCombatTakingDamage(system, event->receiver, 0, event->health));
				}
			}
			else if (ship_type & OBJ_SOLARS)
			{
				AddSequenceLine(*this, system, new GcsCombatTakingDamage(system, event->receiver, 0, event->health));
			}
		}
		break;

	// A kill: the killer brags, or the victim screams (or its leader feels
	// sympathy).
	case 7:
		{
			NpcDirectives* killer = system->find_ship(event->sender);
			NpcDirectives* victim = system->find_ship(event->receiver);

			int choice = -1;
			if (victim != nullptr)
			{
				choice = killer != nullptr ? RandomIndex(2) : 0;
			}
			else if (killer != nullptr)
			{
				choice = 1;
			}

			if (choice == 1)
			{
				AddSequenceLine(*this, system, new GcsCombatBrag(system, event->sender, 0));
			}
			else if (choice == 0)
			{
				GcsLine* line;
				if (RandomIndex(2) != 0)
				{
					line = new GcsCombatScream(system, event->receiver, 0);
				}
				else
				{
					NpcDirectives* leader = victim->get_leader();
					if (leader->get_id() != event->receiver)
					{
						line = new GcsCombatDeathSympathy(system, leader->get_id(), event->receiver);
					}
					else
					{
						line = new GcsCombatScream(system, event->receiver, 0);
					}
				}
				AddSequenceLine(*this, system, line);
			}
			else
			{
				system = nullptr;
			}
		}
		break;

	// Insights.
	case 8:
		{
			NpcShip* ship = system->find_npc_ship(event->sender);
			NpcShip* other = system->find_npc_ship(event->receiver);

			GcsLine* line;
			if (ship == nullptr)
			{
				line = new GcsCombatInsights(system, event->receiver, 0);
			}
			else if (other == nullptr || RandomIndex(2) != 0)
			{
				line = new GcsCombatHasInsights(system, event->sender, 0);
			}
			else
			{
				line = new GcsCombatInsights(system, event->receiver, 0);
			}
			AddSequenceLine(*this, system, line);
		}
		break;

	// Engage: a group's talker spots the enemy and orders the attack, the
	// wingmen acknowledge by chance; any other ship of a group announces its
	// target; a station mans its turrets.
	case 9:
		{
			NpcShip* npc = system->find_npc_ship(event->sender);
			if (npc == nullptr)
			{
				if (GetDestinationLine(event->sender).len != 0)
				{
					AddSequenceLine(*this, system, new GcsStationEngage(system, event->sender, 0));
				}
				else
				{
					system = nullptr;
				}
				return;
			}

			if (!InGroup(npc))
			{
				return;
			}

			if (IsFollower(npc))
			{
				if (!IsTalker(npc->get_leader()))
				{
					AddSequenceLine(*this, system, new GcsCombatEngaging(system, npc->get_id(), event->receiver));
				}
				return;
			}

			if (!IsTalker(npc))
			{
				AddSequenceLine(*this, system, new GcsCombatEngaging(system, npc->get_id(), event->receiver));
				return;
			}

			if (AddEnemySighted(*this, system, npc) &&
				AddSequenceLine(*this, system, new GcsCombatEngage(system, npc->get_id(), 0)) && RandomIndex(2) != 0)
			{
				AddAcknowledgements(*this, system, npc);
			}
		}
		break;

	// No engagement: the group's talker announces the enemy and orders not to
	// engage, the wingmen acknowledge by chance; any other ship of a group
	// says why it does not engage.
	case 11:
		{
			NpcShip* npc = system->find_npc_ship(event->sender);
			if (npc == nullptr || !InGroup(npc))
			{
				return;
			}

			if (IsFollower(npc) ? IsTalker(npc->get_leader()) : false)
			{
				return;
			}

			if (!IsFollower(npc) && IsTalker(npc))
			{
				if (AddEnemySighted(*this, system, npc) &&
					AddSequenceLine(*this, system, new GcsCombatNoEngage(system, npc->get_id(), 0, event->detail)) &&
					RandomIndex(2) != 0)
				{
					AddAcknowledgements(*this, system, npc);
				}
				return;
			}

			if (AddSequenceLine(*this, system, new GcsCombatEnemySighted(system, npc->get_id(), 0)))
			{
				AddSequenceLine(*this, system, new GcsCombatNoEngaging(system, npc->get_id(), 0, event->detail));
			}
		}
		break;

	// All clear: the talker of a group of the random population orders to
	// disengage and to resume the trade or the patrol, the wingmen
	// acknowledge by chance; a follower rejoins the formation (message type
	// 3) or announces the all clear; a station announces it.
	case 10:
		{
			NpcShip* npc = system->find_npc_ship(event->sender);
			if (npc == nullptr)
			{
				if (GetDestinationLine(event->sender).len != 0)
				{
					AddSequenceLine(*this, system, new GcsStationAllClear(system, event->sender, 0));
				}
				else
				{
					system = nullptr;
				}
				return;
			}

			if (!InGroup(npc))
			{
				AddSequenceLine(*this, system, new GcsCombatAllClear(system, npc->get_id(), 0));
				return;
			}

			if (IsFollower(npc))
			{
				if (IsTalker(npc->get_leader()))
				{
					return;
				}
				if (event->detail == 3)
				{
					AddSequenceLine(*this, system, new GcsCombatRejoiningForm(system, npc->get_id(), 0));
				}
				else
				{
					AddSequenceLine(*this, system, new GcsCombatAllClear(system, npc->get_id(), 0));
				}
				return;
			}

			if (!npc->is_space_pop() || !IsTalker(npc))
			{
				AddSequenceLine(*this, system, new GcsCombatAllClear(system, npc->get_id(), 0));
				return;
			}

			if (!AddSequenceLine(*this, system, new GcsCombatDisengage(system, npc->get_id(), 0)))
			{
				return;
			}

			switch (npc->get_behavior_type())
			{
			case MB_TRADE:
				if (!AddSequenceLine(*this, system, new GcsCombatResumeTrade(system, npc->get_id(), 0)))
				{
					return;
				}
				break;

			case MB_PATROL_PATH:
			case MB_WANDER:
				if (!AddSequenceLine(*this, system, new GcsCombatResumePatrol(system, npc->get_id(), 0)))
				{
					return;
				}
				break;
			}

			if (RandomIndex(2) != 0)
			{
				AddAcknowledgements(*this, system, npc);
			}
		}
		break;

	// Help: a ship in a fight that leads no group offers help to another, or
	// the other asks for it and the first comes in.
	case 12:
		{
			NpcShip* npc = system->find_npc_ship(event->sender);
			if (npc == nullptr || !npc->is_npc_ship() || IsFollower(npc))
			{
				return;
			}

			NpcShip* other = system->find_npc_ship(event->receiver);
			if (other == nullptr || !other->is_npc_ship())
			{
				return;
			}

			if (RandomIndex(2) != 0)
			{
				AddSequenceLine(*this, system, new GcsCombatOfferHelp(system, event->sender, event->receiver));
			}
			else if (AddSequenceLine(*this, system, new GcsCombatAskForHelp(system, event->receiver, event->sender)))
			{
				AddSequenceLine(*this, system, new GcsCombatComingIn(system, event->sender, event->receiver));
			}
		}
		break;

	case 13:
		AddSequenceLine(*this, system, new GcsCombatDrift(system, event->sender, 0));
		break;

	case 16:
		AddSequenceLine(*this, system, new GcsCombatTakingLead(system, event->sender, 0));
		break;

	// Flee: the talker of a group of the random population orders the
	// retreat, the wingmen acknowledge by chance; any other ship flees (a
	// follower only when its leader is no talker).
	case 14:
		{
			NpcShip* npc = system->find_npc_ship(event->sender);
			if (npc == nullptr)
			{
				system = nullptr;
				return;
			}

			if (InGroup(npc))
			{
				if (IsFollower(npc))
				{
					if (IsTalker(npc->get_leader()))
					{
						return;
					}
				}
				else if (npc->is_space_pop() && IsTalker(npc))
				{
					if (AddSequenceLine(*this, system, new GcsCombatRetreat(system, npc->get_id(), 0, event->detail)) &&
						RandomIndex(2) != 0)
					{
						AddAcknowledgements(*this, system, npc);
					}
					return;
				}
			}
			AddSequenceLine(*this, system, new GcsCombatFlee(system, npc->get_id(), 0, event->detail));
		}
		break;

	// Friendly fire: the NPC ship that was hit complains.
	case 15:
		if (system->find_npc_ship(event->receiver) != nullptr)
		{
			AddSequenceLine(*this, system, new GcsCombatFriendlyFire(system, event->receiver, event->sender));
		}
		break;
	}
}
