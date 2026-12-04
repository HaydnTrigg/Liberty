#include <algorithm>

#include "CharacterDescriptions.h"
#include "CharacterProperties.h"
#include "Common.h"
#include "ID_String.h"
#include "ScriptBehavior.h"

/*
 * ScriptBehavior.cpp
 *
 * The characters of a base and the scripts they play, as the server
 * describes them for the client (init). init keeps the counts of a script to
 * its 32 entries.
 */

// The location id of open space (the player is not in a base).
ID_String SpaceflightLocationID("Spaceflight");

//-----------------------------------------------------------------------------
// CharacterProperties
//-----------------------------------------------------------------------------

void CharacterProperties::init(const CharacterDescription& description)
{
	id = 0;
	client = 0;
	room = description.location;
	individualName = description.individualName;
	affiliation = description.affiliation;
	name.clear();
	placement = description.placementName != nullptr ? description.placementName : "";
	occupancy = 0;
	posture = 0;
	costume = description.costume;
	script = description.posture != nullptr ? description.posture : "";
	behavior = description.behavior;
	voice = description.voice;
}

//-----------------------------------------------------------------------------
// ScriptBehavior
//-----------------------------------------------------------------------------

void ScriptBehavior::init(const CharacterBehaviorDescription& description)
{
	id = static_cast<unsigned long>(-1);
	room = description.location;
	placeEntities = description.placeEntities;
	autoplay = description.autoplay;
	skippable = description.skippable;
	relocateLocation = description.relocateLocation;
	startRoom = description.startRoom;
	bindCharacter = description.bindCharacter;
	numCharacters = (std::min)(description.numCharacters, 32);
	for (int i = 0; i < numCharacters; i++)
	{
		characters[i] = description.characters[i];
		fixtures[i] = description.fixtures[i] != nullptr ? description.fixtures[i] : "";
	}
	numStrings = (std::min)(description.numStrings, 32);
	for (int i = 0; i < numStrings; i++)
	{
		strings[i] = description.strings[i] != nullptr ? description.strings[i] : "";
		stringTypes[i] = description.stringTypes[i];
	}
	offerType = description.offerType;
	user = description.user;
	responseType = description.responseType;
	text1 = description.text1;
	text2 = description.text2;
	rtc = description.rtc;
}
