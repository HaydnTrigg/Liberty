#pragma once

#ifndef LANCER_GF_CHARACTERINFO_H
#define LANCER_GF_CHARACTERINFO_H

#include <list>
#include <map>
#include <string>
#include <vector>

#include <Core/typedefs.h>
#include <EngBase/IAnim.h>

/*
 * gf/CharacterInfo.h
 *
 * The characters of the rooms (gf/CharacterInfo.cpp):
 *  - the manager of their animation scripts: the scripts of the costumes'
 *    script directories by id, loaded into one script set archetype of
 *    DALib::Anim while they are used (counted). The costumes' default scripts
 *    are loaded at the start, the others when a character or a script asks
 *    for them; a script's requests are loaded in one go when a script
 *    sequence begins;
 *  - the placements of a room's characters and the characters made for them
 *    (gf/CharacterObject.h);
 *  - the player's character moved to a setpoint of the room, and a
 *    character's script behavior started as a script sequence.
 */

class Csys;
class CharacterObject;
class CharacterProperties;
class CostumeDescriptions;
class RoomObject;
struct CharPlaceInfo;
struct Costume;
template <class T> class OwnerVector;

// A script of the costumes' script directories.
struct CharacterScript
{
	std::string				name;
	unsigned int			id;			// CreateID(name)
	int						refs;		// loaded while it is used
	const std::string*		path;		// the directory (one of the manager's paths)
};

struct CharacterInfoManager
{
	CharacterInfoManager();
	~CharacterInfoManager();

	// A script used once more (-1: no such script; else the script set
	// archetype). By its id or name (CreateID).
	SCRIPT_SET_ARCH load_scripts(unsigned int id);
	SCRIPT_SET_ARCH load_scripts(const char* name);

	// A script used once less.
	void release_scripts(unsigned int id);
	void release_scripts(const char* name);

	void add_script(const char* name, const std::string* path);

	// The script set archetype made; the scripts of the costumes' script
	// directories added (each directory once).
	void init(const CostumeDescriptions* costumes);

	// A script to be loaded by the next load_requested_scripts.
	void request_scripts(const char* name);

	// The requested scripts used once more: those that were not used are
	// loaded, up to 256 of one directory at a time.
	void load_requested_scripts();

	// The script of an id (nullptr: none).
	CharacterScript* find(unsigned long id);

	// The directory of the name (nullptr: not added yet).
	const std::string* find_path(const char* path);

	void clear_set();

	// The directories, the scripts, the requests and the script set let go.
	void shutdown();

	std::list<std::string>						paths;		// the script directories
	std::map<unsigned long, CharacterScript>	scripts;	// by id
	std::list<CharacterScript*>					requests;
	SCRIPT_SET_ARCH								handle;		// (-1: none)
};

CharacterInfoManager* CharacterInfo_GetManager();

// (supt/Support) The manager started: the costumes' script directories.
void CharacterInfo_LoadScriptPaths();

// (supt/Support) The manager shut down: everything let go.
void CharacterInfo_Shutdown();

// (supt/Support) The costumes' default scripts loaded.
void CharacterInfo_LoadDefaultScripts();

// (supt/Support, space) Every script unused, the script set archetype made
// again.
void CharacterInfo_ResetScripts();

// A placement of a room's characters and the character placed there.
struct CharacterPlacement
{
	const CharPlaceInfo*	place;			// the room data's
	CharacterObject*		character;		// nullptr: free
};

// The placements of a room's characters (RoomObject's).
class CharacterPlacements
{
public:
	// A free placement for each of the room data's character placements
	// but those of type 3.
	void init(const OwnerVector<CharPlaceInfo>& places);

	// A character of the properties: at the free placement of its placement
	// name, or at a free placement of its type and second id - or, with
	// neither, at the room's origin (nullptr: no free placement).
	CharacterObject* create(const CharacterProperties& properties, RoomObject* room);

	// The placement's character is gone.
	void release(int index);

	int count() const
	{
		return static_cast<int>(placements.size());
	}

	std::vector<CharacterPlacement>		placements;
};

// The costume has a part or an accessory.
bool CharacterInfo_HasCostume(const Costume& costume);

// A character of the properties in the room, at the placement (nullptr: none)
// of the index (-1: none), in that frame; unplaced: true for one at no
// placement (a script's actor).
CharacterObject* CharacterInfo_Create(const CharacterProperties& properties, const CharPlaceInfo* place, int index,
	RoomObject* room, bool unplaced, const Csys& csys);

// The frame `to' seen from the frame `from'.
Csys CharacterInfo_RelativeCsys(const Csys& from, const Csys& to);

// The player's character moved to a setpoint of the room (player_trader,
// player_equip, player_ship).
void CharacterInfo_PlacePlayer(const char* name);

// A script behavior of the room started for a character: a script sequence
// of its scripts, its offer and its actors (the character, or the room's
// characters of its ids). The callback gets user and 0 when it ends.
void CharacterInfo_StartBehavior(CharacterObject* character, RoomObject* room, const CharPlaceInfo* place,
	unsigned long behavior_id, void (*callback)(uintptr_t user1, uintptr_t user2, bool aborted), uintptr_t user);

#endif // LANCER_GF_CHARACTERINFO_H
