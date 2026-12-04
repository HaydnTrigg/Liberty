#include <vector>

#include <Common/Common.h>
#include <Core/TempStr.h>

#include "Config.h"
#include "Interface/RegKeyStack.h"
#include "network/LoginList.h"

/*
 * network/LoginList.cpp
 *
 * The stored logins of the multiplayer servers, under the game's registry
 * key: MP\Logins\Login1, Login2 ... with the server's id, the account and the
 * password (each as the hex text of its UTF-16, Common's WideToHex) and the
 * time of the last login.
 */

namespace
{
	// A string value holding the hex text of a UTF-16 string.
	bool ReadHexString(RegKeyStack& keys, std::wstring& value, const char* name)
	{
		const int size = keys.get_string_size(name);
		if (size == -1)
		{
			return false;
		}

		std::vector<char> text(size);
		if (keys.get_string(name, text.data(), size) != size)
		{
			return false;
		}

		// At most one character per byte of the text (text that is not hex is
		// taken as it is) and the terminator.
		std::vector<unsigned short> wide(size + 1);
		HexToWide(text.data(), wide.data());
		value = reinterpret_cast<const wchar_t*>(wide.data());
		return true;
	}

	// Four hex digits per character and the terminator.
	void WriteHexString(RegKeyStack& keys, const std::wstring& value, const char* name)
	{
		std::vector<char> text(value.size() * 4 + 1);
		WideToHex(reinterpret_cast<const unsigned short*>(value.c_str()), text.data());
		keys.set_string(name, text.data());
	}
}

bool LoginList::Load()
{
	logins.clear();

	RegKeyStack keys;
	keys.set_root(HKEY_CURRENT_USER);
	if (keys.open(registryKey, KEY_READ))
	{
		// A login without an "id" value is stored under the id of the one
		// before (the shipped client left the first one's id uninitialised).
		int id = 0;
		for (int i = 1; keys.open(TempStr("MP\\Logins\\Login%d", i), KEY_READ); i++)
		{
			keys.get_int("id", id);
			LoginInfo& login = logins[id];
			ReadHexString(keys, login.account, "account");
			ReadHexString(keys, login.password, "password");

			int time;
			if (keys.get_int("time", time))
			{
				login.time = time;
			}
			else
			{
				login.time = 0;
			}

			keys.close_top();
		}
		keys.close_top();
	}
	keys.close();

	return true;
}

bool LoginList::Save()
{
	RegKeyStack keys;
	keys.set_root(HKEY_CURRENT_USER);
	if (keys.create(registryKey) && keys.create("MP\\Logins"))
	{
		int i = 1;
		for (const auto& [id, login] : logins)
		{
			if (keys.create(TempStr("Login%d", i)))
			{
				keys.set_int("id", id);
				WriteHexString(keys, login.account, "account");
				WriteHexString(keys, login.password, "password");
				keys.set_int("time", login.time);
				keys.close_top();
			}
			i++;
		}

		while (keys.remove(TempStr("Login%d", i)))
		{
			i++;
		}
		keys.close_top();
	}
	keys.close();

	return true;
}

LoginInfo& LoginList::Get(unsigned int id)
{
	return logins[id];
}

bool LoginList::Has(unsigned int id)
{
	return logins.find(id) != logins.end();
}

void LoginList::SetTime(int time)
{
	logins[current].time = time;
}

int LoginList::GetTime(unsigned int id)
{
	const auto it = logins.find(id);
	return it != logins.end() ? it->second.time : 0;
}
