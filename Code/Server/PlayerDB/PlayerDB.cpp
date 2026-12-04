#include <io.h>
#include <direct.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <list>
#include <string>
#include <vector>

#include <windows.h>
#include <mmsystem.h>

#include "CAccount.h"
#include "PlayerDB/PlayerFiles.h"
#include "Space/SpaceDefs.h"

/*
 * PlayerDB.cpp
 *
 * The player database: one PlayerData slot per client, the accounts of the
 * multiplayer server (read from their folders at start-up, made at login if
 * the server lets new players in), logging clients in and out, and what the
 * server's administration (FLServer) does with the accounts.
 *
 * The accounts are known by name and by character file name. The server's
 * own account (its signature) and id live in Accts\MultiPlayer\accounts.cfg.
 */

PlayerDB Players;

namespace
{
	// accounts.cfg: a random number, the server id, the server account's name
	// and signature (36 characters each).
	const char ACCOUNTS_CONFIG[] = "accounts";
	const char ACCOUNTS_CONFIG_EXT[] = "cfg";
	const size_t ACCOUNT_STRING_SIZE = 36;

	// A random 32 bit number from rand()'s 15 bit ones.
	unsigned int Random32()
	{
		const unsigned int high = static_cast<unsigned int>(rand()) << 16;
		return high | (static_cast<unsigned int>(rand()) & 0xFFFF);
	}

	// A flag file of an account folder: made (empty) or removed.
	void SetAccountFlag(const ci_wstring& account, const char* flag, bool set)
	{
		char dir[MAX_PATH];
		char file[MAX_PATH];
		GetAccountPath(dir, account.c_str());
		MakePath(file, dir, flag, nullptr);

		if (set)
		{
			FILE* out = fopen(file, "wb");
			if (out != nullptr)
			{
				fclose(out);
			}
		}
		else
		{
			_unlink(file);
		}
	}
}

PlayerDB::PlayerDB() : data(nullptr), maxPlayers(0), serverID(0), createAccounts(false), multipleCharacters(false),
	dataEnd(nullptr)
{
}

PlayerDB::~PlayerDB()
{
	free();
	for (auto& account : accounts)
	{
		delete account.second;
	}
}

void PlayerDB::free()
{
	delete[] data;
	data = nullptr;
	dataEnd = nullptr;
	maxPlayers = 0;
}

void PlayerDB::init(unsigned int max_players, bool create_accounts, bool multiple_characters)
{
	createAccounts = create_accounts;
	multipleCharacters = multiple_characters;
	maxPlayers = max_players;
	data = new PlayerData[max_players];
	dataEnd = data + maxPlayers;

	const char* accountsPath = GetAccountsPath();
	if (!IsMPServer())
	{
		return;
	}

	BuildDirectory(accountsPath);

	// The server's own account and id: read, or made the first time (and
	// made again when the file does not verify).
	char file[MAX_PATH];
	MakePath(file, accountsPath, ACCOUNTS_CONFIG, ACCOUNTS_CONFIG_EXT);
	for (;;)
	{
		FILE* config = fopen(file, "rb");
		if (config == nullptr)
		{
			config = fopen(file, "wb");
			if (config == nullptr)
			{
				// (The shipped server tried again for ever.)
				SERVER_ERROR("cannot create %s\n", file);
				break;
			}

			srand(timeGetTime());
			const unsigned int magic = Random32();
			serverID = Random32() ^ Random32();
			fwrite(&magic, sizeof(magic), 1, config);
			fwrite(&serverID, sizeof(serverID), 1, config);

			serverAccount.GenerateAccount("SERVER");
			fwrite(serverAccount.GetAccountNameChar(), ACCOUNT_STRING_SIZE, 1, config);
			fwrite(serverAccount.GetAccountNameSigChar(), ACCOUNT_STRING_SIZE, 1, config);
			fclose(config);
			continue;
		}

		unsigned int magic;
		unsigned int id;
		char name[ACCOUNT_STRING_SIZE + 1] = {};
		char signature[ACCOUNT_STRING_SIZE + 1] = {};
		fread(&magic, sizeof(magic), 1, config);
		fread(&id, sizeof(id), 1, config);
		fread(name, ACCOUNT_STRING_SIZE, 1, config);
		fread(signature, ACCOUNT_STRING_SIZE, 1, config);
		fclose(config);

		// The id is the signature's leading hex number.
		sscanf(signature, "%x", &serverID);
		serverAccount.LoadAccountFromStrings(name, signature);
		if (serverAccount.VerifyAccount())
		{
			break;
		}
		_unlink(file);
	}

	srand(timeGetTime());

	// One account per folder, one character per *.fl in it.
	for (const std::string& folder : ListFolder(accountsPath, "*", nullptr, LIST_FOLDERS))
	{
		char dir[MAX_PATH];
		MakePath(dir, accountsPath, folder.c_str(), nullptr);

		CAccount* account = new CAccount;
		account->InitFromFolder(dir);
		accounts[account->name] = account;

		for (std::string& characterFile : ListFolder(dir, "*", FILE_EXTENSION, LIST_ALL))
		{
			_strlwr(characterFile.data());
			characters[ci_string(characterFile.c_str())] = account;

			char path[MAX_PATH];
			MakePath(path, dir, characterFile.c_str(), nullptr);
			ci_wstring name;
			ReadCharacterName(path, name);
			if (!name.empty())
			{
				account->characters.push_back(name);
			}
		}
	}

	LoadCheatMessage();
}

void PlayerDB::BuildLocalUserDir()
{
	if (IsMPServer())
	{
		BuildDirectory(GetAccountsPath());
	}
}

bool PlayerDB::MakeLocalUserPath(char* path, const char* file_name)
{
	sprintf(path, "%s\\%s", GetAccountsPath(), file_name);
	return true;
}

bool PlayerDB::GetCharactersForAccount(ci_wstring&, std::list<ci_wstring>&)
{
	// As shipped: lists nothing.
	return true;
}

bool PlayerDB::SetAccountPassword(ci_wstring& name, ci_wstring& password)
{
	char dir[MAX_PATH];
	GetAccountPath(dir, name.c_str());
	if (_access(dir, 6) != 0)
	{
		return false;
	}

	char file[MAX_PATH];
	MakePath(file, dir, "password", nullptr);
	FILE* out = fopen(file, "wb");
	if (out != nullptr)
	{
		// As shipped: the password is its own key.
		std::vector<wchar_t> scrambled(password.size() + 1);
		const int count = Scramble(scrambled.data(), password.c_str(), password.c_str());
		fwrite(scrambled.data(), sizeof(wchar_t), count, out);
		fclose(out);
	}
	return true;
}

bool PlayerDB::GetAccountAdminRights(ci_wstring& name)
{
	const CAccount* account = FindAccountFromName(name);
	return account != nullptr && account->admin;
}

bool PlayerDB::SetAccountAdminRights(ci_wstring& name, bool admin)
{
	CAccount* account = FindAccountFromName(name);
	if (account == nullptr)
	{
		return false;
	}
	SetAccountFlag(name, "admin", admin);
	account->admin = admin;
	return true;
}

bool PlayerDB::GetAccountBanned(ci_wstring& name)
{
	const CAccount* account = FindAccountFromName(name);
	return account != nullptr && !account->enabled;
}

bool PlayerDB::BanAccount(ci_wstring& name, bool ban)
{
	CAccount* account = FindAccountFromName(name);
	if (account == nullptr)
	{
		return false;
	}
	SetAccountFlag(name, "banned", ban);
	account->enabled = !ban;
	return true;
}

void PlayerDB::LockAccountAccess(ci_wstring& name)
{
	CAccount* account = FindAccountFromName(name);
	if (account != nullptr)
	{
		account->ForceLogout();
		account->locked = true;
	}
}

void PlayerDB::UnlockAccountAccess(ci_wstring& name)
{
	CAccount* account = FindAccountFromName(name);
	if (account != nullptr)
	{
		account->locked = false;
	}
}

bool PlayerDB::CreateAccount(ci_wstring& name)
{
	char dir[MAX_PATH];
	GetAccountPath(dir, name.c_str());
	if (_access(dir, 6) == 0)
	{
		return false;
	}
	BuildDirectory(dir);
	if (_access(dir, 6) != 0)
	{
		return false;
	}

	char file[MAX_PATH];
	MakePath(file, dir, "name", nullptr);
	FILE* out = fopen(file, "wb");
	if (out == nullptr)
	{
		DeleteAccount(name);
		return false;
	}
	std::vector<wchar_t> scrambled(name.size() + 1);
	const int count = Scramble(scrambled.data(), name.c_str(), NAME_KEY);
	fwrite(scrambled.data(), sizeof(wchar_t), count, out);
	fclose(out);

	if (!SinglePlayer())
	{
		SERVER_LOG("Create account %S \"%s\"\n", name.c_str(), dir);
	}

	CAccount* created = new CAccount;
	created->InitFromFolder(dir);
	accounts[created->name] = created;
	return true;
}

void PlayerDB::DeleteAccount(ci_wstring& name)
{
	CAccount* account = FindAccountFromName(name);
	if (account != nullptr)
	{
		account->ForceLogout();
	}

	// The files of the folder, then the folder.
	char dir[MAX_PATH];
	GetAccountPath(dir, name.c_str());
	for (const std::string& entry : ListFolder(dir, "*", nullptr, LIST_FILES))
	{
		char file[MAX_PATH];
		MakePath(file, dir, entry.c_str(), nullptr);
		_unlink(file);
	}
	_rmdir(dir);

	if (!SinglePlayer())
	{
		SERVER_LOG("Delete account %S \"%s\"\n", name.c_str(), dir);
	}

	if (account != nullptr)
	{
		for (const ci_wstring& character : account->characters)
		{
			char file[MAX_PATH];
			file[0] = 0;
			GetCharacterFile(file, character.c_str());
			characters.erase(ci_string(file));
		}
		accounts.erase(name);
		delete account;
	}
}

CAccount* PlayerDB::FindAccountFromName(ci_wstring& name)
{
	auto it = accounts.find(name);
	return it != accounts.end() ? it->second : nullptr;
}

CAccount* PlayerDB::FindAccountFromClientID(unsigned int client)
{
	if (client == 0)
	{
		return nullptr;
	}
	return Players[client].account;
}

CAccount* PlayerDB::FindAccountFromCharacterID(ci_string& file_name)
{
	auto it = characters.find(file_name);
	return it != characters.end() ? it->second : nullptr;
}

CAccount* PlayerDB::FindAccountFromCharacterName(ci_wstring& character)
{
	char file[MAX_PATH];
	file[0] = 0;
	GetCharacterFile(file, character.c_str());
	ci_string id(file);
	return FindAccountFromCharacterID(id);
}

void PlayerDB::DeleteCharacterFromID(ci_string& file_name)
{
	CAccount* account = FindAccountFromCharacterID(file_name);
	if (account != nullptr)
	{
		account->DeleteCharacterFromID(file_name);
	}
	characters.erase(file_name);
}

bool PlayerDB::DeleteCharacterFromName(ci_wstring& character)
{
	char file[MAX_PATH];
	file[0] = 0;
	GetCharacterFile(file, character.c_str());
	ci_string id(file);
	DeleteCharacterFromID(id);
	return true;
}

unsigned char PlayerDB::login(const SLoginInfo& info, unsigned int client)
{
	// An account logs in once, unless the server lets it play several
	// characters at once (one per client).
	for (PlayerData* player = traverse_active(nullptr); player != nullptr; player = traverse_active(player))
	{
		if (!multipleCharacters && _wcsicmp(AsWide(player->accountName), AsWide(info.account)) == 0)
		{
			return LOGIN_IN_USE;
		}
	}
	return load_user_data(info, client);
}

PlayerData* PlayerDB::traverse_active(PlayerData* player) const
{
	PlayerData* next = player == nullptr ? data : player + 1;
	while (next != nullptr && next < dataEnd)
	{
		if (next->client != 0)
		{
			return next;
		}
		next++;
	}
	return nullptr;
}

unsigned char PlayerDB::load_user_data(const SLoginInfo& info, unsigned int client)
{
	char dir[MAX_PATH];
	GetAccountPath(dir, AsWide(info.account));

	// A new account, if the login asks for one and the server makes them.
	if (_access(dir, 6) != 0)
	{
		if (!info.unknownC0 || create_account(info) != 0)
		{
			return LOGIN_REJECTED;
		}
	}

	// Multiplayer: the folder must be the account's (its name file says so).
	if (!SinglePlayer())
	{
		char file[MAX_PATH];
		MakePath(file, dir, "name", nullptr);
		FILE* in = fopen(file, "rb");
		if (in == nullptr)
		{
			return LOGIN_REJECTED;
		}
		wchar_t scrambled[1024];
		wchar_t name[1024];
		const size_t count = fread(scrambled, sizeof(wchar_t), 1024, in);
		fclose(in);
		Unscramble(name, scrambled, count, NAME_KEY);

		const wchar_t* account = AsWide(info.account);
		if (count != wcslen(account) || memcmp(name, account, count * sizeof(wchar_t)) != 0)
		{
			return LOGIN_REJECTED;
		}
	}

	return data[to_index(client)].load(dir, info, client);
}

int PlayerDB::create_account(const SLoginInfo& info)
{
	char dir[MAX_PATH];
	GetAccountPath(dir, AsWide(info.account));

	if (SinglePlayer())
	{
		// A single player account is a folder with a new game in it.
		if (_access(dir, 6) != 0)
		{
			BuildDirectory(dir);
		}
		return create_restart_file(dir) ? 0 : -1;
	}

	if (createAccounts)
	{
		ci_wstring name(AsWide(info.account));
		return CreateAccount(name) ? 0 : -1;
	}
	return -1;
}

bool PlayerDB::create_new_character(const SCreateCharacterInfo& info, unsigned int client)
{
	// A character name is taken once on the server.
	const std::wstring name = NewCharacterName(info);
	char file[MAX_PATH];
	file[0] = 0;
	GetCharacterFile(file, name.c_str());
	ci_string id(file);
	if (FindAccountFromCharacterID(id) != nullptr)
	{
		return false;
	}

	PlayerData& player = data[to_index(client)];
	CAccount* account = player.account;

	// As shipped: an account that has its characters answers true without
	// making one. (Without an account - single player - the limit and the
	// account's list are left out; the shipped server needed one.)
	if (account != nullptr && account->characters.size() >= MAX_CHARACTERS)
	{
		return true;
	}

	if (!player.create_character(info))
	{
		return false;
	}
	if (account != nullptr)
	{
		account->characters.push_back(ci_wstring(name.c_str()));
		characters[id] = account;
	}
	return true;
}

void PlayerDB::cleanup(unsigned int client)
{
	PlayerData& player = Players[client];

	RemoveClientFromSpace(client);
	RemoveClientFromBase(client);

	if ((player.system & ID_MASK) != 0)
	{
		struct
		{
			unsigned int system;
			unsigned int unknown04;
			unsigned int client;
		} message = { player.system, 0, client };
		SendControllerMessage(CONTROLLER_MSG_SYSTEM_EXIT, &message);
	}

	if (player.tradeOffer != nullptr)
	{
		Server.TerminateTrade(client, 4);
	}
}

void PlayerDB::logout(unsigned int client)
{
	PlayerData& player = data[to_index(client)];

	if (!SinglePlayer())
	{
		player.save();
	}
	cleanup(client);

	unsigned int id = client;
	SendControllerMessage(CONTROLLER_MSG_LOGOUT, &id);
	serverStats.logouts++;

	if (player.group != nullptr)
	{
		player.group->HandleClientLogout(client);
	}

	// The other players see the character go.
	if (player.has_character())
	{
		for (unsigned int other = 1; other <= maxPlayers; other++)
		{
			if (other != client && is_valid(other))
			{
				pClient->PlayerIsLeavingServer(other, client);
			}
		}
	}

	ci_wstring accountName(AsWide(player.accountName));
	const CAccount* account = FindAccountFromName(accountName);
	if (account != nullptr && !SinglePlayer())
	{
		SERVER_LOG("Logout on account %S (\"%s\")\n", accountName.c_str(), account->id.c_str());
	}

	player.clear();
}

void PlayerDB::logout_all()
{
	PlayerData* player;
	while ((player = traverse_active(nullptr)) != nullptr)
	{
		logout(player->client);
	}
}

const unsigned short* PlayerDB::GetActiveCharacterName(unsigned int client) const
{
	if (Players.is_valid(client))
	{
		PlayerData& player = Players[client];
		if (player.has_character())
		{
			return player.get_character_name();
		}
	}
	return nullptr;
}

unsigned int PlayerDB::CountPlayersInSystem(int system)
{
	unsigned int count = 0;
	for (unsigned int i = 0; i < maxPlayers; i++)
	{
		if (data[i].system == static_cast<unsigned int>(system))
		{
			count++;
		}
	}
	return count;
}

void PlayerDB::SetMOTD(std::wstring& text)
{
	motd = text;
	for (unsigned int client = 1; client <= maxPlayers; client++)
	{
		if (is_valid(client))
		{
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE(client, text);
		}
	}
}

unsigned int PlayerDB::GetGroupID(unsigned int client)
{
	if (is_valid(client))
	{
		CPlayerGroup* group = (*this)[client].group;
		if (group != nullptr)
		{
			return group->GetID();
		}
	}
	return 0;
}

void PlayerDB::SendGroupID(unsigned int client, unsigned int group)
{
	for (unsigned int i = 1; i <= maxPlayers; i++)
	{
		if (is_valid(i))
		{
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_4(i, client, group);
		}
	}
}

void PlayerDB::SendSystemID(unsigned int client, unsigned int system)
{
	for (unsigned int i = 1; i <= maxPlayers; i++)
	{
		if (is_valid(i))
		{
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_5(i, client, system);
		}
	}
}
