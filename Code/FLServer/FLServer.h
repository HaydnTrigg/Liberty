#pragma once

#include <windows.h>
#include <DACOM.h>

#include <Common/Common.h>
#include <Core/Utf16.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <DALib/DPServer.h>
#include <DALib/GunWrapper.h>
#include <RemoteClient/RemoteClient.h>
#include <Server/PlayerDB.h>
#include <Server/Server.h>

#include <optional>
#include <string>
#include <vector>

#include "ServerSettings.h"

/*
 * FLServer.h
 *
 * The dedicated server as a console program. The shipped FLServer.exe is an
 * MFC application with a log window, a status page and account/chat dialogs;
 * this version keeps its server-side behaviour (configuration, startup, the
 * logic and list-server threads, shutdown) and writes the log to the console.
 */

//-----------------------------------------------------------------------------
// Version, read from the executable's version resource at startup.
//-----------------------------------------------------------------------------

void SetVersion(unsigned int major, unsigned int minor, unsigned int build);
int VersionPacked();	// (major << 24) | (minor << 16) | build
int VersionMajor();
int VersionMinor();
int VersionBuild();

//-----------------------------------------------------------------------------
// Logging (ServerLog.cpp)
//-----------------------------------------------------------------------------

// The server's error handler: installed as DACOM's FDUMP and as RemoteClient's
// log sink. Messages within the configured verbosity go to the console.
int __cdecl ServerLogf(ErrorCode code, const char* format, ...);
void InstallServerLog();
void RemoveServerLog();

//-----------------------------------------------------------------------------
// Session configuration, remembered in LibertyServer.cfg (ServerConfig.cpp)
//-----------------------------------------------------------------------------

enum
{
	CONFIG_NAME_CHARS = 32,
	CONFIG_DESCRIPTION_CHARS = 128,
	CONFIG_PASSWORD_CHARS = 16,
	CONFIG_MIN_PLAYERS = 1,
	CONFIG_MAX_PLAYERS = 128,
};

struct ServerConfig
{
	int version;
	wchar_t name[CONFIG_NAME_CHARS + 1];
	wchar_t description[CONFIG_DESCRIPTION_CHARS + 1];
	wchar_t password[CONFIG_PASSWORD_CHARS + 1];
	unsigned char allow_new_players;
	unsigned char internet_accessible;
	int max_players;
	unsigned char allow_pvp;
	unsigned char multiple_characters;	// an account may play several characters at once
};

// Values given on the command line; they replace the stored ones.
struct ServerConfigOverrides
{
	std::optional<std::wstring> name;
	std::optional<std::wstring> description;
	std::optional<std::wstring> password;
	std::optional<int> max_players;
	std::optional<bool> allow_new_players;
	std::optional<bool> internet_accessible;
	std::optional<bool> allow_pvp;
	std::optional<bool> multiple_characters;
};

void DefaultServerConfig(ServerConfig& config);
bool ReadServerConfig(ServerConfig& config);
void WriteServerConfig(const ServerConfig& config);
void ApplyServerConfigOverrides(ServerConfig& config, const ServerConfigOverrides& overrides);
bool ValidateServerConfig(const ServerConfig& config);

//-----------------------------------------------------------------------------
// Misc (Support.cpp)
//-----------------------------------------------------------------------------

// Message of the day ("Server News"), stored in motd.dat in the account folder.
void LoadMotd();

void ApplyFloatingPointMode(bool exceptions);

//-----------------------------------------------------------------------------
// The server application
//-----------------------------------------------------------------------------

class FLServerApp
{
public:
	FLServerApp();
	~FLServerApp();

	int Run(int argc, wchar_t** argv);
	bool PublishGameOptions();

	ServerSettings m_settings;
	CGunWrapper* m_gun;			// list server connection, owned by the list server thread

private:
	enum ParseResult { PARSE_RUN, PARSE_EXIT };

	ParseResult ParseCommandLine(int argc, wchar_t** argv);
	void ParseParam(const wchar_t* param);
	bool LoadIni(const char* path);
	bool ConfigureSession();
	void StartWorkerThreads();
	void Shutdown();
	void SampleBandwidth();
	void UpdateTitle();
	void OpenBandwidthLog();
	void CloseBandwidthLog();

	ServerConfigOverrides m_overrides;
	FILE* m_bandwidthLog;
};

extern FLServerApp* g_app;
