#pragma once

#ifndef CPLAYERACCOUNT_H
#define CPLAYERACCOUNT_H

#include <string>

#include "Common.h"

/*
 * CPlayerAccount.h
 *
 * An account name and its signature, kept as two MD5 hashes (DALib): the
 * player's account (the registry's text key), and the server's own account
 * that signs the server (accounts.cfg). TossHashes deletes the hashes. The
 * copy constructor and operator= are the implicit ones.
 */

class MD5Hash;

class COMMON_DEC CPlayerAccount
{
public:
	virtual ~CPlayerAccount();
	CPlayerAccount();

	void GenerateAccount(const char* data);
	static bool GenerateTextKey(char* key);

	std::wstring GetAccountName();
	const char* GetAccountNameChar();
	std::wstring GetAccountNameSig();
	const char* GetAccountNameSigChar();
	std::wstring GetServerSignature(const char* server);

	static bool GetTextKey(char* key);
	bool LoadAccount();
	bool LoadAccountFromStrings(const char* name, const char* sig);
	static void SetAcctIndex(unsigned long index);
	static bool SetTextKey(char* key);
	bool VerifyAccount();

protected:
	void TossHashes();

	static unsigned long g_dwAccountIndex;

public:
	MD5Hash* accountName;
	MD5Hash* accountNameSig;
};

#endif // CPLAYERACCOUNT_H
