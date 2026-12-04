#include <stdlib.h>
#include <string.h>

#include <Common/CharacterDescriptions.h>
#include <Common/FmtStr.h>
#include <Server/pub.h>

#include "BaseScripts.h"
#include "ContentInternal.h"
#include "MissionBases.h"
#include "PlayerClasses.h"

/*
 * CharacterScripts.cpp
 *
 * The behaviour of a character standing in a bar, for the player in front
 * of him: the script lines of the generic segments put together - the
 * greeting and the news of a first meeting, the lines of a meeting after
 * that, the offer (bribe, mission, rumor, knowledge) or the lines of a
 * hostile character who sends the player away - as a pub::GF character
 * behaviour.
 */

namespace
{
	// A random percentage 0 .. 100.
	unsigned int RandomPercent()
	{
		return rand() * 101 / 0x8000;
	}

	// Whether a character's fixture is a dealer's (they get no generic lines).
	bool IsDealer(const char* type)
	{
		return !_stricmp("trader", type) || !_stricmp("shipdealer", type) || !_stricmp("equipment", type);
	}

	bool IsBartender(const char* type)
	{
		return !_stricmp("bartender", type);
	}

	// The lines of the first meeting: the bartender's, and any other
	// character's but a dealer's (with the news and how his faction stands
	// to the base).
	void AddFirstMeetingScripts(CharacterBehaviorDescription& desc, const Character& character, unsigned long posture,
		const char* type)
	{
		if (IsBartender(type))
		{
			AddScript(desc, SEGMENT_W01bB, character, posture, 0);
			AddScript(desc, SEGMENT_W03bB, character, posture, 0);
			AddScript(desc, SEGMENT_W04bP, character, posture, 0);

			const bool news = RandomPercent() < 25;
			if (pub::SinglePlayer() && news)
			{
				AddScript(desc, SEGMENT_D01aN, character, posture, 0);
				AddScript(desc, SEGMENT_D02aP, character, posture, 0);
				AddScript(desc, SEGMENT_D04bB, character, posture, 0);
				AddScript(desc, SEGMENT_D05aP, character, posture, 0);
			}
			else
			{
				AddScript(desc, SEGMENT_D01aN, character, posture, 0);
				AddScript(desc, SEGMENT_D02aPm, character, posture, 0);
			}

			if (RandomPercent() < 20)
			{
				AddScript(desc, SEGMENT_W02aF, character, posture, 0);
			}
		}
		else if (!IsDealer(type))
		{
			AddScript(desc, SEGMENT_W01cG, character, posture, 0);
			AddScript(desc, SEGMENT_W04cP, character, posture, 0);

			const bool news = RandomPercent() < 25;
			if (pub::SinglePlayer() && news)
			{
				AddScript(desc, SEGMENT_D01aN, character, posture, 0);
				AddScript(desc, SEGMENT_D02aP, character, posture, 0);
				AddScript(desc, SEGMENT_D04aG, character, posture, 0);
				AddScript(desc, SEGMENT_D05aP, character, posture, 0);
			}
			else
			{
				AddScript(desc, SEGMENT_D01aN, character, posture, 0);
				AddScript(desc, SEGMENT_D02aPm, character, posture, 0);
			}

			AddScript(desc, SEGMENT_D06aG, character, posture, 0);

			const unsigned int faction = FindPlayer(character.client)->get_base()->local_faction;
			if (faction == static_cast<unsigned int>(character.affiliation))
			{
				AddScript(desc, SEGMENT_D07aG, character, posture, 0);
			}
			else
			{
				AddScript(desc, SEGMENT_D07bG, character, posture, 0);
			}
		}
	}

	// The lines of a friendly character who walks up to the player at the
	// first meeting.
	void AddApproachScripts(CharacterBehaviorDescription& desc, const Character& character, unsigned long posture)
	{
		AddScript(desc, SEGMENT_A01aG, character, posture, 0);
		AddScript(desc, SEGMENT_A02dG, character, posture, 0);
	}

	// The lines of a hostile character who sends the player away, with those
	// of one met before.
	void AddHostileScripts(CharacterBehaviorDescription& desc, const Character& character, unsigned long posture,
		int meetings)
	{
		if (meetings == 0)
		{
			AddScript(desc, SEGMENT_A01aG, character, posture, 0);
		}
		AddScript(desc, SEGMENT_A02cG, character, posture, 0);
		if (meetings != 0)
		{
			AddScript(desc, SEGMENT_A03aG, character, posture, 0);
			AddScript(desc, SEGMENT_A04aG, character, posture, 0);
		}
	}

	// The lines of a character the player has met before.
	void AddRepeatScripts(CharacterBehaviorDescription& desc, const Character& character, unsigned long posture,
		int meetings)
	{
		if (character.talk_count)
		{
			AddScript(desc, pub::SinglePlayer() ? SEGMENT_D01fG : SEGMENT_D01fGm, character, posture, 0);
			AddScript(desc, SEGMENT_D02dP, character, posture, 0);
		}
		else if (!pub::SinglePlayer())
		{
			AddScript(desc, SEGMENT_D01kGm, character, posture, 0);
			AddScript(desc, SEGMENT_D05bP, character, posture, 0);
		}
		else if (meetings > 1)
		{
			AddScript(desc, SEGMENT_D01kG, character, posture, 0);
			AddScript(desc, SEGMENT_D05bP, character, posture, 0);
		}
		else
		{
			AddScript(desc, SEGMENT_D01hG, character, posture, 0);
			AddScript(desc, SEGMENT_D02eP, character, posture, 0);
			AddScript(desc, SEGMENT_D03aN, character, posture, 0);
			AddScript(desc, SEGMENT_D05bP, character, posture, 0);
		}
	}

	// The lines of a meeting after the first one; false when the character
	// has nothing more to say (the mission he gave runs).
	bool AddMeetingScripts(CharacterBehaviorDescription& desc, const Character& character, unsigned long posture,
		int meetings)
	{
		const char* type = character.fixture;
		if (IsDealer(type))
		{
			return true;
		}

		if (IsBartender(type))
		{
			AddRepeatScripts(desc, character, posture, meetings);
			return true;
		}

		// What became of the mission he gave: 0 none, 1 it runs, 2 / 3 it is
		// over.
		MPlayer* player = FindPlayer(character.client);
		int state;
		if (!player->get_vnpc_state(player->get_base()->base, character.nickname, state))
		{
			state = 0;
		}

		if (state == 0)
		{
			AddRepeatScripts(desc, character, posture, meetings);
		}
		else if (state == 1)
		{
			AddScript(desc, SEGMENT_D01dG, character, posture, 0);
			return false;
		}
		else if (pub::SinglePlayer())
		{
			if (state == 2)
			{
				AddScript(desc, SEGMENT_D01cG, character, posture, 0);
				AddScript(desc, SEGMENT_D05bP, character, posture, 0);
			}
			else
			{
				AddScript(desc, SEGMENT_D01bG, character, posture, 0);
				AddScript(desc, SEGMENT_D02bP, character, posture, 0);
			}
		}
		return true;
	}

	// The text of a bribe: its cost and the factions it pleases.
	void DescribeBribe(FmtStr& text, const BribeOffer* bribe)
	{
		text.begin_mad_lib(bribe->text);
		text.append_rep_group(bribe->faction);
		text.append_int(bribe->cost);
		// (The shipped loop read the faction name before it tested the
		// index, one element past the array at the end.)
		for (unsigned int i = 0; i < 3 && bribe->faction_names[i] != static_cast<unsigned int>(-1); i++)
		{
			text.append_rep_group(bribe->faction_names[i]);
		}
		text.end_mad_lib();
	}

	// The text of a knowledge offer and of its price.
	void DescribeKnowledge(CharacterBehaviorDescription& desc, const KnowRecord* know)
	{
		desc.text2.begin_mad_lib(0x3EFE);
		desc.text2.append_string(know->knowledge);
		desc.text2.end_mad_lib();

		// As shipped: rand() / 0x8000 is always 0, the price text is always
		// 0x3EFD.
		desc.text1.begin_mad_lib(rand() / 0x8000 + 0x3EFD);
		desc.text1.append_string(know->text);
		desc.text1.append_int(know->cost);
		desc.text1.end_mad_lib();
	}

	void AddBribeScripts(const Character& character, CharacterBehaviorDescription& desc, unsigned long posture)
	{
		AddScript(desc, SEGMENT_F01fG, character, posture, 0);
		AddScript(desc, SEGMENT_F02aP, character, posture, 0);
		AddScript(desc, SEGMENT_C01aR, character, posture, 1);
		AddScript(desc, SEGMENT_F07aP, character, posture, 2);
		AddScript(desc, SEGMENT_F07cP, character, posture, 3);

		const BribeOffer* bribe = character.offer.bribe;
		int cash;
		pub::Player::InspectCash(character.client, cash);
		// The player cannot pay, or may.
		const bool poor = static_cast<unsigned int>(cash) < bribe->cost;
		AddScript(desc, poor ? SEGMENT_F08dR : SEGMENT_F10aR, character, posture, 2);
		AddScript(desc, pub::SinglePlayer() ? SEGMENT_F10bR : SEGMENT_F10bRm, character, posture, 3);
		DescribeBribe(desc.text1, bribe);
	}

	void AddKnowledgeScripts(const Character& character, CharacterBehaviorDescription& desc, unsigned long posture)
	{
		AddScript(desc, IsBartender(character.fixture) ? SEGMENT_F01bB : SEGMENT_F01eG, character, posture, 0);
		AddScript(desc, SEGMENT_F02aP, character, posture, 0);

		const KnowRecord* know = character.offer.know;
		switch (know->level)
		{
		case 0:
		case 1:
			AddScript(desc, SEGMENT_F03aR, character, posture, 0);
			break;
		case 2:
			AddScript(desc, SEGMENT_F03bR, character, posture, 0);
			break;
		case 3:
			AddScript(desc, SEGMENT_F03cR, character, posture, 0);
			break;
		}
		AddScript(desc, SEGMENT_C01aR, character, posture, 1);

		int cash;
		pub::Player::InspectCash(character.client, cash);
		if (static_cast<unsigned int>(cash) < know->cost)
		{
			AddScript(desc, SEGMENT_F08dR, character, posture, 2);
		}
		else
		{
			AddScript(desc, SEGMENT_C01aR, character, posture, 4);
			AddScript(desc, SEGMENT_F09bP, character, posture, 2);
			AddScript(desc, SEGMENT_F10aR, character, posture, 2);
		}
		AddScript(desc, SEGMENT_F07bP, character, posture, 3);
		AddScript(desc, pub::SinglePlayer() ? SEGMENT_F10bR : SEGMENT_F10bRm, character, posture, 3);
		DescribeKnowledge(desc, know);
	}

	void AddRumorScripts(const Character& character, CharacterBehaviorDescription& desc, unsigned long posture)
	{
		AddScript(desc, IsBartender(character.fixture) ? SEGMENT_F01aB : SEGMENT_F01dG, character, posture, 0);
		AddScript(desc, SEGMENT_F02aP, character, posture, 0);
		AddScript(desc, SEGMENT_F08bR, character, posture, 0);
		AddScript(desc, SEGMENT_C01aR, character, posture, 1);
		AddScript(desc, SEGMENT_F09bP, character, posture, 0);
		AddScript(desc, SEGMENT_F10aR, character, posture, 0);

		// The rumor's texts up to the first 0.
		const RumorRecord* rumor = character.offer.rumor;
		desc.text2.begin_mad_lib(rumor->texts[0]);
		for (const unsigned int* text = &rumor->texts[1]; *text; text++)
		{
			desc.text2.append_string(*text);
		}
		desc.text2.end_mad_lib();
	}

	// The lines of what the character offers ('met': the player has met him
	// before); the kind of the offer goes into the description.
	void AddOfferScripts(const Character& character, CharacterBehaviorDescription& desc, unsigned long posture,
		MPlayer* player, bool met, int offer)
	{
		switch (offer)
		{
		case Offer::MISSION:
			AddMissionScripts(character, desc, posture, player);
			break;

		case Offer::BRIBE:
			AddBribeScripts(character, desc, posture);
			desc.offerType = 1;
			break;

		case Offer::KNOWLEDGE:
			AddKnowledgeScripts(character, desc, posture);
			desc.offerType = 4;
			break;

		case Offer::RUMOR:
			AddRumorScripts(character, desc, posture);
			desc.offerType = 2;
			break;

		default:
		{
			const char* type = character.fixture;
			if (IsBartender(type))
			{
				AddScript(desc, SEGMENT_A02eB, character, posture, 0);
			}
			else if (!IsDealer(type))
			{
				if (!met)
				{
					AddScript(desc, SEGMENT_A01aG, character, posture, 0);
				}
				AddScript(desc, SEGMENT_A02aG, character, posture, 0);
			}
			break;
		}
		}
	}

	// The behaviour of the lines (-1: none).
	unsigned long CreateBehavior(CharacterBehaviorDescription& desc)
	{
		if (desc.numStrings == 0)
		{
			return static_cast<unsigned long>(-1);
		}
		return pub::GF::CharacterBehaviorCreate(desc);
	}

	// The script behaviour of a character for the player he stands in front
	// of.
	unsigned long CreateCharacterScript(const Character& character)
	{
		const char* type = character.fixture;

		CharacterBehaviorDescription desc;
		desc.location = character.location;
		desc.autoplay = false;
		desc.skippable = true;
		desc.bindCharacter = true;
		desc.placeEntities = false;
		desc.numCharacters = 0;
		desc.relocateLocation = 0;
		desc.startRoom = 0;
		desc.offerType = IsDealer(type) ? 2 : 0;
		desc.user = character.handle;
		desc.responseType = 1;
		desc.client = character.client;

		MPlayer* player = FindPlayer(character.client);

		unsigned long posture;
		pub::GF::GetCharacterPlacementPosture(character.location, character.placement, posture);

		const int meetings = player->get_meeting_count(player->get_base()->base, character.nickname.id);

		float reputation;
		pub::Reputation::GetReputation(player->get_rep(), character.affiliation, reputation);
		const bool friendly = reputation >= 0.0f;
		const int offer = character.offer.type;

		if (meetings == 0)
		{
			AddFirstMeetingScripts(desc, character, posture, type);
		}

		bool silent = false;
		if (friendly)
		{
			if (meetings != 0)
			{
				silent = !AddMeetingScripts(desc, character, posture, meetings);
			}
			else if (offer != Offer::NONE && RandomPercent() < 20 && !IsDealer(type) && !IsBartender(type))
			{
				AddApproachScripts(desc, character, posture);
			}
			if (!silent)
			{
				AddOfferScripts(character, desc, posture, player, meetings != 0, offer);
			}
		}
		else if (!IsDealer(type) && !IsBartender(type))
		{
			AddHostileScripts(desc, character, posture, meetings);
		}
		else
		{
			if (meetings != 0)
			{
				silent = !AddMeetingScripts(desc, character, posture, meetings);
			}
			if (!silent)
			{
				AddOfferScripts(character, desc, posture, player, meetings != 0, offer);
			}
		}

		return CreateBehavior(desc);
	}
}

void AddScript(CharacterBehaviorDescription& desc, int segment, const Character& character, unsigned long posture,
	int type)
{
	AddScriptString(desc, GetGenericScript(segment, character.gender, posture, character.voice), type);
}

void StartCharacterScript(std::list<Character>::iterator character)
{
	if (character->placement != -1)
	{
		character->set_behavior(CreateCharacterScript(*character));
	}
}
