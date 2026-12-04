#pragma once

#ifndef CHARACTERPROPERTIES_H
#define CHARACTERPROPERTIES_H

#include <string>

#include "Common.h"
#include "Costume.h"

/*
 * CharacterProperties.h
 *
 * A character standing in a room of a base (a player or an NPC), as the
 * server keeps it and sends it to the clients in the room
 * (FLPACKET_SERVER_GFUPDATECHAR): its room and placement, name, costume,
 * posture and behaviour. init copies the content's description.
 */

struct CharacterDescription;

class COMMON_DEC CharacterProperties
{
public:
	unsigned long get_key() const
	{
		return id;
	}

	void init(const CharacterDescription& description);

	unsigned long id = 0;					// the key
	unsigned int client = 0;				// the player whose character it is (0: an NPC)
	unsigned int room = 0;
	unsigned int individualName = 0;		// the description's individual name (ids)
	int affiliation = -1;					// the description's affiliation
	std::wstring name;
	std::string placement;					// the character placement of the room it stands at (empty: none)
	int occupancy = 0;						// the placement occupancy it takes (1: a player, 0: an NPC)
	int posture = 0;						// the posture of its placement (-1: none)
	Costume costume;
	std::string script;						// the posture's name (empty: none)
	int behavior = -1;						// -1: none
	unsigned int voice = 0;
};

#endif // CHARACTERPROPERTIES_H
