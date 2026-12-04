#pragma once

#include <stdio.h>

#include <string>
#include <vector>

#include <windows.h>

#include <Server/Server.h>

/*
 * ServerSettings.h
 *
 * The server's configuration block: paths derived from the EXE location,
 * console/log options from the command line, list-server settings from the
 * INI file and the session options from LibertyServer.cfg.
 */
class ServerSettings
{
public:
	ServerSettings();
	~ServerSettings();

	// Paths
	bool SetIniPaths(const char* module_path);
	bool SetRemoteClientDll(const char* dll_name);
	void SetBandwidthLog(const char* file_name);

	// Console / log
	bool OpenLogFile(const char* file_name);
	bool CloseLogFile();
	bool WriteLog(const char* text, int length);
	bool AddLogKind(int kind);
	bool SetLogLevel(int level);

	// List server
	bool SetAppGuid(const GUID* guid);
	bool SetListServerHost(const char* host);
	bool SetListServerPort(int port);

	// Session
	bool SetMaxPlayers(int count);
	bool SetPort(int port);
	bool SetAllowNewPlayers(bool allow);
	bool SetAllowPvp(bool allow);
	void SetMultipleCharacters(bool allow) { m_startup.multipleCharacters = allow; }

	bool GetAllowNewPlayers() const { return m_startup.allowNewPlayers; }
	bool GetAllowPvp() const { return m_startup.allowPvp; }

	char m_iniName[260];			// "Liberty.ini"
	char m_bandwidthLog[260];		// -b: per-second transport statistics file
	char m_dir[256];
	char m_drive[3];
	char m_iniPath[260];
	char m_localIniPath[260];		// "SrvLocal-<ini name>", per-machine overrides
	std::wstring m_serverName;
	std::wstring m_description;
	std::wstring m_password;
	bool m_internetAccessible;		// publish the session on the list server
	std::string m_listServerHost;
	int m_listServerPort;
	FILE* m_logFile;				// -l
	std::vector<int> m_logKinds;	// error kinds shown in the console
	int m_logLevel;					// highest severity shown in the console
	GUID m_appGuid;
	SStartupInfo m_startup;
	bool m_logFileOpen;
	bool m_fpuExceptions;			// -x
};
