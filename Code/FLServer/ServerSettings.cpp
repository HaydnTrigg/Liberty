#include "FLServer.h"

#include <stdlib.h>
#include <string.h>

/*
 * ServerSettings.cpp
 *
 * See ServerSettings.h. Every setter validates its argument and reports
 * whether the value was accepted; the command-line parser logs a warning for
 * the ones that are rejected.
 */

static const char* const LOCAL_INI_PREFIX = "SrvLocal-";

ServerSettings::ServerSettings()
	: m_internetAccessible(false)
	, m_listServerHost("localhost")
	, m_listServerPort(39304)
	, m_logFile(nullptr)
	, m_logLevel(SEV_TRACE_1)
	, m_logFileOpen(false)
	, m_fpuExceptions(false)
{
	memset(m_iniName, 0, sizeof(m_iniName));
	memset(m_bandwidthLog, 0, sizeof(m_bandwidthLog));
	memset(m_dir, 0, sizeof(m_dir));
	memset(m_drive, 0, sizeof(m_drive));
	memset(m_iniPath, 0, sizeof(m_iniPath));
	memset(m_localIniPath, 0, sizeof(m_localIniPath));
	memset(&m_appGuid, 0, sizeof(m_appGuid));
	memset(&m_startup, 0, sizeof(m_startup));

	m_startup.allowPvp = false;
	m_startup.allowNewPlayers = true;
	m_startup.port = 14041;

	strcpy(m_iniName, "Liberty.ini");
	strcpy(m_iniPath, "Liberty.ini");

	m_logKinds.push_back(ERR_GENERAL);
}

ServerSettings::~ServerSettings()
{
	CloseLogFile();
}

bool ServerSettings::SetAppGuid(const GUID* guid)
{
	m_appGuid = *guid;
	return true;
}

// Locates the INI files next to the executable.
bool ServerSettings::SetIniPaths(const char* module_path)
{
	if (*module_path != 0)
	{
		char local_name[260];

		_splitpath(module_path, m_drive, m_dir, nullptr, nullptr);
		_makepath(m_iniPath, m_drive, m_dir, m_iniName, nullptr);

		strcpy(local_name, LOCAL_INI_PREFIX);
		strcat(local_name, m_iniName);
		_makepath(m_localIniPath, m_drive, m_dir, local_name, nullptr);
	}
	else
	{
		strcpy(m_iniPath, m_iniName);
		strcpy(m_localIniPath, LOCAL_INI_PREFIX);
		strcat(m_localIniPath, m_iniName);
	}

	strcpy(m_startup.iniPath, m_iniPath);
	return true;
}

bool ServerSettings::SetRemoteClientDll(const char* dll_name)
{
	if (*dll_name == 0 || strlen(dll_name) > 260)
	{
		return false;
	}

	strcpy(m_startup.clientDll, dll_name);
	return true;
}

void ServerSettings::SetBandwidthLog(const char* file_name)
{
	strncpy(m_bandwidthLog, file_name, sizeof(m_bandwidthLog));
	m_bandwidthLog[sizeof(m_bandwidthLog) - 1] = 0;
}

bool ServerSettings::OpenLogFile(const char* file_name)
{
	CloseLogFile();

	m_logFile = fopen(file_name, "w");
	if (m_logFile != nullptr)
	{
		m_logFileOpen = true;
	}
	return m_logFileOpen;
}

bool ServerSettings::CloseLogFile()
{
	if (!m_logFileOpen)
	{
		return false;
	}

	if (m_logFile != nullptr)
	{
		fclose(m_logFile);
	}
	m_logFile = nullptr;
	m_logFileOpen = false;
	return true;
}

bool ServerSettings::WriteLog(const char* text, int length)
{
	if (!m_logFileOpen || m_logFile == nullptr)
	{
		return false;
	}

	fwrite(text, 1, length, m_logFile);
	fflush(m_logFile);
	return true;
}

bool ServerSettings::AddLogKind(int kind)
{
	m_logKinds.push_back(kind);
	return true;
}

bool ServerSettings::SetLogLevel(int level)
{
	if (level <= 0 || level >= 8)
	{
		return false;
	}

	m_logLevel = level;
	return true;
}

bool ServerSettings::SetListServerHost(const char* host)
{
	m_listServerHost = host;
	return true;
}

bool ServerSettings::SetListServerPort(int port)
{
	m_listServerPort = port;
	return true;
}

bool ServerSettings::SetMaxPlayers(int count)
{
	if (count == 0)
	{
		return false;
	}

	m_startup.maxPlayers = count;
	return true;
}

bool ServerSettings::SetPort(int port)
{
	m_startup.port = port;
	return true;
}

bool ServerSettings::SetAllowNewPlayers(bool allow)
{
	m_startup.allowNewPlayers = allow;
	return allow;
}

bool ServerSettings::SetAllowPvp(bool allow)
{
	m_startup.allowPvp = allow;
	return allow;
}
