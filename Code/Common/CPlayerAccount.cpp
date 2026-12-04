#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <windows.h>
#include <mmsystem.h>
#include <rpc.h>

#include <string>

#include <Core/TempStr.h>
#include <DALib/MD5Hash.h>

#include "CPlayerAccount.h"

/*
 * CPlayerAccount.cpp
 *
 * The multiplayer account: the account name is an MD5 hash of the machine
 * (Windows' product id and the user's name) or of the install key, its
 * signature the hash of the name's hash string. Both are kept in the
 * registry under Liberty's key (the shipped game used
 * "Software\Microsoft\Microsoft Games\Freelancer\1.0").
 */

namespace
{
	const char ACCOUNT_KEY[] = "Software\\Microsoft\\Microsoft Games\\Freelancer\\Liberty";

	// The install key: 0x23 characters, a dash and four characters that check
	// them (the end of the hash of the 0x23).
	const size_t KEY_TEXT_LENGTH = 0x23;
	const size_t KEY_CHECK_LENGTH = 4;

	// Whether the end of a key is the check of its text.
	bool IsKeyValid(const char* key)
	{
		MD5Hash hash;
		hash.AddData(const_cast<char*>(key), KEY_TEXT_LENGTH);
		hash.CalcValue();

		const char* check = hash.AsString();
		return strcmp(check + strlen(check) - KEY_CHECK_LENGTH, key + KEY_TEXT_LENGTH + 1) == 0;
	}

	void AddString(MD5Hash& hash, const char* text)
	{
		hash.AddData(const_cast<char*>(text), static_cast<unsigned long>(strlen(text)));
	}

	// Adds what identifies the machine: Windows' DigitalProductId (the 9x
	// key's, else the NT key's; a new UUID without one), then the user's name
	// (the time when there is none). Always true.
	bool AddMachineData(MD5Hash* hash)
	{
		HKEY key9x = nullptr;
		HKEY keyNT = nullptr;
		RegOpenKeyExA(HKEY_LOCAL_MACHINE, "Software\\Microsoft\\Windows\\CurrentVersion\\", 0, KEY_QUERY_VALUE, &key9x);
		RegOpenKeyExA(HKEY_LOCAL_MACHINE, "Software\\Microsoft\\Windows NT\\CurrentVersion\\", 0, KEY_QUERY_VALUE, &keyNT);

		unsigned char id[0x400];
		DWORD size = sizeof(id);
		bool found = false;
		if (key9x != nullptr)
		{
			if (RegQueryValueExA(key9x, "DigitalProductId", nullptr, nullptr, id, &size) == ERROR_SUCCESS)
			{
				found = true;
			}
			RegCloseKey(key9x);
		}
		if (keyNT != nullptr)
		{
			if (!found && RegQueryValueExA(keyNT, "DigitalProductId", nullptr, nullptr, id, &size) == ERROR_SUCCESS)
			{
				found = true;
			}
			RegCloseKey(keyNT);
		}
		if (!found)
		{
			UuidCreate(reinterpret_cast<UUID*>(id));
			size = sizeof(UUID);
		}
		hash->AddData(id, size);

		char user[0x101];
		DWORD userSize = sizeof(user);
		if (!GetUserNameA(user, &userSize))
		{
			sprintf(user, "%lu", timeGetTime());
		}
		AddString(*hash, user);
		return true;
	}

	// A hash string, widened.
	std::wstring MakeWideString(const char* text)
	{
		std::wstring result;
		for (; *text != 0; text++)
		{
			result += static_cast<wchar_t>(static_cast<unsigned char>(*text));
		}
		return result;
	}
}

unsigned long CPlayerAccount::g_dwAccountIndex;

CPlayerAccount::CPlayerAccount() : accountName(nullptr), accountNameSig(nullptr)
{
}

CPlayerAccount::~CPlayerAccount()
{
	TossHashes();
}

void CPlayerAccount::TossHashes()
{
	delete accountName;
	accountName = nullptr;
	delete accountNameSig;
	accountNameSig = nullptr;
}

bool CPlayerAccount::LoadAccountFromStrings(const char* name, const char* sig)
{
	TossHashes();
	accountName = new MD5Hash;
	accountNameSig = new MD5Hash;
	accountName->FromString(name);
	accountNameSig->FromString(sig);
	return true;
}

// New hashes from the registry's MPAccountName / MPAccountNameSig (empty
// ones where a value is missing); false when the key cannot be opened.
bool CPlayerAccount::LoadAccount()
{
	TossHashes();
	accountName = new MD5Hash;
	accountNameSig = new MD5Hash;

	HKEY key = nullptr;
	if (RegOpenKeyA(HKEY_CURRENT_USER, ACCOUNT_KEY, &key) != ERROR_SUCCESS)
	{
		return false;
	}

	char data[0x400];
	DWORD size = sizeof(data);
	if (RegQueryValueExA(key, "MPAccountName", nullptr, nullptr, reinterpret_cast<BYTE*>(data), &size) == ERROR_SUCCESS)
	{
		accountName->FromString(data);
	}
	size = sizeof(data);
	if (RegQueryValueExA(key, "MPAccountNameSig", nullptr, nullptr, reinterpret_cast<BYTE*>(data), &size) == ERROR_SUCCESS)
	{
		accountNameSig->FromString(data);
	}
	RegCloseKey(key);
	return true;
}

// The name hashes the machine and 'data'; the signature hashes the name's
// string (see VerifyAccount).
void CPlayerAccount::GenerateAccount(const char* data)
{
	TossHashes();
	accountName = new MD5Hash;
	accountNameSig = new MD5Hash;
	if (!AddMachineData(accountName))
	{
		TossHashes();
		return;
	}
	if (data != nullptr)
	{
		AddString(*accountName, data);
	}
	accountName->CalcValue();
	AddString(*accountNameSig, accountName->AsString());
	accountNameSig->CalcValue();
}

// Whether the signature is the hash of the name's string.
bool CPlayerAccount::VerifyAccount()
{
	if (accountName == nullptr || accountNameSig == nullptr)
	{
		return false;
	}

	MD5Hash hash;
	AddString(hash, accountName->AsString());
	hash.CalcValue();
	return accountNameSig->Compare(hash);
}

// "" without an account.
const char* CPlayerAccount::GetAccountNameChar()
{
	return accountName != nullptr ? accountName->AsString() : "";
}

const char* CPlayerAccount::GetAccountNameSigChar()
{
	return accountNameSig != nullptr ? accountNameSig->AsString() : "";
}

// The name hash's string, widened; empty without an account.
std::wstring CPlayerAccount::GetAccountName()
{
	return MakeWideString(accountName != nullptr ? accountName->AsString() : "");
}

// The signature's string, widened; empty without an account.
std::wstring CPlayerAccount::GetAccountNameSig()
{
	return MakeWideString(accountNameSig != nullptr ? accountNameSig->AsString() : "");
}

// The account's signature of a server: the server's hash with its bytes
// xor'ed with the account signature's in reverse order, widened; empty
// without an account.
std::wstring CPlayerAccount::GetServerSignature(const char* server)
{
	if (accountNameSig == nullptr)
	{
		return std::wstring();
	}

	MD5Hash hash;
	hash.FromString(server);

	unsigned char* const mine = hash.GetStatePtr();
	const unsigned char* const theirs = accountNameSig->GetStatePtr();
	for (int i = 0; i < 16; i++)
	{
		mine[i] ^= theirs[15 - i];
	}
	return MakeWideString(hash.AsString());
}

// The install key of the machine: the machine's hash string (the account
// index added when there is one), a dash and the last four characters of
// that string's own hash.
bool CPlayerAccount::GenerateTextKey(char* key)
{
	MD5Hash raw;
	if (!AddMachineData(&raw))
	{
		return false;
	}
	if (g_dwAccountIndex != 0)
	{
		raw.AddData(&g_dwAccountIndex, sizeof(g_dwAccountIndex));
	}
	raw.CalcValue();

	const char* rawKey = raw.AsString();
	OutputDebugStringA(TempStr("Raw key: %s\n", rawKey));

	MD5Hash verify;
	OutputDebugStringA(TempStr("Raw key length: %d\n", strlen(rawKey)));
	AddString(verify, rawKey);
	verify.CalcValue();

	strcpy(key, rawKey);
	strcat(key, "-");

	const char* hash = verify.AsString();
	OutputDebugStringA(TempStr("Verify hash: %s\n", hash));
	strcat(key, hash + strlen(hash) - KEY_CHECK_LENGTH);
	return true;
}

// Stores a valid install key and the account it makes: the name hashes the
// key, the signature the name's string.
bool CPlayerAccount::SetTextKey(char* key)
{
	OutputDebugStringA(TempStr("Key length: %d\n", KEY_TEXT_LENGTH));
	if (!IsKeyValid(key))
	{
		return false;
	}

	HKEY regKey = nullptr;
	DWORD disposition = 0;
	if (RegCreateKeyExA(HKEY_CURRENT_USER, ACCOUNT_KEY, 0, nullptr, REG_OPTION_NON_VOLATILE, KEY_QUERY_VALUE | KEY_SET_VALUE,
		nullptr, &regKey, &disposition) != ERROR_SUCCESS)
	{
		return false;
	}

	// (The values are written without their terminators.)
	RegSetValueExA(regKey, "InstallKey", 0, REG_SZ, reinterpret_cast<const BYTE*>(key), static_cast<DWORD>(strlen(key)));

	MD5Hash name;
	AddString(name, key);
	name.CalcValue();
	const char* nameString = name.AsString();
	RegSetValueExA(regKey, "MPAccountName", 0, REG_SZ, reinterpret_cast<const BYTE*>(nameString), static_cast<DWORD>(strlen(nameString)));

	MD5Hash sig;
	AddString(sig, nameString);
	sig.CalcValue();
	const char* sigString = sig.AsString();
	RegSetValueExA(regKey, "MPAccountNameSig", 0, REG_SZ, reinterpret_cast<const BYTE*>(sigString), static_cast<DWORD>(strlen(sigString)));

	RegCloseKey(regKey);
	return true;
}

// The install key from the registry, when it is valid.
bool CPlayerAccount::GetTextKey(char* key)
{
	HKEY regKey = nullptr;
	bool result = false;
	if (RegOpenKeyExA(HKEY_CURRENT_USER, ACCOUNT_KEY, 0, KEY_QUERY_VALUE, &regKey) == ERROR_SUCCESS)
	{
		char value[KEY_TEXT_LENGTH + 1 + KEY_CHECK_LENGTH + 1];
		DWORD size = sizeof(value);
		if (RegQueryValueExA(regKey, "InstallKey", nullptr, nullptr, reinterpret_cast<BYTE*>(value), &size) == ERROR_SUCCESS &&
			IsKeyValid(value))
		{
			strcpy(key, value);
			result = true;
		}
		RegCloseKey(regKey);
	}
	return result;
}

// Does nothing (the account index is never set).
void CPlayerAccount::SetAcctIndex(unsigned long)
{
}
