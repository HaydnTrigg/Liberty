#pragma once

#ifndef CACCOUNT_H
#define CACCOUNT_H

#include <list>
#include <string>
#include <vector>

#include "CiString.h"
#include "Server.h"

/*
 * CAccount.h
 *
 * An account of the multiplayer server (a folder of Accts\MultiPlayer): its
 * name and id, the names of its characters, whether it is locked, banned or
 * an administrator, and the client logged in on it.
 */

class SERVER_DEC CAccount
{
public:
	CAccount();
	virtual ~CAccount();

	// Reads the account (name, characters) from its folder.
	void InitFromFolder(const char* folder);

	// Meant to append the names of the characters to 'names'; as shipped, it
	// does nothing.
	void AppendCharacterNames(std::list<ci_wstring>& names);

	void DeleteCharacterFromID(ci_string& file_name);

	// Disconnects the clients logged in on the account.
	void ForceLogout();

	ci_wstring name;
	std::string id;
	std::list<ci_wstring> characters;
	bool locked;
	bool enabled;							// false: banned
	bool admin;
	std::vector<unsigned int> clients;		// logged in on it (several when the server lets an account play several characters)
};

#endif // CACCOUNT_H
