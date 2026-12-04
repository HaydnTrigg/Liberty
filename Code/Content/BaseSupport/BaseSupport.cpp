#include <ctype.h>

#include <string>

#include <DACOM/DACOM.h>

#include "BaseScripts.h"
#include "PlayerClasses.h"
#include "BaseSupport/BaseSupport.h"

/*
 * BaseSupport.cpp
 *
 * The players in the bases (BaseSupport, CreateInstance's "BaseSupport"): a
 * player who docks gets the news of the base and the mission vendor's
 * offers, the characters of the bars answer when he talks to them, and his
 * answers to the offers start the missions. The NPC placements of a room
 * (GetNpcPlacements) are found here as well.
 */

namespace
{
	// The text the mission vendor answers with when the player (or his group)
	// already has a mission.
	const unsigned int MISSION_ALREADY_TAKEN_TEXT = 1840;

	// The types of a mission response.
	const int RESPONSE_CHARACTER = 1;
	const int RESPONSE_VENDOR = 2;

	// The scripts of the characters in the player's room start again.
	void RestartRoomScripts(MPlayer* player)
	{
		if (player == nullptr)
		{
			return;
		}
		BaseInfo* base = player->get_base();
		if (base == nullptr)
		{
			return;
		}
		RoomInfo* room = base->find_room(player->get_location());
		if (room == nullptr)
		{
			return;
		}

		for (std::list<Character>::iterator it = room->characters.begin(); it != room->characters.end(); ++it)
		{
			StartCharacterScript(it);
		}
	}

	// A rumor was heard: the other characters of the room that tell the same
	// one fall silent (their offer is cleared), and each of them restarts its
	// script.
	void ShareRumor(MPlayer* player, std::list<Character>::iterator character)
	{
		RoomInfo* room = player->get_base()->find_room(player->get_location());
		if (room == nullptr)
		{
			return;
		}

		const unsigned int text = character->offer.get_rumor_text();
		for (std::list<Character>::iterator it = room->characters.begin(); it != room->characters.end(); ++it)
		{
			if (it->offer.type == Offer::RUMOR && it->offer.get_rumor_text() == text)
			{
				if (it != character)
				{
					it->set_offer(Offer());
				}
				StartCharacterScript(it);
			}
		}
	}
}

// ---- NPC placements -------------------------------------------------------

void GetNpcPlacements(unsigned int location, std::vector<int>& placements)
{
	const int count = pub::GF::GetNumCharacterPlacements(location);
	for (int i = 0; i < count; i++)
	{
		// The parts of the name, '\' or '/' separated, must contain "zg",
		// then "npc", then one starting with 'm', then "a".
		const std::string name = pub::GF::GetCharacterPlacementName(location, i);
		int level = 0;
		for (size_t start = name.find_first_not_of("\\/"); start != std::string::npos;
			start = name.find_first_not_of("\\/", start))
		{
			const size_t end = name.find_first_of("\\/", start);
			const std::string part = name.substr(start, end == std::string::npos ? std::string::npos : end - start);
			start = end;

			switch (level)
			{
			case 0:
				if (_stricmp(part.c_str(), "zg") == 0)
				{
					level = 1;
				}
				break;

			case 1:
				if (_stricmp(part.c_str(), "npc") == 0)
				{
					level = 2;
				}
				break;

			case 2:
				if (tolower(static_cast<unsigned char>(part[0])) == 'm')
				{
					level = 3;
				}
				break;

			case 3:
				if (_stricmp(part.c_str(), "a") == 0)
				{
					level = 4;
					placements.push_back(i);
				}
				break;
			}
		}
	}
}

// ---- BaseSupport ----------------------------------------------------------

const char BaseSupport::NAME[] = "BaseSupport";

std::map<unsigned int, BaseVisit> BaseSupport::players;

BaseSupport::BaseSupport(const unsigned int& id) : id(id)
{
	LoadGenericScripts("scripts\\gcs\\genericScripts.ini");
}

BaseSupport::~BaseSupport()
{
	ClearGenericScripts();
}

void BaseSupport::handle_message(int message, const void* data)
{
	const ControllerArgs* args = static_cast<const ControllerArgs*>(data);

	switch (message)
	{
	case CONTROLLER_MSG_LOCATION_ENTER:
	case CONTENT_MSG_MISSION_STARTED:
		RestartRoomScripts(FindPlayer(args->client));
		break;

	case CONTROLLER_MSG_BASE_ENTER:
		{
			// The player gets the mission vendor's offers (if he has a ship)
			// and the news of the base.
			MPlayer* player = FindPlayer(args->client);
			BaseInfo* base = FindBaseInfo(args->id);
			unsigned int ship = 0;
			pub::Player::GetShipID(args->client, ship);

			BaseVisit visit;
			if (ship != 0)
			{
				LoadVendorOffers(base, &visit, player);
			}
			AddBaseNews(visit, base->base, player);
			players.insert(std::map<unsigned int, BaseVisit>::value_type(args->client, visit));
		}
		break;

	case CONTROLLER_MSG_BASE_EXIT:
		{
			BaseInfo* base = FindBaseInfo(args->id);
			std::map<unsigned int, BaseVisit>::iterator it = players.find(args->client);
			if (it != players.end())
			{
				for (unsigned long& news : it->second.news)
				{
					pub::GF::NewsBroadcastDestroy(&news);
				}
				it->second.news.clear();
				ClearVendorOffers(&it->second);
				players.erase(it);
			}
			else
			{
				GENERAL_WARNING("BaseSupport: a player leaves a base he did not enter");
			}

			if (base != nullptr)
			{
				if (BasePop::has_characters(args->client))
				{
					GENERAL_WARNING("BaseSupport: a player leaves a base with his bar characters still there");
				}
				base->unload();
			}
		}
		break;

	case CONTROLLER_MSG_GF_OBJ_SELECTED:
		{
			// The player talks to a character.
			MPlayer* player = FindPlayer(args->client);
			if (player == nullptr)
			{
				break;
			}
			BaseInfo* base = player->get_base();
			std::list<Character>::iterator character;
			RoomInfo* room;
			if (base == nullptr || !base->find_character(character, room, args->id))
			{
				break;
			}

			player->meet(base->base, character->nickname);
			character->add_talk();
			if (character->offer.type == Offer::RUMOR)
			{
				player->learn(character->offer.get_rumor_text());

				RumorHeardMessage heard;
				heard.client = args->client;
				heard.fixture = character->fixture;
				SendContentMessage(ALL_OBJECTS, CONTENT_MSG_RUMOR_HEARD, &heard);
				ShareRumor(player, character);
			}
			else
			{
				RestartRoomScripts(player);
			}
		}
		break;

	case CONTROLLER_MSG_MISSION_RESPONSE:
		{
			// An offer of the mission vendor or of a character is accepted.
			const MissionResponseMessage* response = static_cast<const MissionResponseMessage*>(data);
			if (!response->accepted)
			{
				break;
			}

			const unsigned int client = response->client;
			MPlayer* player = FindPlayer(client);
			if (player == nullptr)
			{
				break;
			}

			if (response->type == RESPONSE_VENDOR)
			{
				std::map<unsigned int, BaseVisit>::iterator visit = players.find(client);
				if (visit == players.end())
				{
					break;
				}
				std::list<MissionVendorOffer>& offers = visit->second.offers;
				for (std::list<MissionVendorOffer>::iterator offer = offers.begin(); offer != offers.end(); ++offer)
				{
					if (offer->id != response->id)
					{
						continue;
					}

					FmtStr text;
					bool accepted = false;
					if (player->get_group_mission() == 0)
					{
						int reason;
						accepted = offer->info.mission->accept(offer->info.parms, text, reason);
						if (accepted)
						{
							const unsigned int controller = pub::Controller::Create("content.dll", offer->info.name,
								offer->info.parms, static_cast<pub::Controller::PRIORITY>(1));

							const ID_String no_npc;
							player->start_mission(controller, 0, &no_npc, false, 0);

							MissionResponseMessage start;
							start.id = response->id;
							start.type = response->type;
							start.accepted = response->accepted;
							start.client = client;
							pub::Controller::_SendMessage(controller, CONTROLLER_MSG_MISSION_RESPONSE, &start);
						}
					}
					else
					{
						text.begin_mad_lib(MISSION_ALREADY_TAKEN_TEXT);
						text.end_mad_lib();
					}

					pub::GF::MissionVendorAcceptance(offer->handle, accepted, text, client);
					if (accepted)
					{
						// The mission's controller has the parameters now.
						pub::GF::MissionVendorOfferDestroy(&offer->handle);
						offer->info.mission->Release();
						offers.erase(offer);
					}
					break;
				}
			}
			else if (response->type == RESPONSE_CHARACTER)
			{
				BaseInfo* base = player->get_base();
				RoomInfo* room = base != nullptr ? base->find_room(player->get_location()) : nullptr;
				if (room == nullptr)
				{
					break;
				}
				for (std::list<Character>::iterator it = room->characters.begin(); it != room->characters.end(); ++it)
				{
					if (it->handle == response->id && it->offer.accept(player, &*it))
					{
						it->set_behavior(static_cast<unsigned long>(-1));
						it->set_offer(Offer());
					}
				}
			}

			RestartRoomScripts(player);
		}
		break;
	}
}

void NotifyBribe(MPlayer* player)
{
	std::map<unsigned int, BaseVisit>::iterator it = BaseSupport::players.find(player->get_client());
	if (it != BaseSupport::players.end())
	{
		ClearVendorOffers(&it->second);
		LoadVendorOffers(player->get_base(), &it->second, player);
	}
}
