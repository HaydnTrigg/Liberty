#include <float.h>
#include <math.h>

#include "SpaceSupport/SpaceSupport.h"

/*
 * ShipAttitudes.cpp
 *
 * The attitudes between ships and groups: the NPCs of the content through
 * their reputation instances, the other objects through Server.dll's
 * reputations; and the attitudes of a system's solars towards a player who
 * launches there in multiplayer.
 */

namespace
{
	// The members of a ship's group, or the ship alone.
	void CollectGroup(NpcDirectives* npc, std::vector<NpcDirectives*>& group)
	{
		if (npc->get_leader_id() == -1)
		{
			group.push_back(npc);
		}
		else
		{
			group.reserve(5);
			CollectFollowers(group, npc->get_leader_id());
		}
	}

	// The reputation of a directive NPC: its own for the content's NPCs, the
	// space object's for the others.
	int GetNpcRep(NpcDirectives* npc)
	{
		if (npc->is_npc_ship())
		{
			return npc->rep->get_rep();
		}

		int rep;

		pub::SpaceObj::GetRep(npc->get_id(), rep);
		return rep;
	}
}

// With 'group' ship1 stands for its group and, if ship2 is a ship, ship2 for
// its group. The attitudes of the content's NPCs are set; those of the
// players' ships (and other objects) only towards them ('mutual').
void SetShipAttitude(SystemInfo* system, unsigned int ship1, unsigned int ship2, bool group, bool mutual, float attitude)
{
	if (!group)
	{
		int rep1;
		int rep2;

		if (pub::SpaceObj::GetRep(ship1, rep1) == 0 && pub::SpaceObj::GetRep(ship2, rep2) == 0)
		{
			if (FindPlayerByShip(ship1) == nullptr)
			{
				pub::Reputation::SetAttitude(rep1, rep2, attitude);
			}
			if (mutual && FindPlayerByShip(ship2) == nullptr)
			{
				pub::Reputation::SetAttitude(rep2, rep1, attitude);
			}
		}
		return;
	}

	std::vector<NpcDirectives*> group1;

	CollectGroup(system->find_ship(ship1), group1);

	unsigned int type;

	pub::SpaceObj::GetType(ship2, type);
	if ((type & OBJ_SHIPS) != 0)
	{
		std::vector<NpcDirectives*> group2;

		CollectGroup(system->find_ship(ship2), group2);
		for (NpcDirectives* npc1 : group1)
		{
			for (NpcDirectives* npc2 : group2)
			{
				if (npc1->is_npc_ship())
				{
					pub::Reputation::SetAttitude(npc1->rep->get_rep(), GetNpcRep(npc2), attitude);
					if (mutual && npc2->is_npc_ship())
					{
						pub::Reputation::SetAttitude(npc2->rep->get_rep(), npc1->rep->get_rep(), attitude);
					}
				}
				else if (mutual && npc2->is_npc_ship())
				{
					pub::Reputation::SetAttitude(npc2->rep->get_rep(), GetNpcRep(npc1), attitude);
				}
			}
		}
		return;
	}

	int rep2;

	if (pub::SpaceObj::GetRep(ship2, rep2) != 0)
	{
		return;
	}
	for (NpcDirectives* npc1 : group1)
	{
		if (npc1->is_npc_ship())
		{
			pub::Reputation::SetAttitude(npc1->rep->get_rep(), rep2, attitude);
		}
		if (mutual)
		{
			pub::Reputation::SetAttitude(rep2, GetNpcRep(npc1), attitude);
		}
	}
}

bool IsInGroup(NpcDirectives* npc, unsigned int ship)
{
	NpcDirectives* other = npc->get_system()->find_ship(ship);

	if (other == nullptr)
	{
		return false;
	}
	if (other->leader != -1 && other->leader == npc->leader)
	{
		return true;
	}
	return npc->id == other->id;
}

float SetRandomAttitude(unsigned int ship1, unsigned int ship2, float min, float max)
{
	int rep1;
	int rep2;
	const int result1 = pub::SpaceObj::GetRep(ship1, rep1);
	const int result2 = pub::SpaceObj::GetRep(ship2, rep2);

	if (result1 != 0 || result2 != 0)
	{
		return -2.0f;
	}

	float attitude = min;

	if (min != max)
	{
		attitude = RandomBetween(min, max);
	}
	pub::Reputation::SetAttitude(rep1, rep2, attitude);
	return attitude;
}

bool GetShipAttitude(unsigned int ship1, unsigned int ship2, float& attitude)
{
	int rep1;
	int rep2;

	pub::SpaceObj::GetRep(ship1, rep1);
	pub::SpaceObj::GetRep(ship2, rep2);
	return pub::Reputation::GetAttitude(rep1, rep2, attitude) == 0;
}

bool IsSolar(unsigned int object, SystemInfo*)
{
	unsigned int type;

	return pub::SpaceObj::GetType(object, type) == 0 && (type & OBJ_SOLARS) != 0;
}

// Every solar of the player's system takes the player's reputation with the
// solar's faction as its attitude towards him.
void SpaceSupport::update_solar_attitudes(const ControllerArgs* args)
{
	unsigned int ship = 0;

	pub::Player::GetShip(args->client, ship);
	if (ship == 0)
	{
		return;
	}

	unsigned int objects[1000];
	unsigned int count = 0;

	pub::System::ScanObjects(args->id, objects, 1000, Vector(0.0f, 0.0f, 0.0f), FLT_MAX, OBJ_SOLARS, count);

	int player_rep = -1;

	if (pub::SpaceObj::GetRep(ship, player_rep) != 0 || player_rep == -1)
	{
		return;
	}

	for (unsigned int i = 0; i < count; i++)
	{
		int solar_rep = -1;
		unsigned int affiliation = static_cast<unsigned int>(-1);

		if (pub::SpaceObj::GetSolarRep(objects[i], solar_rep) == 0 &&
			pub::Reputation::GetAffiliation(solar_rep, affiliation) == 0)
		{
			float attitude = 0.0f;
			float reputation = 0.0f;

			pub::Reputation::GetAttitude(solar_rep, player_rep, attitude);
			pub::Reputation::GetReputation(player_rep, affiliation, reputation);
			if (fabs(attitude - reputation) > 0.01)
			{
				pub::Reputation::SetAttitude(solar_rep, player_rep, reputation);
			}
		}
	}
}
