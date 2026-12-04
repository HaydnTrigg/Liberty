#pragma once

#ifndef LANCER_NETWORK_LOGINLIST_H
#define LANCER_NETWORK_LOGINLIST_H

#include <map>
#include <string>

/*
 * network/LoginList.h
 *
 * The logins of the multiplayer servers the player has used, by the server's
 * id (CLoginMgr's logins). They are kept under the game's registry key
 * (registryKey) as MP\Logins\Login1, Login2 ...: the values "id", "account",
 * "password" (the account and the password as the hex text of their UTF-16)
 * and "time".
 */

// A stored login.
struct LoginInfo
{
	std::wstring account;
	std::wstring password;
	int time = 0;						// time() of the last login
};

class LoginList
{
public:
	// Reads the stored logins (up to the first LoginN missing).
	bool Load();

	// Writes the logins and deletes the stored ones behind the last.
	bool Save();

	LoginInfo& Get(unsigned int id);	// added when missing
	bool Has(unsigned int id);

	// The current server's time.
	void SetTime(int time);

	// The current server's account.
	void SetAccount(const std::wstring& account)
	{
		logins[current].account = account;
	}

	// The time of the server's login; 0 without one.
	int GetTime(unsigned int id);

	unsigned int current = 0;			// the server CLoginMgr works with
	std::map<unsigned int, LoginInfo> logins;
};

#endif // LANCER_NETWORK_LOGINLIST_H
