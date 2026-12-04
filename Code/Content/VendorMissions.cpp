#include <algorithm>

#include <Common/CharacterDescriptions.h>

#include "BaseClasses.h"
#include "PlayerClasses.h"

/*
 * VendorMissions.cpp
 *
 * The mission vendor of a base (BaseSupport's BaseEnter): the factions of the
 * base that offer missions and are not hostile to the player, random
 * missions of their mission types (MissionDifficulty.cpp's creators), each
 * offered through pub::GF::MissionVendorOfferCreate and kept in the player's
 * BaseVisit. The base NPCs' mission offers (CreateNpcMission) are made the
 * same way.
 */

namespace
{
	// Why the mission vendor has nothing (pub::GF::ReportWhyMissionVendorEmpty):
	// 0 he has offers, 1 no faction of the base offers the player missions, 2
	// no mission fits the player's level, 3 / 4 the creators made none.
	const int VENDOR_HAS_OFFERS = 0;
	const int VENDOR_NO_FACTION = 1;
	const int VENDOR_NO_DIFFICULTY = 2;
	const int VENDOR_NOT_CREATED = 3;
	const int VENDOR_FAILED = 4;

	// How often a creator is asked for a base NPC's mission.
	const int NPC_MISSION_TRIES = 5;

	// The factions of a base that have a weight and mission types, with their
	// weights, without those hostile to the player.
	void GetVendorFactions(BaseInfo* base, MPlayer* player, weighted_vector<unsigned int>& factions)
	{
		factions.reserve(base->factions.size());
		for (const std::pair<BaseFaction, float>& faction : base->factions)
		{
			if (faction.second > 0.0f && !faction.first.missions.empty())
			{
				factions.push_back(std::pair<unsigned int, float>(faction.first.faction, faction.second));
			}
		}

		for (weighted_vector<unsigned int>::iterator faction = factions.begin(); faction != factions.end();)
		{
			const int attitude = GetAttitude(faction->first, player->get_rep());
			if (attitude == ATTITUDE_FLAG_FRIENDLY || attitude == ATTITUDE_FLAG_NEUTRAL)
			{
				++faction;
			}
			else
			{
				faction = factions.erase(faction);
			}
		}
	}

	// Up to 'count' missions of the factions; why there is none (the
	// ReportWhyMissionVendorEmpty reason; VENDOR_HAS_OFFERS if there is one).
	int PickVendorMissions(std::vector<MissionCreateInfo>& missions, MPlayer* player, BaseInfo* base,
		weighted_vector<unsigned int>& factions, int count)
	{
		int reason = VENDOR_HAS_OFFERS;

		missions.reserve(count);
		if (!factions.empty())
		{
			const unsigned int tries = (std::max)(20u, 2u * count);

			LoadPendingSystem(player->get_system()->get_id());
			for (unsigned int tried = 0; count != 0 && tried <= tries; ++tried)
			{
				const weighted_vector<unsigned int>::iterator faction = factions.Pick();
				weighted_vector<NpcMission>& types = base->find_faction(faction->first)->missions;
				const weighted_vector<NpcMission>::iterator mission = types.Pick();
				if (mission == types.end())
				{
					continue;
				}

				MissionCreateInfo create;
				create.name = mission->first.type;
				if (!CreateMissionCreator(create.name, create))
				{
					continue;
				}

				MissionParams params;
				params.client = player->get_client();
				params.base = base->base;
				params.faction = faction->first;
				params.difficulty = GetMissionDifficulty(player, mission->first.min_difficulty, mission->first.max_difficulty);
				if (params.difficulty == DIFFICULTY_MIN)
				{
					if (reason == VENDOR_HAS_OFFERS)
					{
						reason = VENDOR_NO_DIFFICULTY;
					}
				}
				else
				{
					const int result = create.mission->create(params, create.parms);
					if (result == 3)
					{
						reason = VENDOR_NOT_CREATED;
					}
					else if (result != 0)
					{
						reason = VENDOR_FAILED;
					}

					if (result == 0)
					{
						missions.push_back(create);
						count--;
						continue;
					}
				}

				create.mission->destroy_parms(create.parms);
				create.mission->Release();
			}

			UnloadPendingSystems();
		}

		return missions.empty() ? reason : VENDOR_HAS_OFFERS;
	}

	// Offers a mission to the player.
	void AddVendorOffer(BaseVisit* visit, MPlayer* player, const MissionCreateInfo& info)
	{
		MissionVendorOfferDescription description;
		info.mission->describe(info.parms, description);
		description.responseType = 2;
		description.offerID = player->next_offer_id();

		MissionVendorOffer offer;
		offer.handle = pub::GF::MissionVendorOfferCreate(description);
		offer.id = description.offerID;
		offer.info = info;
		visit->offers.push_back(offer);
	}
}

bool CreateNpcMission(const NpcMission& mission, MPlayer* player, unsigned int base, unsigned int faction,
	MissionCreateInfo& info)
{
	info.name = mission.type;
	const bool created = CreateMissionCreator(mission.type, info);

	MissionParams params;
	params.client = player->get_client();
	params.base = base;
	params.faction = faction;

	// A few difficulties are tried, until the creator makes the mission or
	// says it cannot.
	int result = 0;
	for (int i = 0; i < NPC_MISSION_TRIES; i++)
	{
		params.difficulty = GetMissionDifficulty(player, mission.min_difficulty, mission.max_difficulty);
		if (params.difficulty == DIFFICULTY_MIN)
		{
			return false;
		}

		result = info.mission->create(params, info.parms);
		if (result == 0 || result == 1 || result == 3)
		{
			break;
		}
	}

	return created && result == 0;
}

void LoadVendorOffers(BaseInfo* base, BaseVisit* visit, MPlayer* player)
{
	weighted_vector<unsigned int> factions;
	GetVendorFactions(base, player, factions);
	if (factions.empty())
	{
		pub::GF::ReportWhyMissionVendorEmpty(player->get_client(), static_cast<MVEmptyReason>(VENDOR_NO_FACTION));
		return;
	}

	std::vector<MissionCreateInfo> missions;
	const int count = RandomRange(base->offers.min_offers, base->offers.max_offers);
	const int reason = PickVendorMissions(missions, player, base, factions, count);
	pub::GF::ReportWhyMissionVendorEmpty(player->get_client(), static_cast<MVEmptyReason>(reason));

	for (const MissionCreateInfo& mission : missions)
	{
		AddVendorOffer(visit, player, mission);
	}
}

void ClearVendorOffers(BaseVisit* visit)
{
	for (MissionVendorOffer& offer : visit->offers)
	{
		pub::GF::MissionVendorOfferDestroy(&offer.handle);
		offer.info.mission->destroy_parms(offer.info.parms);
		offer.info.mission->Release();
	}
	visit->offers.clear();
}
