#pragma once

#ifndef BASECLASSES_H
#define BASECLASSES_H

#include <list>
#include <map>
#include <vector>

#include "MissionBases.h"

/*
 * BaseClasses.h
 *
 * The content objects of the bases that CreateInstance makes ("BasePop",
 * "BaseSupport") and what a player has while he is in a base. They hold the
 * characters and mission offers of the mission bases (MissionBases.h) by
 * value.
 */

// The bar population: when a player enters a room
// (CONTROLLER_MSG_LOCATION_ENTER) the free NPC placements are filled with NPCs
// of the base's factions (up to the room's character density), when he leaves
// it (CONTROLLER_MSG_LOCATION_EXIT) they are released.
// One instance (the constructor breaks into the debugger on a second one).
class BasePop : public IDLL
{
public:
	typedef std::vector<std::list<Character>::iterator> CharacterList;

	BasePop(unsigned int id);

	static const char NAME[];

	void handle_message(int message, const void* data) override;

	// Whether characters stand in a room for the player.
	static bool has_characters(unsigned int client);

	static BasePop* instance;

	unsigned int id;
	std::map<unsigned int, CharacterList> characters;	// by client
};

// A mission the mission vendor of a base offers a player: the handle of
// pub::GF::MissionVendorOfferCreate, the player's offer number and the
// mission's creation info.
struct MissionVendorOffer
{
	unsigned long handle;
	unsigned int id;						// what the player's MissionResponse (CONTROLLER_MSG_MISSION_RESPONSE) names
	MissionCreateInfo info;
};

// What a player has while he is in a base: the news broadcasts made for him
// and the mission vendor's offers.
struct BaseVisit
{
	std::vector<unsigned long> news;		// pub::GF::NewsBroadcastCreate
	std::list<MissionVendorOffer> offers;
};

// The players in the bases: on CONTROLLER_MSG_BASE_ENTER a player gets the
// news of the base and the mission vendor's offers (kept in 'players' until
// CONTROLLER_MSG_BASE_EXIT), the bar characters answer his selection
// (CONTROLLER_MSG_GF_OBJ_SELECTED), the mission vendor his response
// (CONTROLLER_MSG_MISSION_RESPONSE). Loads scripts\gcs\genericScripts.ini
// while it lives.
class BaseSupport : public IDLL
{
public:
	BaseSupport(const unsigned int& id);
	virtual ~BaseSupport();

	static const char NAME[];

	void handle_message(int message, const void* data) override;

	// What each player in a base has, by client.
	static std::map<unsigned int, BaseVisit> players;

	unsigned int id;
};

// The mission vendor's offers for a player who enters a base
// (pub::GF::ReportWhyMissionVendorEmpty when there are none), and their
// removal.
void LoadVendorOffers(BaseInfo* base, BaseVisit* visit, MPlayer* player);
void ClearVendorOffers(BaseVisit* visit);

#endif // BASECLASSES_H
