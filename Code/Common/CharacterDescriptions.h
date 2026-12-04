#pragma once

#ifndef CHARACTERDESCRIPTIONS_H
#define CHARACTERDESCRIPTIONS_H

#include "Common.h"
#include "Costume.h"
#include "FmtStr.h"

/*
 * CharacterDescriptions.h
 *
 * What the content describes the records of a base with (Server.dll's
 * pub::GF functions pass them on): the init of CharacterProperties,
 * ScriptBehavior, MissionVendorProperties, NewsBroadcastProperties and
 * AmbientScriptProperties reads them. The last member, the client the record
 * is meant for (0: every client), is read by the server only.
 */

// A character standing in a base.
struct CharacterDescription
{
	CharacterDescription() : individualName(0), affiliation(static_cast<unsigned int>(-1)), posture(nullptr),
		behavior(-1), placementName(nullptr), voice(0), client(0)
	{
	}

	unsigned int location;
	Costume costume;
	int individualName;
	unsigned int affiliation;
	const char* posture;					// the posture's name
	int behavior;							// the script behaviour (-1: none)
	const char* placementName;
	unsigned int voice;
	unsigned int client;
};

// The script a base character plays: the characters and fixtures it uses
// and the script lines.
struct CharacterBehaviorDescription
{
	CharacterBehaviorDescription()
	{
		clear();
	}

	// Empties the script lines and the texts; the characters and fixtures
	// are left as they are (only their count is cleared).
	void clear()
	{
		location = 0;
		placeEntities = true;
		autoplay = false;
		skippable = true;
		relocateLocation = 0;
		startRoom = 0;
		bindCharacter = true;
		numCharacters = 0;
		for (int i = 0; i < 32; i++)
		{
			strings[i] = nullptr;
			stringTypes[i] = 0;
		}
		numStrings = 0;
		offerType = 0;
		user = 0;
		responseType = 0;
		text1.clear();
		text2.clear();
		rtc = 0;
		client = 0;
	}

	// Adds a script line. (There is no room check.)
	void add_string(const char* text, int type)
	{
		strings[numStrings] = text;
		stringTypes[numStrings++] = type;
	}

	unsigned int location;
	bool placeEntities;
	bool autoplay;
	bool skippable;
	int relocateLocation;					// where the player goes when the scripts end (0: stays)
	unsigned int startRoom;
	bool bindCharacter;						// true: the character clicked plays the scripts, false: the characters by their fixtures
	unsigned int characters[32];			// the character handles
	const char* fixtures[32];
	int numCharacters;
	const char* strings[32];
	int stringTypes[32];
	int numStrings;
	int offerType;							// 0 blowoff, 1 bribe, 2 rumor, 3 mission, 4 info, 5 story
	unsigned int user;
	int responseType;						// the type of the player's MissionResponse (1: a character's offer, user its handle)
	FmtStr text1;
	FmtStr text2;
	unsigned int rtc;						// the RTC the server is told of when the scripts end
	unsigned int client;
};

// A mission a mission vendor offers.
struct MissionVendorOfferDescription
{
	MissionVendorOfferDescription()
	{
		clear();
	}

	// Empties the texts and zeroes everything else.
	void clear()
	{
		base = 0;
		offerID = 0;
		responseType = 0;
		type = 0;
		text0.clear();
		text1.clear();
		text2.clear();
		reward = 0;
		client = 0;
	}

	unsigned int base;
	unsigned int offerID;					// the player's offer number (MissionResponseMessage::id)
	unsigned int responseType;				// the type of the player's MissionResponse (2: the mission vendor)
	int type;								// the mission type, 1 - 6
	FmtStr text0;
	FmtStr text1;
	FmtStr text2;
	unsigned int reward;					// the credits (0: none)
	unsigned int client;
};

// A news item of a base.
struct NewsBroadcastDescription
{
	NewsBroadcastDescription()
	{
		clear();
	}

	// Empties the texts and zeroes everything else.
	void clear()
	{
		base = 0;
		breaking = false;
		autoselect = false;
		icon = 0;
		category.clear();
		headline.clear();
		text.clear();
		logo = nullptr;
		audio = nullptr;
		client = 0;
	}

	unsigned int base;
	bool breaking;
	bool autoselect;
	int icon;								// critical 1, world 2, mission 3, system 4, faction 5, universe 6
	FmtStr category;
	FmtStr headline;
	FmtStr text;							// a mad lib with its strings
	const char* logo;
	const char* audio;						// the nickname CreateID makes the properties' id of
	unsigned int client;
};

// An ambient script of a room.
struct AmbientScriptDescription
{
	AmbientScriptDescription() : type(1), client(0)
	{
	}

	unsigned int room;
	unsigned int type;						// 1 ambient, 2 traffic, 3 once
	bool loop;
	const char* name;
	unsigned int client;
};

#endif // CHARACTERDESCRIPTIONS_H
