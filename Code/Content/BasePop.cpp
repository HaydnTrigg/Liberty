#include <algorithm>

#include <DACOM/DACOM.h>

#include "BaseClasses.h"
#include "BaseScripts.h"
#include "PlayerClasses.h"

/*
 * BasePop.cpp
 *
 * The bar population (BasePop, CreateInstance's "BasePop"): when a player
 * enters a room of a base, the room's free NPC placements are filled with
 * NPCs of the base's factions, up to the room's character density, each
 * with an offer and its script; when he leaves the room they are released.
 * The bases, rooms and characters are MBases.cpp's.
 */

namespace
{
	// Puts an NPC at a placement of the player's room: the character, its
	// offer and its script.
	std::list<Character>::iterator CreateCharacter(MPlayer* player, BaseInfo* base, unsigned int location, int placement,
		NpcRecord& npc)
	{
		CharacterInfo info;
		info.individual_name = npc.individual_name;
		info.affiliation = npc.affiliation;
		info.client = player->get_client();
		info.location = location;
		info.placement = placement;
		info.costume = npc.costume;
		info.voice = npc.voice;
		info.nickname = npc.nickname;
		info.fixture = npc.nickname.get_string();

		std::list<Character>::iterator character = base->add_character(info);

		Offer offer;
		npc.make_offer(offer, player);
		character->set_offer(offer);
		StartCharacterScript(character);
		return character;
	}

	// Fills the free placements of a room with NPCs of the base's factions (a
	// faction picked by its weight, one of its NPCs that may stand in the room
	// and a free placement, each at random) until the room's character
	// density is reached. The characters placed are added to 'characters'.
	void Populate(std::vector<int>& placements, MPlayer* player, BaseInfo* base, unsigned int location,
		BasePop::CharacterList& characters)
	{
		int count = 0;
		RoomInfo* room = base->find_room(location);
		if (room != nullptr)
		{
			count = room->count_characters(player->get_client());
		}

		int needed = base->get_room_density(location) - count;
		if (needed <= 0 || placements.empty())
		{
			return;
		}

		characters.reserve(needed);

		// The factions with a weight and with NPCs that may stand in this
		// room.
		weighted_vector<BaseFaction> factions = base->factions;
		for (weighted_vector<BaseFaction>::iterator faction = factions.begin(); faction != factions.end();)
		{
			if (faction->second <= 0.0f || faction->first.npcs.empty())
			{
				faction = factions.erase(faction);
				continue;
			}

			VectorSet<unsigned int>& npcs = faction->first.npcs;
			for (VectorSet<unsigned int>::iterator npc = npcs.begin(); npc != npcs.end();)
			{
				// An NPC without rooms may stand in any; one that is no GF_NPC
				// of the base in none.
				std::map<unsigned int, NpcRecord>::iterator record = base->npcs.find(*npc);
				if (record != base->npcs.end() && (record->second.rooms.empty() ||
					std::find(record->second.rooms.begin(), record->second.rooms.end(), location) != record->second.rooms.end()))
				{
					++npc;
				}
				else
				{
					npc = npcs.erase(npc);
				}
			}

			if (npcs.empty())
			{
				faction = factions.erase(faction);
			}
			else
			{
				++faction;
			}
		}

		while (!factions.empty() && needed > 0 && !placements.empty())
		{
			weighted_vector<BaseFaction>::iterator faction = factions.Pick();
			VectorSet<unsigned int>::iterator npc = RandomElement(faction->first.npcs);
			std::map<unsigned int, NpcRecord>::iterator record = base->npcs.find(*npc);
			std::vector<int>::iterator placement = RandomElement(placements);

			characters.push_back(CreateCharacter(player, base, location, *placement, record->second));
			placements.erase(placement);
			needed--;

			faction->first.npcs.erase(npc);
			if (faction->first.npcs.empty())
			{
				factions.erase(faction);
			}
		}

		UnloadPendingSystems();
	}

	// Removes the placements of a room where a character of the player or a
	// user stands.
	void FreePlacements(std::vector<int>& placements, BaseInfo* base, MPlayer* player, unsigned int location)
	{
		RoomInfo* room = base->find_room(location);
		if (room == nullptr)
		{
			return;
		}

		for (std::vector<int>::iterator it = placements.begin(); it != placements.end();)
		{
			if (room->has_character(player->get_client(), *it) || room->has_user(player->get_client(), *it))
			{
				it = placements.erase(it);
			}
			else
			{
				++it;
			}
		}
	}
}

const char BasePop::NAME[] = "BasePop";

BasePop* BasePop::instance = nullptr;

BasePop::BasePop(unsigned int id) : id(id)
{
	pub::Controller::SetHeartbeatInterval(this->id, -1.0f);

	// There is one bar population.
	if (instance != nullptr)
	{
		GENERAL_WARNING("BasePop: a second bar population");
	}
	instance = this;
}

void BasePop::handle_message(int message, const void* data)
{
	const ControllerArgs* args = static_cast<const ControllerArgs*>(data);

	switch (message)
	{
	case CONTROLLER_MSG_LOCATION_EXIT:
		{
			// The player's characters are released.
			std::map<unsigned int, CharacterList>::iterator it = characters.find(args->client);
			if (it != characters.end())
			{
				MPlayer* player = FindPlayer(args->client);
				BaseInfo* base = player->get_base();
				for (std::list<Character>::iterator character : it->second)
				{
					character->set_behavior(static_cast<unsigned long>(-1));
					character->set_offer(Offer());
					base->release_character(-1, character, nullptr);
				}
				characters.erase(it);
			}
		}
		break;

	case CONTROLLER_MSG_LOCATION_ENTER:
		{
			// The free NPC placements of the room are filled for the player.
			MPlayer* player = FindPlayer(args->client);
			if (player == nullptr)
			{
				break;
			}
			BaseInfo* base = player->get_base();
			if (base == nullptr)
			{
				break;
			}

			std::vector<int> placements;
			GetNpcPlacements(args->id, placements);
			FreePlacements(placements, base, player, args->id);

			CharacterList list;
			Populate(placements, player, base, args->id, list);
			if (!list.empty())
			{
				characters.insert(std::map<unsigned int, CharacterList>::value_type(args->client, list));
			}
		}
		break;
	}
}

bool BasePop::has_characters(unsigned int client)
{
	return instance != nullptr && instance->characters.find(client) != instance->characters.end();
}
