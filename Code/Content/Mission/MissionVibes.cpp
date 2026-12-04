#include <string.h>

#include <Common/INI_Reader.h>

#include "Mission/Mission.h"
#include "PlayerClasses.h"

/*
 * Mission/MissionVibes.cpp
 *
 * The vibes of a mission: the attitudes between the mission's objects in
 * the player's system (its NPC ships - those without a despawn time or of a
 * random encounter -, its solars in space, the player, and the reputation
 * groups of vibe_groups), kept by name ([MsnVibeInfo] in the save game) so
 * that they can be set again when the objects are made again.
 */

namespace
{
	// The ships the vibes cover.
	bool HasVibes(NpcShip* npc)
	{
		return npc->despawn_time == NPC_UNSET || npc->has_label(ID_MISSION_RANDOM_ENCOUNTER);
	}

	// The attitude of the object to the player.
	float GetPlayerAttitude(unsigned int object, unsigned int client)
	{
		float attitude = 0.0f;
		int rep;
		int player_rep;
		pub::SpaceObj::GetRep(object, rep);
		pub::Player::GetRep(client, player_rep);
		pub::Reputation::GetAttitude(rep, player_rep, attitude);
		return attitude;
	}

	// The vibes of an object (its id and name) towards the reputation
	// groups, and theirs towards it.
	void AddGroupVibes(std::vector<MissionVibe>& vibes, const VectorSet<int>& groups, unsigned int object,
		const TString<48>& name)
	{
		int rep = -1;
		pub::SpaceObj::GetRep(object, rep);
		for (int group : groups)
		{
			MissionVibe vibe;
			vibe.from_rep = group;
			vibe.to = name;
			pub::Reputation::GetAttitude(group, rep, vibe.attitude);
			vibes.push_back(vibe);

			MissionVibe back;
			back.from = name;
			back.to_rep = group;
			pub::Reputation::GetAttitude(rep, group, back.attitude);
			vibes.push_back(back);
		}
	}
}

void Mission::make_vibes()
{
	vibes.clear();

	if (FindPlayer(owner_client) == nullptr)
	{
		return;
	}

	SystemInfo* system = owner_player->get_system();
	if (system == nullptr)
	{
		return;
	}

	for (std::map<unsigned int, NpcShip*>::iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
	{
		if (!HasVibes(it->second))
		{
			continue;
		}

		if (FindPlayer(owner_client))
		{
			vibes.push_back(MissionVibe(it->second->get_nickname(), PLAYER_NICKNAME,
				GetPlayerAttitude(it->first, owner_client)));
		}

		for (std::map<unsigned int, NpcShip*>::iterator other = npc_ships.begin(); other != npc_ships.end(); ++other)
		{
			if (!HasVibes(other->second))
			{
				continue;
			}

			float attitude = 0.0f;
			if (GetShipAttitude(it->first, other->first, attitude))
			{
				vibes.push_back(MissionVibe(it->second->get_nickname(), other->second->get_nickname(), attitude));
			}
		}

		for (const MissionSolar& solar : solars)
		{
			if (system->get_id() == solar.system && solar.state == 1)
			{
				float attitude = 0.0f;
				if (GetShipAttitude(it->first, solar.id, attitude))
				{
					vibes.push_back(MissionVibe(it->second->get_nickname(), solar.name, attitude));
				}
			}
		}

		AddGroupVibes(vibes, vibe_groups, it->first, it->second->nickname);
	}

	for (const MissionSolar& solar : solars)
	{
		if (system->get_id() != solar.system || solar.state != 1)
		{
			continue;
		}

		if (FindPlayer(owner_client))
		{
			vibes.push_back(MissionVibe(solar.name, PLAYER_NICKNAME, GetPlayerAttitude(solar.id, owner_client)));
		}

		for (std::map<unsigned int, NpcShip*>::iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
		{
			if (!HasVibes(it->second))
			{
				continue;
			}

			float attitude = 0.0f;
			if (GetShipAttitude(solar.id, it->first, attitude))
			{
				vibes.push_back(MissionVibe(solar.name, it->second->get_nickname(), attitude));
			}
		}

		for (const MissionSolar& other : solars)
		{
			if (system->get_id() == other.system && other.state == 1)
			{
				float attitude = 0.0f;
				if (GetShipAttitude(solar.id, other.id, attitude))
				{
					vibes.push_back(MissionVibe(solar.name, other.name, attitude));
				}
			}
		}

		AddGroupVibes(vibes, vibe_groups, solar.id, solar.name);
	}

	// The groups' attitudes towards the player.
	int player_rep = -1;
	pub::Player::GetRep(owner_client, player_rep);
	for (int group : vibe_groups)
	{
		MissionVibe vibe;
		vibe.from_rep = group;
		vibe.to = PLAYER_NICKNAME;
		pub::Reputation::GetAttitude(group, player_rep, vibe.attitude);
		vibes.push_back(vibe);
	}
}

// Sets the attitudes of the vibes (by the objects' names, or the
// reputations where a name is empty).
void Mission::apply_vibes()
{
	for (const MissionVibe& vibe : vibes)
	{
		int from = -1;
		int to = -1;

		if (vibe.from.len != 0)
		{
			pub::SpaceObj::GetRep(find_object_id(vibe.from), from);
		}
		else
		{
			from = vibe.from_rep;
		}

		if (vibe.to.len != 0)
		{
			pub::SpaceObj::GetRep(find_object_id(vibe.to), to);
		}
		else
		{
			to = vibe.to_rep;
		}

		pub::Reputation::SetAttitude(from, to, vibe.attitude);
	}
}

// "vibe = <from>, <to>, <from rep>, <to rep>, <attitude>" ("empty" names:
// the reputations, which become groups of the vibes).
void Mission::read_vibe_info(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (!ini.is_value("vibe"))
		{
			continue;
		}

		MissionVibe vibe;

		if (_stricmp(ini.get_value_string(0), "empty") != 0)
		{
			vibe.from = ini.get_value_string(0);
		}
		else
		{
			vibe_groups.insert(ini.get_value_int(2));
		}

		if (_stricmp(ini.get_value_string(1), "empty") != 0)
		{
			vibe.to = ini.get_value_string(1);
		}
		else
		{
			vibe_groups.insert(ini.get_value_int(3));
		}

		vibe.from_rep = ini.get_value_int(2);
		vibe.to_rep = ini.get_value_int(3);
		vibe.attitude = ini.get_value_float(4);
		vibes.push_back(vibe);
	}
}
