#include <algorithm>

#include <Common/INI_Reader.h>

#include "PlayerClasses.h"
#include "MBases/MBases.h"

/*
 * Offers.cpp
 *
 * The base NPCs (the GF_NPC sections of a base in missions\mBases.ini) and
 * what they offer a player: a mission, a bribe, a piece of knowledge or a
 * rumor, and what happens when he accepts it.
 */

namespace
{
	// The weights of the kinds of offer (a rumor weighs what its best record
	// does).
	const float MISSION_OFFER_WEIGHT = 30.0f;
	const float BRIBE_OFFER_WEIGHT = 20.0f;
	const float KNOWLEDGE_OFFER_WEIGHT = 15.0f;
}

// ---- The records of a base NPC --------------------------------------------

bool ReadNpc(ID_String& nickname, NpcRecord& npc, INI_Reader& ini, unsigned int base)
{
	while (ini.read_value())
	{
		if (npc.read_value(ini, nickname))
		{
			continue;
		}

		if (ini.is_value("misn"))
		{
			NpcMission mission;
			mission.set_type(ini.get_value_string(0));
			mission.min_difficulty = ClampDifficulty(ini.get_value_float(1));
			mission.max_difficulty = ClampDifficulty(ini.get_value_float(2));
			npc.missions.push_back(mission);
		}
		else if (ini.is_value("bribe"))
		{
			BribeRecord bribe;
			if (bribe.read(ini))
			{
				npc.bribes.push_back(bribe);
			}
		}
		else if (ini.is_value("know"))
		{
			KnowRecord know;
			if (know.read(ini))
			{
				npc.knows.push_back(know);
			}
		}
		else if (ini.is_value("rumor") || ini.is_value("rumor_type2"))
		{
			RumorRecord rumor;
			if (rumor.read(ini))
			{
				npc.rumors.push_back(rumor);
			}
		}
		else if (ini.is_value("room"))
		{
			npc.rooms.push_back(pub::GF::FindLocation(base, ini.get_value_string()));
		}
	}

	return !nickname.IsEmpty() && npc.is_valid();
}

void NpcRecord::make_offer(Offer& offer, MPlayer* player)
{
	offer.type = Offer::NONE;

	// The kinds of offer the NPC has for the player, by weight.
	weighted_vector<Offer::Type> choices;
	choices.reserve(5);
	if (AreMissionOffersOn() && !missions.empty())
	{
		choices.push_back(std::pair<Offer::Type, float>(Offer::MISSION, MISSION_OFFER_WEIGHT));
	}

	float reputation = 0.0f;
	pub::Reputation::GetReputation(player->get_rep(), affiliation, reputation);

	for (const BribeRecord& bribe : bribes)
	{
		if (bribe.is_available(player))
		{
			choices.push_back(std::pair<Offer::Type, float>(Offer::BRIBE, BRIBE_OFFER_WEIGHT));
			break;
		}
	}

	for (const KnowRecord& know : knows)
	{
		if (know.is_available(player, reputation))
		{
			choices.push_back(std::pair<Offer::Type, float>(Offer::KNOWLEDGE, KNOWLEDGE_OFFER_WEIGHT));
			break;
		}
	}

	unsigned int best = 0;
	for (const RumorRecord& rumor : rumors)
	{
		best = (std::max)(best, rumor.get_weight(player, reputation));
	}
	if (best != 0)
	{
		choices.push_back(std::pair<Offer::Type, float>(Offer::RUMOR, static_cast<float>(best)));
	}

	if (choices.empty())
	{
		return;
	}

	switch (choices.Pick()->first)
	{
	case Offer::MISSION:
		{
			std::vector<NpcMission>::iterator mission = RandomElement(missions);
			unsigned int ship = 0;
			pub::Player::GetShipID(player->get_client(), ship);
			if (mission == missions.end() || ship == 0)
			{
				break;
			}

			MissionCreateInfo info;
			if (CreateNpcMission(*mission, player, player->get_base()->base, affiliation, info))
			{
				offer.type = Offer::MISSION;
				offer.mission = new MissionOffer(info);
			}
			else
			{
				info.mission->destroy_parms(info.parms);
				info.mission->Release();
			}
		}
		break;

	case Offer::BRIBE:
		{
			// One of the bribes the player may take (there is one: the
			// choice was made for it).
			std::vector<BribeRecord> candidates(bribes);
			std::vector<BribeRecord>::iterator bribe = RandomElement(candidates);
			while (!bribe->is_available(player))
			{
				candidates.erase(bribe);
				bribe = RandomElement(candidates);
			}

			// The price is ten times the reputation the bribe buys, times the
			// record's cost.
			BribeOffer* bribe_offer = new BribeOffer;
			bribe_offer->reputation = GetBribeReputation(player->get_rep(), bribe->faction, REP_FRIENDLY);
			bribe_offer->cost = static_cast<int>(bribe->cost * bribe_offer->reputation * 10.0f);
			bribe_offer->cost = RoundPrice(bribe_offer->cost);
			bribe_offer->faction = bribe->faction;
			bribe_offer->text = bribe->text;
			GetFactionNames(bribe_offer->faction, bribe_offer->faction_names, 3);
			offer.bribe = bribe_offer;
			offer.type = Offer::BRIBE;
		}
		break;

	case Offer::KNOWLEDGE:
		{
			std::vector<KnowRecord> candidates(knows);
			std::vector<KnowRecord>::iterator know = RandomElement(candidates);
			while (!know->is_available(player, reputation))
			{
				candidates.erase(know);
				know = RandomElement(candidates);
			}

			// The offer points to the NPC's own record.
			offer.know = &*std::find(knows.begin(), knows.end(), *know);
			offer.type = Offer::KNOWLEDGE;
		}
		break;

	case Offer::RUMOR:
		{
			weighted_vector<const RumorRecord*> candidates;
			candidates.reserve(rumors.size());
			for (const RumorRecord& rumor : rumors)
			{
				const unsigned int weight = rumor.get_weight(player, reputation);
				if (weight != 0)
				{
					candidates.push_back(std::pair<const RumorRecord*, float>(&rumor, static_cast<float>(weight)));
				}
			}

			offer.rumor = candidates.Pick()->first;
			offer.type = Offer::RUMOR;
		}
		break;

	default:
		break;
	}
}

// ---- Offers -----------------------------------------------------------------

MissionOffer::MissionOffer(const MissionCreateInfo& info) : MissionCreateInfo(info)
{
}

MissionOffer::~MissionOffer()
{
	release();
}

void Offer::clear()
{
	if ((type == MISSION || type == BRIBE) && object != nullptr)
	{
		object->Release();
	}
	object = nullptr;
	type = NONE;
}

Offer& Offer::operator=(const Offer& other)
{
	clear();
	type = other.type;
	object = other.object;
	if ((type == MISSION || type == BRIBE) && object != nullptr)
	{
		object->AddRef();
	}
	return *this;
}

unsigned int Offer::get_rumor_text() const
{
	return rumor->texts[0];
}

bool Offer::accept(MPlayer* player, const Character* character)
{
	bool accepted = true;

	switch (type)
	{
	case BRIBE:
		{
			// (The cash is compared unsigned, as shipped.)
			int cash;
			pub::Player::InspectCash(player->get_client(), cash);
			if (static_cast<unsigned int>(cash) >= bribe->cost)
			{
				pub::Player::AdjustCash(player->get_client(), -static_cast<int>(bribe->cost));
				ApplyBribe(player->get_rep(), bribe->reputation, bribe->faction, true);
				NotifyBribe(player);
			}
			else
			{
				accepted = false;
			}
		}
		break;

	case MISSION:
		{
			// Not accepted while the player (or his group) has a mission.
			if (player->get_group_mission() != 0)
			{
				accepted = false;
			}
			else
			{
				const MissionCreateInfo* info = mission;
				const unsigned int controller = pub::Controller::Create("content.dll", info->name, info->parms,
					static_cast<pub::Controller::PRIORITY>(1));
				player->start_mission(controller, player->get_base()->base, &character->nickname, false, 0);

				MissionResponseMessage message = { controller, 0, true, player->get_client() };
				pub::Controller::_SendMessage(controller, CONTROLLER_MSG_MISSION_RESPONSE, &message);
			}
		}
		break;

	case KNOWLEDGE:
		{
			int cash;
			pub::Player::InspectCash(player->get_client(), cash);
			if (static_cast<unsigned int>(cash) >= know->cost)
			{
				pub::Player::AdjustCash(player->get_client(), -static_cast<int>(know->cost));
				player->learn(know->knowledge);
			}
			else
			{
				accepted = false;
			}
		}
		break;
	}

	return accepted;
}
