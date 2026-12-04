#include <Common/ObjectType.h>
#include <Common/StateGraph.h>

#include "PlayerClasses.h"

/*
 * PlayerShip.cpp
 *
 * PlayerShip: a player's ship as a directive NPC. It keeps the hostile ships
 * near it; while it has any the player is in combat, and the NPC ships of the
 * system are told when he is at peace again.
 */

namespace
{
	// How near a hostile ship has to be to count as a threat.
	const float THREAT_RANGE = 2500.0f;
}

PlayerShip::PlayerShip(const PlayerShipInfo* info) : NpcDirectives(info), target(0), peace_time(NO_TIME), threat_count(0)
{
	id = info->ship;

	pub::AI::SetPersonalityParams params;
	params.personalityValid = false;
	params.stateGraph = pub::StateGraph::get_state_graph("PLAYER", static_cast<pub::StateGraph::Type>(0));
	params.contentCallback = nullptr;
	params.directiveCallback = nullptr;
	pub::AI::SubmitState(id, &params);
}

// The ship went through the jump gate or hole 'target'
// (CONTROLLER_MSG_SHIP_JUMPED): a jump hole counts as visited, both its ends.
void PlayerShip::set_target(const unsigned int& target)
{
	this->target = target;

	unsigned int type;
	pub::SpaceObj::GetType(target, type);

	MPlayer* player = FindPlayerByShip(get_id());
	if (player != nullptr && (type & OBJ_JUMP_HOLE) != 0)
	{
		player->stats.visit_hole(target);

		unsigned int system = 0;
		unsigned int other = 0;
		pub::SpaceObj::GetJumpTarget(target, system, other);
		player->stats.visit_hole(other);
	}
}

// The hostile ships within 2500 m (the time each has been near); when the
// first one comes the NPCs of the system hear that the player is in combat,
// when the last one is gone that he is at peace.
void PlayerShip::update(float time)
{
	for (PlayerThreat& threat : near_threats)
	{
		threat.unseen += time;
	}

	SystemInfo* sys = get_system();
	const Vector position = get_position();
	for (NpcShip* npc : sys->ships)
	{
		const Vector offset = npc->get_position() - position;
		if (offset.magnitude_squared() > THREAT_RANGE * THREAT_RANGE)
		{
			continue;
		}

		std::list<PlayerThreat>::iterator it = near_threats.begin();
		while (it != near_threats.end() && it->npc != npc)
		{
			++it;
		}

		float attitude;
		if (it != near_threats.end())
		{
			// In single player a known threat that is no longer hostile is
			// not seen any more.
			if (pub::SinglePlayer())
			{
				pub::Reputation::GetAttitude(npc->rep->get_rep(), rep->get_rep(), attitude);
				if (attitude > REP_HOSTILE)
				{
					continue;
				}
			}
			it->time += time;
			it->unseen = 0.0f;
		}
		else
		{
			pub::Reputation::GetAttitude(npc->rep->get_rep(), rep->get_rep(), attitude);
			if (attitude <= REP_HOSTILE)
			{
				near_threats.push_back(PlayerThreat(npc, time));
				threat_count++;
			}
		}
	}

	for (std::list<PlayerThreat>::iterator it = near_threats.begin(); it != near_threats.end();)
	{
		if (it->unseen != 0.0f)
		{
			it = near_threats.erase(it);
		}
		else
		{
			++it;
		}
	}

	if (near_threats.empty())
	{
		if (in_combat)
		{
			in_combat = false;
			peace_time = GetGameTime();
			threat_count = 0;

			SystemInfo* system = get_system();
			if (system != nullptr)
			{
				system->set_ships_voices(true);
			}
		}
	}
	else if (!in_combat)
	{
		in_combat = true;
		peace_time = NO_TIME;

		SystemInfo* system = get_system();
		if (system != nullptr)
		{
			system->set_ships_voices(false);
		}
	}
}

double PlayerShip::get_peace_time() const
{
	return peace_time;
}

void PlayerShip::reset_threats()
{
	in_combat = false;
	peace_time = NO_TIME;
	threat_count = 0;
}

int PlayerShip::get_threat_count() const
{
	return threat_count;
}
