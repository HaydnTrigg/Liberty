#pragma once

#ifndef SCRIPTBEHAVIOR_H
#define SCRIPTBEHAVIOR_H

#include <string>

#include "Common.h"
#include "FmtStr.h"

/*
 * ScriptBehavior.h
 *
 * A scripted behaviour of characters in a base, as the server keeps it and
 * sends it to the clients (FLPACKET_SERVER_GFSCRIPTBEHAVIOR): its key, its
 * room, the characters and fixtures it uses and the script lines. init
 * copies the content's description. A behaviour can name the room a player
 * lands in.
 */

struct CharacterBehaviorDescription;

class COMMON_DEC ScriptBehavior
{
public:
	unsigned long get_key() const
	{
		return id;
	}

	void init(const CharacterBehaviorDescription& description);

	unsigned long id = static_cast<unsigned long>(-1);	// the key (-1 until assigned)
	unsigned int room = 0;					// the description's location
	bool placeEntities = true;				// the entities go to their positions in the scripts
	bool autoplay = false;					// starts by itself when the player enters the room
	bool skippable = true;					// false: the story cursor
	unsigned int relocateLocation = 0;		// where the player goes when the scripts end (0: stays)
	unsigned int startRoom = 0;
	bool bindCharacter = true;				// true: the character clicked plays the scripts, false: the characters by their fixtures
	unsigned int characters[32] = {};		// the character handles
	std::string fixtures[32];
	int numCharacters = 0;
	std::string strings[32];				// the script lines
	int stringTypes[32] = {};
	int numStrings = 0;
	int offerType = 0;						// the offer (the cursor: 0 blowoff, 1 bribe, 2 rumor, 3 mission, 4 info, 5 story)
	unsigned int user = 0;
	int responseType = 0;					// the type of the player's MissionResponse (1: a character's offer, user its handle)
	FmtStr text1;
	FmtStr text2;
	unsigned int rtc = 0;					// the RTC the server is told of when the scripts end (IServer::RTCDone)
};

#endif // SCRIPTBEHAVIOR_H
