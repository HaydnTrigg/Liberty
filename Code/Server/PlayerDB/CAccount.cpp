#include <stdio.h>
#include <string.h>

#include "CAccount.h"
#include "PlayerDB/PlayerFiles.h"

/*
 * CAccount.cpp
 *
 * An account of the multiplayer server: what its folder says about it (the
 * name, banned, administrator) and the names of its characters.
 */

CAccount::CAccount() : locked(false), enabled(true), admin(false)
{
}

CAccount::~CAccount()
{
}

void CAccount::InitFromFolder(const char* folder)
{
	char file[MAX_PATH];

	MakePath(file, folder, "name", nullptr);
	FILE* in = fopen(file, "rb");
	if (in != nullptr)
	{
		// (One more character for the terminator; the shipped reader wrote it
		// past the buffer when the file was full.)
		wchar_t scrambled[1024];
		wchar_t text[1024 + 1];
		const size_t count = fread(scrambled, sizeof(wchar_t), 1024, in);
		text[count] = 0;
		fclose(in);
		Unscramble(text, scrambled, count, NAME_KEY);
		name = text;
	}

	MakePath(file, folder, "banned", nullptr);
	FILE* banned = fopen(file, "rb");
	if (banned != nullptr)
	{
		enabled = false;
		fclose(banned);
	}

	MakePath(file, folder, "admin", nullptr);
	FILE* rights = fopen(file, "rb");
	if (rights != nullptr)
	{
		admin = true;
		fclose(rights);
	}
}

void CAccount::AppendCharacterNames(std::list<ci_wstring>&)
{
	// As shipped: appends nothing.
}

void CAccount::DeleteCharacterFromID(ci_string& file_name)
{
	for (auto it = characters.begin(); it != characters.end(); ++it)
	{
		char file[MAX_PATH];
		file[0] = 0;
		GetCharacterFile(file, it->c_str());
		if (_stricmp(file_name.c_str(), file) == 0)
		{
			GetAccountPath(file, name.c_str());
			GetCharacterFile(file, it->c_str());
			_unlink(file);
			characters.erase(it);
			return;
		}
	}
}

void CAccount::ForceLogout()
{
	// (A copy: a client may leave the list as it is disconnected.)
	const std::vector<unsigned int> logged_in = clients;
	for (unsigned int client : logged_in)
	{
		pClient->CDPClientProxy__Disconnect(client);
	}
}
