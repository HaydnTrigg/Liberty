#pragma once

#ifndef REPUTATION_H
#define REPUTATION_H

#include <map>

#include "Common.h"
#include "TString.h"

/*
 * Reputation.h
 *
 * The reputation database of Common.dll: factions (groups) and the
 * reputation instances ("vibes") of ships and players with their attitudes
 * towards the groups and towards other vibes. Functions that return an int
 * return 0 on success.
 */

class INI_Reader;
struct FmtStr;
struct ISave;

namespace Reputation
{
	// The range of feelings and attitudes, and the feelings of no relation.
	const float MIN_REPUTATION = -1.0f;
	const float MAX_REPUTATION = 1.0f;
	const float NEUTRAL_REPUTATION = 0.0f;

	// The attitudes at which another is hostile (this or less) and friendly
	// (this or more).
	const float HOSTILE_REPUTATION = -0.6f;
	const float FRIENDLY_REPUTATION = 0.6f;

	// One feeling of a vibe or a character towards a group.
	struct Relation
	{
		unsigned int group;
		float feelings;
	};

	// What enumerate calls for every group, in the order of the group ids,
	// until it returns false.
	struct RepGroupCB
	{
		virtual bool process(const unsigned int& group) = 0;
	};

	namespace Vibe
	{
		COMMON_DEC int AdjustAttitude(const int& from, const int& to, float attitude);
		COMMON_DEC int Alloc(const int& id);
		COMMON_DEC int AttitudeTowards(const int& from, const int& to, float& attitude);
		COMMON_DEC int AttitudeTowardsSymmetrical(const int& from, const int& to, float& attitude, float& back);
		COMMON_DEC unsigned int Count();
		COMMON_DEC int EnsureExists(const int& id);
		COMMON_DEC int Free(const int& id);
		COMMON_DEC void FreeDynamic();
		COMMON_DEC int Get(const int& id, unsigned int& affiliation, unsigned int& rank, unsigned char& count,
			Relation* const relations, FmtStr& firstName, FmtStr& secondName, const unsigned short*& name);
		COMMON_DEC int GetAffiliation(const int& id, unsigned int& affiliation, bool notPlayer);

		// The client a player's vibe belongs to.
		COMMON_DEC unsigned int GetClientID(int id);

		COMMON_DEC int GetGroupFeelingsTowards(const int& id, const unsigned int& group, float& feelings);
		COMMON_DEC int GetInfocard(const int& id, unsigned int& infoCard);
		COMMON_DEC int GetName(const int& id, FmtStr& firstName, FmtStr& secondName, const unsigned short*& name);
		COMMON_DEC int GetRank(const int& id, unsigned int& rank);
		COMMON_DEC int Set(const int& id, unsigned int affiliation, unsigned int rank, unsigned char count,
			const Relation* const relations, const FmtStr& firstName, const FmtStr& secondName, const unsigned short* name);
		COMMON_DEC int SetAffiliation(const int& id, unsigned int affiliation, bool notify);
		COMMON_DEC int SetAttitudeTowardsPlayer(int id, float attitude);
		COMMON_DEC int SetClientID(int id, unsigned int client);
		COMMON_DEC int SetGroupFeelingsTowards(const int& id, const unsigned int& group, float feelings);
		COMMON_DEC int SetInfocard(const int& id, unsigned int infoCard);
		COMMON_DEC int SetName(const int& id, const FmtStr& firstName, const FmtStr& secondName, const unsigned short* name);
		COMMON_DEC int SetRank(const int& id, unsigned int rank);
		COMMON_DEC bool Verify(int id);
	}

	// The feelings of the groups from a save game, and forgotten.
	COMMON_DEC void FreeFeelings();

	// The players whose affiliation changed (client id -> group).
	COMMON_DEC std::map<unsigned int, unsigned int>* GetChangedAffiliationClientMap();

	COMMON_DEC bool IsStoryFaction(unsigned int group);
	COMMON_DEC void LoadFeelings(INI_Reader& ini);
	COMMON_DEC void Save(ISave* save);
	COMMON_DEC void Shutdown();
	COMMON_DEC bool Startup(const char* file);

	// The groups: how they feel about each other, the id of a nickname and
	// back, the names (string resources).
	COMMON_DEC int affect_relation(const unsigned int& from, const unsigned int& to, float change);
	COMMON_DEC void enumerate(RepGroupCB* callback);
	COMMON_DEC int get_feelings_towards(unsigned int from, unsigned int to, float& feelings);
	COMMON_DEC unsigned int get_id(const TString<16>& nickname);
	COMMON_DEC unsigned int get_info_card(unsigned int id);
	COMMON_DEC unsigned int get_name(unsigned int id);
	COMMON_DEC int get_nickname(TString<16>& nickname, const unsigned int& id);
	COMMON_DEC unsigned int get_short_name(unsigned int id);
	COMMON_DEC unsigned int group_count();
	COMMON_DEC void set(const TString<16>& nickname, Relation* const relations, unsigned int count);
}

#endif // REPUTATION_H
