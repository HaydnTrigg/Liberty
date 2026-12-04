#include "FLServer.h"

#include <stdio.h>

/*
 * ServerConfig.cpp
 *
 * The session options the original asked for in its Server Configuration
 * dialog (name, description, password, player limit and the three switches),
 * and Liberty's own: several characters of one account at once.
 * They are kept in LibertyServer.cfg in the account folder, in the same
 * binary format the dialog used, and can be changed from the command line.
 */

static const char* const CONFIG_FILE = "LibertyServer.cfg";

enum
{
	CONFIG_VERSION_2 = 2,
	CONFIG_VERSION_3 = 3,		// adds the PvP flag
	CONFIG_VERSION = 4,			// adds the several characters per account flag
};

void DefaultServerConfig(ServerConfig& config)
{
	memset(&config, 0, sizeof(config));
	config.version = CONFIG_VERSION;
	config.allow_new_players = 1;
	config.internet_accessible = 1;
	config.max_players = 16;
	config.multiple_characters = 1;
}

bool ReadServerConfig(ServerConfig& config)
{
	char path[1024] = {};
	Players.MakeLocalUserPath(path, CONFIG_FILE);

	FILE* file = fopen(path, "rb");
	if (file == nullptr)
	{
		return false;
	}

	fread(&config.version, sizeof(config.version), 1, file);
	if (config.version >= CONFIG_VERSION_2 && config.version <= CONFIG_VERSION)
	{
		fread(config.name, sizeof(config.name), 1, file);
		fread(config.description, sizeof(config.description), 1, file);
		fread(config.password, sizeof(config.password), 1, file);
		fread(&config.allow_new_players, 1, 1, file);
		fread(&config.internet_accessible, 1, 1, file);
		fread(&config.max_players, sizeof(config.max_players), 1, file);
		if (config.version >= CONFIG_VERSION_3)
		{
			fread(&config.allow_pvp, 1, 1, file);
		}
		if (config.version >= CONFIG_VERSION)
		{
			fread(&config.multiple_characters, 1, 1, file);
		}
	}
	fclose(file);

	config.name[CONFIG_NAME_CHARS] = 0;
	config.description[CONFIG_DESCRIPTION_CHARS] = 0;
	config.password[CONFIG_PASSWORD_CHARS] = 0;
	return true;
}

void WriteServerConfig(const ServerConfig& config)
{
	Players.BuildLocalUserDir();

	char path[1024] = {};
	Players.MakeLocalUserPath(path, CONFIG_FILE);

	FILE* file = fopen(path, "wb");
	if (file != nullptr)
	{
		const int version = CONFIG_VERSION;
		fwrite(&version, sizeof(version), 1, file);
		fwrite(config.name, sizeof(config.name), 1, file);
		fwrite(config.description, sizeof(config.description), 1, file);
		fwrite(config.password, sizeof(config.password), 1, file);
		fwrite(&config.allow_new_players, 1, 1, file);
		fwrite(&config.internet_accessible, 1, 1, file);
		fwrite(&config.max_players, sizeof(config.max_players), 1, file);
		fwrite(&config.allow_pvp, 1, 1, file);
		fwrite(&config.multiple_characters, 1, 1, file);
		fclose(file);
	}
}

// Copies a command-line string into a fixed field, truncating like the
// dialog's length limit did.
static void SetField(wchar_t* field, size_t chars, const std::wstring& value)
{
	wcsncpy(field, value.c_str(), chars);
	field[chars] = 0;
}

void ApplyServerConfigOverrides(ServerConfig& config, const ServerConfigOverrides& overrides)
{
	if (overrides.name)
	{
		SetField(config.name, CONFIG_NAME_CHARS, *overrides.name);
	}
	if (overrides.description)
	{
		SetField(config.description, CONFIG_DESCRIPTION_CHARS, *overrides.description);
	}
	if (overrides.password)
	{
		SetField(config.password, CONFIG_PASSWORD_CHARS, *overrides.password);
	}
	if (overrides.max_players)
	{
		config.max_players = *overrides.max_players;
	}
	if (overrides.allow_new_players)
	{
		config.allow_new_players = *overrides.allow_new_players ? 1 : 0;
	}
	if (overrides.internet_accessible)
	{
		config.internet_accessible = *overrides.internet_accessible ? 1 : 0;
	}
	if (overrides.allow_pvp)
	{
		config.allow_pvp = *overrides.allow_pvp ? 1 : 0;
	}
	if (overrides.multiple_characters)
	{
		config.multiple_characters = *overrides.multiple_characters ? 1 : 0;
	}
}

bool ValidateServerConfig(const ServerConfig& config)
{
	const ErrorCode error(ERR_GENERAL, SEV_ERROR);

	if (config.max_players < CONFIG_MIN_PLAYERS || config.max_players > CONFIG_MAX_PLAYERS)
	{
		ServerLogf(error, "Please check the number of people that you want to let play at one time.  That number must be between %d and %d.", CONFIG_MIN_PLAYERS, CONFIG_MAX_PLAYERS);
		return false;
	}
	if (config.name[0] == 0)
	{
		ServerLogf(error, "You must provide a name for your server (-name:<name>).");
		return false;
	}
	return true;
}
