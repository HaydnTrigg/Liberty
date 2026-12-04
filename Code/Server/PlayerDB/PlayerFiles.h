#pragma once

#ifndef PLAYERFILES_H
#define PLAYERFILES_H

#include <stddef.h>
#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>

#include <string>
#include <vector>

#include <Common/ISave.h>

#include "ServerInternal.h"

/*
 * PlayerFiles.h
 *
 * What the parts of the player database share: where the accounts live and
 * how their files are named, the save game reader and writer, and the
 * multiplayer server's cheat report.
 *
 * The accounts are folders of the user data path. A multiplayer server keeps
 * them in Accts\MultiPlayer, one folder per account named after a checksum of
 * the account name ("xx-xxxxxxxx": its length and checksum), holding the
 * account name (scrambled, "name"), the flag files "banned" and "admin", the
 * password (scrambled, "password") and one file per character, named the
 * same way after the character's name. Single player keeps Accts\<account>
 * with the save games, Restart.fl (a new game) and AutoSave.fl.
 *
 * Save games are INI text. The shipped server scrambled them ("FLS1" files);
 * this one writes them as plain text and still reads the scrambled ones.
 */

class CAccount;
class INI_Reader;
struct PlayerData;

//-----------------------------------------------------------------------------
// Login
//-----------------------------------------------------------------------------

// The answers to a login (FLPACKET_LOGINRESPONSE).
enum LoginResult : unsigned char
{
	LOGIN_BANNED = 0,
	LOGIN_IN_USE = 1,			// the account is logged in already
	LOGIN_REJECTED = 2,			// no such account, or its name does not match
	LOGIN_OK = 3,
	LOGIN_NO_FOLDER = 6,		// the account has no folder (nothing to read)
	LOGIN_LOCKED = 7,
};

// The most characters an account of a multiplayer server may have.
const unsigned int MAX_CHARACTERS = 5;

// The most money a player can have.
const int MAX_MONEY = 999999999;

// What a ship and an item that is not a commodity are worth of their price
// (the assets of a player).
const float SHIP_VALUE = 0.8f;
const float CARGO_VALUE = 0.3f;

// The name of a new character. (The field need not be terminated when the
// name fills it.)
inline std::wstring NewCharacterName(const SCreateCharacterInfo& info)
{
	const wchar_t* name = AsWide(info.name);
	return std::wstring(name, wcsnlen(name, _countof(info.name)));
}

//-----------------------------------------------------------------------------
// The files of the accounts (PlayerFiles.cpp)
//-----------------------------------------------------------------------------

// The file names of a single player account's new game and auto save (the
// extension is FILE_EXTENSION).
extern const char RESTART_NAME[];
extern const char AUTOSAVE_NAME[];
extern const char FILE_EXTENSION[];

// The string resource that describes the auto save.
const unsigned int AUTOSAVE_STRID = 1628;

// The key the account's "name" file is scrambled with.
extern const wchar_t NAME_KEY[];

// _makepath without a drive; the path may be built in place of its folder
// (path == dir).
void MakePath(char* path, const char* dir, const char* name, const char* ext);

// What ListFolder lists.
enum ListKind
{
	LIST_ALL,					// every entry that matches
	LIST_FOLDERS,				// the folders, without "." and ".."
	LIST_FILES,					// the files, without names that start with "."
};

// The names of the entries of a folder that match a pattern (name and
// extension, as _makepath takes them).
std::vector<std::string> ListFolder(const char* folder, const char* name, const char* ext, ListKind kind);

// The folder of the accounts (a static buffer).
const char* GetAccountsPath();

// The file or folder name of an account or character name: its length and
// checksum ("xx-xxxxxxxx").
void EncodeName(char* encoded, const wchar_t* name);

// The folder of an account (multiplayer: the encoded name; single player:
// the name itself).
void GetAccountPath(char* path, const wchar_t* account);

// The file of a character, in the folder 'file' holds when it is called
// (empty: the bare file name "xx-xxxxxxxx.fl").
void GetCharacterFile(char* file, const wchar_t* character);

// Scrambles a text with a key; the number of characters written (no
// terminator). Unscramble reverses it for a known number of characters.
int Scramble(wchar_t* scrambled, const wchar_t* text, const wchar_t* key);
void Unscramble(wchar_t* text, const wchar_t* scrambled, size_t count, const wchar_t* key);

// The hex form a save game keeps names and descriptions in (four digits per
// character), and back.
std::string TextToHex(const wchar_t* text);
std::wstring HexToText(const char* hex);

//-----------------------------------------------------------------------------
// Save games (PlayerFiles.cpp)
//-----------------------------------------------------------------------------

// A save game read into memory: a plain INI text, or a scrambled ("FLS1")
// file of the shipped server.
class SaveGameReader
{
public:
	// False if the file cannot be read or is of the old binary kind ("FLSG").
	bool open(const char* path);

	const char* text() const
	{
		return data.c_str();
	}

	unsigned int size() const
	{
		return static_cast<unsigned int>(data.size());
	}

private:
	std::string data;
};

/*
 * Writes a save game as INI text. The controllers (Content.dll) get the file
 * through the save messages and write their part into it with fprintf.
 * Reputation and the game time write through ISave.
 */
class SaveGameWriter : public ISave
{
public:
	SaveGameWriter() = default;
	SaveGameWriter(const SaveGameWriter&) = delete;
	SaveGameWriter& operator=(const SaveGameWriter&) = delete;
	virtual ~SaveGameWriter();

	// Creates the file ("w+t"); false if it cannot.
	bool open(const char* path);
	void close();

	// The file, as the controllers get it.
	FILE* file() const
	{
		return stream;
	}

	// An error happened while writing.
	bool failed() const;

	// Text and data as they are.
	void write_text(const char* text);
	void write_data(const void* data, size_t size);

	// ISave
	void* get_handle() override;
	void write_header(const char* name) override;
	void write_float(const char* key, float value) override;
	void write_uint(const char* key, unsigned int value) override;
	void write_int(const char* key, int value) override;
	void write_string(const char* key, const char* value) override;
	void write_line(const char* text) override;

private:
	FILE* stream = nullptr;
};

//-----------------------------------------------------------------------------
// Cheats (CheatChecks.cpp)
//-----------------------------------------------------------------------------

// The cheats the save game writer looks for (a player on a base).
enum CheatReason
{
	CHEAT_NONE = 0,
	CHEAT_ASSETS = 1,			// worth more than the player earned
	CHEAT_NOT_SOLD = 2,			// a ship or equipment the base does not sell
	CHEAT_CLASS = 3,			// equipment of a better class than the ship takes
	CHEAT_OVERLOADED = 4,		// more cargo than the hold takes
};

// Reads the text a cheater's report starts with (CheatMessage.txt next to
// the executable, multiplayer only).
void LoadCheatMessage();

// The cheat a player on a base is caught at (CHEAT_NONE: none).
CheatReason FindCheat(PlayerData& player);

#endif // PLAYERFILES_H
