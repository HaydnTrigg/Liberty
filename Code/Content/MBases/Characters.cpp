#include <Common/CharacterDescriptions.h>

#include "BaseScripts.h"
#include "PlayerClasses.h"
#include "MBases/MBases.h"

/*
 * Characters.cpp
 *
 * The characters standing in the rooms of a base: pub::GF characters made
 * from a base NPC or a scene's actor, counted by their users (a scene, a
 * client) and destroyed when the last one releases them. The fixtures of the
 * mRoom sections get a character for each client who comes into the base.
 */

int Character::count = 0;

CharacterInfo::CharacterInfo() : client(0), placement(-1)
{
}

Character::~Character()
{
	--count;
}

void Character::set_behavior(unsigned long new_behavior)
{
	if (behavior != static_cast<unsigned long>(-1))
	{
		pub::GF::CharacterBehaviorDestroy(&behavior);
	}
	pub::GF::CharacterSetBehavior(handle, new_behavior);
	behavior = new_behavior;
}

void Character::create(const CharacterInfo& info)
{
	CharacterDescription description;
	description.location = info.location;
	description.costume = info.costume;
	pub::GF::GetCostumeSkeletonGender(info.costume, gender);
	description.individualName = info.individual_name;
	description.affiliation = info.affiliation;
	if (info.posture.len == 0)
	{
		// The fidget script of the placement's posture.
		unsigned long posture = 0;
		pub::GF::GetCharacterPlacementPosture(info.location, info.placement, posture);
		description.posture = GetPosture(gender, posture);
	}
	else
	{
		description.posture = info.posture;
	}
	description.behavior = -1;
	description.placementName = info.placement != -1 ? pub::GF::GetCharacterPlacementName(info.location, info.placement) : nullptr;
	description.voice = info.voice;
	description.client = info.client;

	handle = pub::GF::CharacterCreate(description);
	client = info.client;
	affiliation = info.affiliation;
	location = info.location;
	placement = info.placement;
	fixture = info.fixture;
	nickname = info.nickname;
	voice = info.voice;
}

void Character::add_talk()
{
	talk_count++;
}

void Character::set_offer(const Offer& new_offer)
{
	offer = new_offer;
}

// ---- Rooms ------------------------------------------------------------------

bool RoomInfo::has_user(unsigned int client, unsigned int user)
{
	for (const RoomUser& entry : users)
	{
		if (entry.client == client && entry.user == user)
		{
			return true;
		}
	}
	return false;
}

bool RoomInfo::has_character(unsigned int client, int placement) const
{
	for (const Character& character : characters)
	{
		if (character.client == client && character.placement == placement)
		{
			return true;
		}
	}
	return false;
}

void RoomInfo::add_user(unsigned int client, unsigned int user)
{
	for (RoomUser& entry : users)
	{
		if (entry.client == client && entry.user == user)
		{
			entry.count++;
			return;
		}
	}

	RoomUser entry = { client, user, 1 };
	users.push_back(entry);
}

void RoomInfo::remove_user(unsigned int client, unsigned int user)
{
	for (std::list<RoomUser>::iterator it = users.begin(); it != users.end(); ++it)
	{
		if (it->client == client && it->user == user)
		{
			if (--it->count == 0)
			{
				users.erase(it);
			}
			return;
		}
	}
}

bool RoomInfo::find_character(const TString<32>& fixture, unsigned int client, std::list<Character>::iterator& character)
{
	for (std::list<Character>::iterator it = characters.begin(); it != characters.end(); ++it)
	{
		if (_stricmp(fixture.data, it->fixture.data) == 0 && it->client == client)
		{
			character = it;
			return true;
		}
	}
	return false;
}

int RoomInfo::count_characters(unsigned int client) const
{
	int result = 0;
	for (const Character& character : characters)
	{
		if (character.client == client)
		{
			result++;
		}
	}
	return result;
}

// ---- The characters of a base -----------------------------------------------

std::list<Character>::iterator BaseInfo::add_character(const CharacterInfo& info)
{
	Character character;
	character.create(info);
	return place_character(character, info.location);
}

void BaseInfo::release_character(int, std::list<Character>::iterator character, const std::vector<SceneActor>* keep)
{
	if (--character->refs != 0)
	{
		return;
	}

	// A character at a fixture of 'keep' stays (its count stays 0).
	if (keep != nullptr)
	{
		for (const SceneActor& actor : *keep)
		{
			if (actor.fixture == character->fixture.data)
			{
				return;
			}
		}
	}

	std::map<unsigned int, RoomInfo>::iterator room = find_room_entry(character->location);
	if (character->offer.type != Offer::NONE)
	{
		character->set_behavior(static_cast<unsigned long>(-1));
	}

	unsigned int handle = character->handle;
	pub::GF::CharacterDestroy(&handle);
	room->second.characters.erase(character);
}

bool BaseInfo::find_character(std::list<Character>::iterator& character, RoomInfo*& room, unsigned int handle)
{
	for (std::pair<const unsigned int, RoomInfo>& entry : rooms)
	{
		std::list<Character>& characters = entry.second.characters;
		for (std::list<Character>::iterator it = characters.begin(); it != characters.end(); ++it)
		{
			if (it->handle == handle)
			{
				character = it;
				room = &entry.second;
				return true;
			}
		}
	}
	return false;
}

void BaseInfo::add_client(unsigned int client)
{
	for (MRoom& mroom : mrooms)
	{
		for (RefList::iterator it = mroom.fixtures.begin(); it != mroom.fixtures.end(); ++it)
		{
			const Fixture* fixture = static_cast<const Fixture*>(*it);

			// A user stands at the fixture's placement, or the client has its
			// character already (one more use of it).
			RoomInfo* room = find_room(mroom.room);
			if (room != nullptr)
			{
				if (room->has_user(client, fixture->placement))
				{
					continue;
				}

				std::list<Character>::iterator character;
				if (room->find_character(fixture->type, client, character))
				{
					character->refs++;
					room->client_characters.push_back(character);
					continue;
				}
			}

			CharacterInfo info;
			info.individual_name = fixture->npc->individual_name;
			info.affiliation = fixture->npc->affiliation;
			info.client = client;
			info.location = mroom.room;
			info.placement = fixture->placement;
			info.fixture = fixture->type;
			info.posture = fixture->name;
			info.costume = fixture->npc->costume;
			info.nickname = fixture->npc->nickname;
			info.voice = fixture->npc->voice;

			std::list<Character>::iterator character = add_character(info);
			find_room(mroom.room)->client_characters.push_back(character);

			Offer offer;
			fixture->npc->make_offer(offer, FindPlayer(client));
			character->set_offer(offer);
			StartCharacterScript(character);
		}
	}
}

void BaseInfo::remove_client(unsigned int client)
{
	for (std::pair<const unsigned int, RoomInfo>& entry : rooms)
	{
		std::list<std::list<Character>::iterator>& characters = entry.second.client_characters;
		for (std::list<std::list<Character>::iterator>::iterator it = characters.begin(); it != characters.end();)
		{
			if ((*it)->client == client)
			{
				release_character(-1, *it, nullptr);
				it = characters.erase(it);
			}
			else
			{
				++it;
			}
		}
	}
}
