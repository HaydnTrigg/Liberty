#pragma once

#ifndef PLAYERDB_H
#define PLAYERDB_H

#include <list>
#include <map>
#include <string>

#include <Common/CPlayerAccount.h>

#include "CiString.h"
#include "PlayerData.h"
#include "Server.h"

/*
 * PlayerDB.h
 *
 * The player database (the global Players): one PlayerData per client
 * (client id = index + 1), the accounts of the multiplayer server
 * (Accts\MultiPlayer, by name and by character file), the server's own
 * signature and the message of the day.
 *
 * Account and character names are case-insensitive strings
 * (<Server/CiString.h>).
 */

class CAccount;
struct SLoginInfo;
struct SCreateCharacterInfo;

class SERVER_DEC PlayerDB
{
public:
	PlayerDB();
	~PlayerDB();

	void init(unsigned int max_players, bool create_accounts, bool multiple_characters);
	void free();
	void cleanup(unsigned int client);

	// Logs a client in (a result of the login packet) and out.
	unsigned char login(const SLoginInfo& info, unsigned int client);
	void logout(unsigned int client);
	void logout_all();

	bool create_new_character(const SCreateCharacterInfo& info, unsigned int client);
	bool create_restart_file(const char* file);

	// The slot of a client.
	PlayerData& operator[](const unsigned int& client)
	{
		return data[to_index(client)];
	}

	// Whether a client is logged in.
	bool is_valid(const unsigned int& client)
	{
		if (client == 0)
		{
			return false;
		}
		const unsigned int index = to_index(client);
		if (index >= maxPlayers)
		{
			return false;
		}
		if (data[index].client == 0)
		{
			return false;
		}
		return true;
	}

	// Whether a client is logged in and flies this ship.
	bool is_valid_ship_owner(const unsigned int& client, const unsigned int& ship)
	{
		if (is_valid(client))
		{
			if ((*this)[client].ship != ship)
			{
				return false;
			}
			return true;
		}
		return false;
	}

	// The next slot after 'player' with a client (from the first with null);
	// null at the end.
	PlayerData* traverse_active(PlayerData* player) const;

	unsigned int GetMaxPlayerCount()
	{
		return maxPlayers;
	}

	unsigned int GetServerID()
	{
		return serverID;
	}

	const char* GetServerSig()
	{
		return serverAccount.GetAccountNameSigChar();
	}

	std::wstring& GetMOTD()
	{
		return motd;
	}

	void SetMOTD(std::wstring& text);

	const unsigned short* GetActiveCharacterName(unsigned int client) const;
	unsigned int CountPlayersInSystem(int system);
	unsigned int GetGroupID(unsigned int client);
	void SendGroupID(unsigned int client, unsigned int group);
	void SendSystemID(unsigned int client, unsigned int system);

	// The files of the server's users (the accounts, the server's settings).
	bool MakeLocalUserPath(char* path, const char* file_name);
	void BuildLocalUserDir();

	// The accounts.
	bool CreateAccount(ci_wstring& name);
	void DeleteAccount(ci_wstring& name);
	CAccount* FindAccountFromName(ci_wstring& name);
	CAccount* FindAccountFromClientID(unsigned int client);
	CAccount* FindAccountFromCharacterName(ci_wstring& character);
	CAccount* FindAccountFromCharacterID(ci_string& file_name);
	bool GetCharactersForAccount(ci_wstring& name, std::list<ci_wstring>& characters);
	bool SetAccountPassword(ci_wstring& name, ci_wstring& password);
	bool GetAccountAdminRights(ci_wstring& name);
	bool SetAccountAdminRights(ci_wstring& name, bool admin);
	bool GetAccountBanned(ci_wstring& name);
	bool BanAccount(ci_wstring& name, bool ban);
	void LockAccountAccess(ci_wstring& name);
	void UnlockAccountAccess(ci_wstring& name);
	bool DeleteCharacterFromName(ci_wstring& character);
	void DeleteCharacterFromID(ci_string& file_name);
	void ReadCharacterName(const char* file, ci_wstring& name);

private:
	int create_account(const SLoginInfo& info);
	unsigned char load_user_data(const SLoginInfo& info, unsigned int client);

	unsigned int to_index(unsigned int client)
	{
		return client - 1;
	}

public:
	PlayerData* data;						// maxPlayers slots
	unsigned int maxPlayers;
	unsigned int serverID;					// random, kept in Accts\MultiPlayer\accounts.cfg
	bool createAccounts;					// make unknown accounts at login
	bool multipleCharacters;				// an account may log in on several clients, each playing another character
	CPlayerAccount serverAccount;			// the server's signature
	PlayerData* dataEnd;					// data + maxPlayers
	std::wstring motd;						// the message of the day
	std::map<ci_string, CAccount*> characters;	// character file -> account
	std::map<ci_wstring, CAccount*> accounts;	// account name -> account (owned)
};

SERVER_DEC extern PlayerDB Players;

#endif // PLAYERDB_H
