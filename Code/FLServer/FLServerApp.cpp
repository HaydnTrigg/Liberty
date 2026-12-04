#include "FLServer.h"

#include <mmsystem.h>
#include <shellapi.h>
#include <stdio.h>
#include <stdlib.h>
#include <sys/timeb.h>
#include <time.h>

/*
 * FLServerApp.cpp
 *
 * Startup, the worker threads and shutdown.
 *
 * Threads:
 *   - main thread: configuration, IServerImpl::Startup, then once a second
 *     the transport statistics and the console title until Ctrl+C.
 *   - logic thread: runs the server at 30 Hz under the server mutex.
 *   - list server thread: keeps the session registered with the global
 *     server list (GUN) once a second.
 */

FLServerApp* g_app = nullptr;

// The client refuses to host a local game while a dedicated server is up.
static HANDLE s_coopMutex = CreateMutexA(nullptr, FALSE, "LibertyCoopMutex");

// Held by the logic thread while it runs a server frame.
static HANDLE s_serverMutex = CreateMutexA(nullptr, FALSE, nullptr);

// Serialises access to the list server connection (FLServerApp::m_gun).
static HANDLE s_gunMutex = CreateMutexA(nullptr, FALSE, nullptr);

static HANDLE s_stopEvent = CreateEventA(nullptr, TRUE, FALSE, nullptr);
static HANDLE s_exitedEvent = CreateEventA(nullptr, TRUE, FALSE, nullptr);

static volatile LONG s_running = 0;
static HANDLE s_logicThread = nullptr;
static HANDLE s_gunThread = nullptr;
static int s_gunStatus = 0;
static int s_frame = 0;

// Target frame time of the logic thread and the frame time worth a warning.
static const float FRAME_PERIOD = 1.0f / 30.0f;
static const float FRAME_PERIOD_WARNING = 0.25f;

// How long the logic thread gets to finish its frame on shutdown.
static const DWORD LOGIC_THREAD_EXIT_TIMEOUT = 60000;

enum
{
	LOAD_SAMPLES = 64,
	INITIAL_LOAD = 33,
	MAX_TRACKED_CLIENTS = 16,
};

// Frame times and statistics published by the logic thread for the title bar.
static CRITICAL_SECTION s_statsLock;
static int s_loadSamples[LOAD_SAMPLES];
static int s_loadIndex = 0;
static ServerStats s_stats;

static const char* const INI_HEADER_GAME = "Liberty";

// The server has no loading screen; the engine still wants one registered.
class NullLoadingScreen : public ILoadingScreen
{
public:
	virtual void refresh() {}
};
static NullLoadingScreen s_loadingScreen;

static bool ComInitialized(HRESULT result)
{
	return result == S_OK || result == S_FALSE;
}

// Logs a status line regardless of the configured console verbosity.
static void LogStatus(const char* text)
{
	const int level = g_app->m_settings.m_logLevel;
	g_app->m_settings.SetLogLevel(SEV_TRACE_1);
	ServerLogf(ErrorCode(ERR_GENERAL, SEV_TRACE_1), "%s", text);
	g_app->m_settings.SetLogLevel(level);
}

static std::string ToAnsi(const wchar_t* text)
{
	const int size = WideCharToMultiByte(CP_ACP, 0, text, -1, nullptr, 0, nullptr, nullptr);
	std::string result(size > 0 ? size - 1 : 0, '\0');
	if (size > 1)
	{
		WideCharToMultiByte(CP_ACP, 0, text, -1, &result[0], size, nullptr, nullptr);
	}
	return result;
}

// Ctrl+C / Ctrl+Break / closing the console window all shut the server down.
static BOOL WINAPI ConsoleCtrlHandler(DWORD type)
{
	SetEvent(s_stopEvent);

	if (type == CTRL_CLOSE_EVENT || type == CTRL_LOGOFF_EVENT || type == CTRL_SHUTDOWN_EVENT)
	{
		// The process ends when this handler returns; let the shutdown run.
		WaitForSingleObject(s_exitedEvent, INFINITE);
	}
	return TRUE;
}

//-----------------------------------------------------------------------------
// Worker threads
//-----------------------------------------------------------------------------

static DWORD WINAPI LogicThreadProc(LPVOID)
{
	const HRESULT com = CoInitialize(nullptr);

	LoadMotd();

	ApplyFloatingPointMode(g_app->m_settings.m_fpuExceptions);
	LogStatus("Server running, ready for log in.");

	__int64 last = Timing::read_ticks();
	srand(timeGetTime());

	while (s_running != 0)
	{
		const __int64 now = Timing::read_ticks();
		const __int64 delta = now - last;
		const double elapsed = Timing::seconds(delta);

		if (elapsed < FRAME_PERIOD)
		{
			SleepEx(static_cast<DWORD>((FRAME_PERIOD - elapsed) * 1000.0), FALSE);
		}
		else if (elapsed > FRAME_PERIOD_WARNING)
		{
			ServerLogf(ErrorCode(ERR_GENERAL, SEV_TRACE_1), "%d: %f", s_frame, elapsed);
		}

		const DWORD frame_start = timeGetTime();
		WaitForServerRunPermission();
		last = now;
		Timing::read();

		WaitForSingleObject(s_serverMutex, INFINITE);
		Server.IServerImpl::Update();
		Timing::UpdateGlobalTime(elapsed);
		Server.IServerImpl::ElapseTime(static_cast<float>(elapsed));
		ReleaseMutex(s_serverMutex);

		Timing::read();
		++s_frame;
		GiveClientRunPermission();

		const DWORD frame_end = timeGetTime();

		ServerStats stats;
		Server.GetServerStats(stats);

		EnterCriticalSection(&s_statsLock);
		s_loadSamples[s_loadIndex] = static_cast<int>(frame_end - frame_start);
		if (++s_loadIndex >= LOAD_SAMPLES)
		{
			s_loadIndex = 0;
		}
		s_stats = stats;
		LeaveCriticalSection(&s_statsLock);
	}

	if (ComInitialized(com))
	{
		CoUninitialize();
	}
	return 0;
}

static DWORD WINAPI ListServerThreadProc(LPVOID)
{
	const HRESULT com = CoInitialize(nullptr);
	const ErrorCode notice(ERR_GENERAL, SEV_TRACE_1);

	while (s_running != 0)
	{
		WaitForSingleObject(s_gunMutex, INFINITE);

		CGunWrapper* gun = g_app->m_gun;
		if (gun == nullptr)
		{
			wchar_t version[64];
			_snwprintf(version, 64, L"%d", VersionPacked());

			ServerSettings& settings = g_app->m_settings;
			gun = new CGunWrapper(
				"..\\exe\\gundll.dll",
				settings.m_appGuid,
				settings.m_listServerHost.c_str(),
				settings.m_listServerPort,
				reinterpret_cast<unsigned short*>(version));
			g_app->m_gun = gun;
		}

		g_app->m_gun->Update();
		g_app->m_gun->DispatchQueue();

		const int status = g_app->m_gun->GetStatus();
		if (status != s_gunStatus)
		{
			s_gunStatus = status;
			switch (status)
			{
			case IGunConnection::STATUS_CONNECTING:
				ServerLogf(notice, "Connecting to list server...");
				break;

			case IGunConnection::STATUS_CONNECTED:
				ServerLogf(notice, "Established connection to list server...");
				ServerLogf(notice, "Sending game information to list server...");
				g_app->PublishGameOptions();
				break;

			case IGunConnection::STATUS_LOST:
				ServerLogf(notice, "Lost connection to list server...");
				delete gun;
				g_app->m_gun = nullptr;
				break;

			case IGunConnection::STATUS_FAILED:
				ServerLogf(notice, "Failed to make connection to list server...");
				break;
			}
		}

		ReleaseMutex(s_gunMutex);
		Sleep(1000);
	}

	if (ComInitialized(com))
	{
		CoUninitialize();
	}
	return 0;
}

//-----------------------------------------------------------------------------
// FLServerApp
//-----------------------------------------------------------------------------

FLServerApp::FLServerApp()
	: m_gun(nullptr)
	, m_bandwidthLog(nullptr)
{
	InitializeCriticalSection(&s_statsLock);
	for (int& sample : s_loadSamples)
	{
		sample = INITIAL_LOAD;
	}
	memset(&s_stats, 0, sizeof(s_stats));
	g_app = this;
}

FLServerApp::~FLServerApp()
{
	CloseBandwidthLog();
	DeleteCriticalSection(&s_statsLock);
	g_app = nullptr;
}

static void PrintUsage()
{
	printf(
		"LibertyServer [options]\n"
		"\n"
		"Session (remembered in LibertyServer.cfg; given values replace the stored ones):\n"
		"  -name:<text>          server name (required the first time)\n"
		"  -description:<text>   server description\n"
		"  -password:<text>      join password (empty for none)\n"
		"  -players:<1-128>      player limit\n"
		"  -newplayers:<0|1>     allow new players\n"
		"  -internet:<0|1>       publish the session on the list server\n"
		"  -pvp:<0|1>            allow players to harm other players\n"
		"  -multichar:<0|1>      let an account play several characters at once,\n"
		"                        one per client (default 1)\n"
		"\n"
		"Console:\n"
		"  -s<1-7>               log verbosity (default 4)\n"
		"  -e<c>                 also show messages of error kind <c>\n"
		"  -l<file>              copy the log to a file\n"
		"  -b[file]              write per-second transport statistics\n"
		"  -p<port>              listen port\n"
		"  -x[+|-]               enable/disable floating point exceptions\n"
		"\n"
		"Press Ctrl+C to shut the server down.\n");
}

// Matches "<option>:<value>" without regard to case; returns the value.
static const wchar_t* MatchOption(const wchar_t* param, const wchar_t* option)
{
	const size_t length = wcslen(option);
	if (_wcsnicmp(param, option, length) == 0 && param[length] == L':')
	{
		return param + length + 1;
	}
	return nullptr;
}

static bool ParseFlag(const wchar_t* value)
{
	return _wcsicmp(value, L"1") == 0 || _wcsicmp(value, L"yes") == 0 || _wcsicmp(value, L"on") == 0 || _wcsicmp(value, L"true") == 0;
}

/*
 * Session switches use the long "-name:value" form; the console switches are
 * the original single-letter ones (-b -e -l -p -s -x).
 */
void FLServerApp::ParseParam(const wchar_t* param)
{
	// Reported under the general kind so that it is shown with the default
	// console filter (the original used ERR_BADPARAM, which it filtered out).
	const ErrorCode warning(ERR_GENERAL, SEV_WARNING);
	const wchar_t* value;

	if ((value = MatchOption(param, L"name")) != nullptr)
	{
		m_overrides.name = value;
		return;
	}
	if ((value = MatchOption(param, L"description")) != nullptr)
	{
		m_overrides.description = value;
		return;
	}
	if ((value = MatchOption(param, L"password")) != nullptr)
	{
		m_overrides.password = value;
		return;
	}
	if ((value = MatchOption(param, L"players")) != nullptr)
	{
		m_overrides.max_players = _wtoi(value);
		return;
	}
	if ((value = MatchOption(param, L"newplayers")) != nullptr)
	{
		m_overrides.allow_new_players = ParseFlag(value);
		return;
	}
	if ((value = MatchOption(param, L"internet")) != nullptr)
	{
		m_overrides.internet_accessible = ParseFlag(value);
		return;
	}
	if ((value = MatchOption(param, L"pvp")) != nullptr)
	{
		m_overrides.allow_pvp = ParseFlag(value);
		return;
	}
	if ((value = MatchOption(param, L"multichar")) != nullptr)
	{
		m_overrides.multiple_characters = ParseFlag(value);
		return;
	}

	const std::string text = ToAnsi(param);
	const char* rest = text.c_str() + 1;

	switch (text[0])
	{
	case 'B':
	case 'b':
		if (*rest != 0)
		{
			m_settings.SetBandwidthLog(rest);
		}
		else
		{
			char name[256];
			sprintf(name, "LibertyServerBWLog-%u.txt", static_cast<unsigned int>(time(nullptr)));
			m_settings.SetBandwidthLog(name);
		}
		return;

	case 'E':
	case 'e':
		m_settings.AddLogKind(*rest);
		return;

	case 'L':
	case 'l':
		if (!m_settings.OpenLogFile(rest))
		{
			ServerLogf(warning, "Could not open the log file: %s", rest);
		}
		return;

	case 'P':
	case 'p':
		m_settings.SetPort(atoi(rest));
		return;

	case 'S':
	case 's':
	{
		const int level = atoi(rest);
		if (!m_settings.SetLogLevel(level))
		{
			ServerLogf(warning, "Could not set the log severity: %d (bad value)", level);
		}
		return;
	}

	case 'X':
	case 'x':
		if (*rest == '+' || *rest == 0)
		{
			m_settings.m_fpuExceptions = true;
		}
		else if (*rest == '-')
		{
			m_settings.m_fpuExceptions = false;
		}
		return;

	case 'C':
	case 'c':
		// The stored configuration is always used; nothing to do.
		if (*rest == 0)
		{
			return;
		}
		break;
	}

	ServerLogf(warning, "Unknown command line parameter: %s", text.c_str());
}

FLServerApp::ParseResult FLServerApp::ParseCommandLine(int argc, wchar_t** argv)
{
	for (int index = 1; index < argc; ++index)
	{
		const wchar_t* param = argv[index];
		if (param[0] != L'-' && param[0] != L'/')
		{
			ServerLogf(ErrorCode(ERR_GENERAL, SEV_WARNING), "Unknown command line parameter: %s", ToAnsi(param).c_str());
			continue;
		}

		++param;
		if (wcscmp(param, L"?") == 0 || _wcsicmp(param, L"help") == 0)
		{
			PrintUsage();
			return PARSE_EXIT;
		}
		ParseParam(param);
	}
	return PARSE_RUN;
}

// Reads the settings the server front end cares about from an INI file.
// Returns true when the file named a data path.
bool FLServerApp::LoadIni(const char* path)
{
	INI_Reader ini;
	bool found_data = false;

	if (ini.open(path, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header(INI_HEADER_GAME))
			{
				while (ini.read_value())
				{
					if (ini.is_value("Data path"))
					{
						DALib::OpenData(ini.get_value_string());
						found_data = true;
					}
					else if (ini.is_value("AppGUID"))
					{
						GUID guid;
						m_settings.SetAppGuid(ParseGUID(ini.get_value_string(), &guid));
					}
				}
			}
			else if (ini.is_header("ListServer"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("hostname"))
					{
						m_settings.SetListServerHost(ini.get_value_string());
					}
					else if (ini.is_value("port"))
					{
						m_settings.SetListServerPort(static_cast<int>(ini.get_value_float(0)));
					}
				}
			}
		}
	}

	return found_data;
}

// Stored configuration + command line -> settings; the result is stored again.
bool FLServerApp::ConfigureSession()
{
	ServerConfig config;
	DefaultServerConfig(config);
	ReadServerConfig(config);
	ApplyServerConfigOverrides(config, m_overrides);

	if (!ValidateServerConfig(config))
	{
		return false;
	}

	m_settings.SetMaxPlayers(config.max_players);
	m_settings.m_description = config.description;
	m_settings.m_serverName = config.name;
	m_settings.SetAllowNewPlayers(config.allow_new_players != 0);
	m_settings.m_internetAccessible = config.internet_accessible != 0;
	m_settings.m_password = config.password;
	m_settings.SetAllowPvp(config.allow_pvp != 0);
	m_settings.SetMultipleCharacters(config.multiple_characters != 0);

	WriteServerConfig(config);

	ServerLogf(
		ErrorCode(ERR_GENERAL, SEV_TRACE_1),
		"Session \"%S\": %d players, password %s, new players %s, PvP %s, several characters per account %s, internet %s.",
		config.name,
		config.max_players,
		config.password[0] != 0 ? "set" : "none",
		config.allow_new_players ? "allowed" : "refused",
		config.allow_pvp ? "on" : "off",
		config.multiple_characters ? "on" : "off",
		config.internet_accessible ? "on" : "off");
	return true;
}

// Starts the logic and list server threads and hands the session parameters
// to the network layer.
void FLServerApp::StartWorkerThreads()
{
	InterlockedExchange(&s_running, 1);
	LogStatus("Starting logic thread...");

	s_logicThread = CreateThread(nullptr, 0, LogicThreadProc, nullptr, 0, nullptr);
	if (s_logicThread == nullptr)
	{
		InterlockedExchange(&s_running, 0);
		return;
	}
	s_gunThread = CreateThread(nullptr, 0, ListServerThreadProc, nullptr, 0, nullptr);

	SetRemoteClientSessionName(AsU16(m_settings.m_serverName.c_str()));
	SetRemoteClientPassword(AsU16(m_settings.m_password.c_str()));
	SetRemoteClientResponseData(
		m_settings.GetAllowPvp(),
		m_settings.GetAllowNewPlayers(),
		VersionPacked(),
		AsU16(m_settings.m_description.c_str()),
		Server.IServerImpl::GetServerID(),
		Server.IServerImpl::GetServerSig());
}

// Publishes the session on the global server list.
bool FLServerApp::PublishGameOptions()
{
	if (!m_settings.m_internetAccessible)
	{
		return true;
	}

	bool published = false;
	WaitForSingleObject(s_gunMutex, INFINITE);

	IGunHost* host = m_gun != nullptr ? m_gun->GetHost() : nullptr;
	if (host != nullptr && host->HostGame(m_settings.m_serverName.c_str()) == S_OK)
	{
		// "port[,port...]:max players:password:pvp:new players:signature:id"
		wchar_t options[1024];
		wchar_t* cursor = options;
		wchar_t* const end = options + 1024;
		*cursor = 0;

		std::vector<unsigned long> ports;
		GetRemoteClientPort(ports);
		for (auto port = ports.begin(); port != ports.end(); )
		{
			cursor += _snwprintf(cursor, end - cursor, L"%u", *port);
			if (++port == ports.end())
			{
				break;
			}
			wcscat(cursor, L",");
			++cursor;
		}

		const unsigned int server_id = Server.IServerImpl::GetServerID();
		const char* server_sig = Server.IServerImpl::GetServerSig();
		_snwprintf(
			cursor,
			end - cursor,
			L":%d:%d:%d:%d:%S:%d",
			m_settings.m_startup.maxPlayers,
			m_settings.m_password.empty() ? 0 : 1,
			m_settings.GetAllowPvp() ? 1 : 0,
			m_settings.GetAllowNewPlayers() ? 1 : 0,
			server_sig,
			server_id);
		options[1023] = 0;

		host->SetProperty(0, "GameOpts", options);
		host->SetProperty(0, "GameDesc", m_settings.m_description.c_str());
		published = true;
	}

	ReleaseMutex(s_gunMutex);
	return published;
}

// Stops the worker threads and shuts the server down.
void FLServerApp::Shutdown()
{
	LogStatus("Please wait while the server shuts down...");

	if (s_running != 0)
	{
		InterlockedExchange(&s_running, 0);

		if (s_logicThread != nullptr)
		{
			if (WaitForSingleObject(s_logicThread, LOGIC_THREAD_EXIT_TIMEOUT) == WAIT_TIMEOUT)
			{
				TerminateThread(s_logicThread, 0);
			}
			CloseHandle(s_logicThread);
			s_logicThread = nullptr;
		}

		if (s_gunThread != nullptr)
		{
			WaitForSingleObject(s_gunThread, INFINITE);
			CloseHandle(s_gunThread);
			s_gunThread = nullptr;
		}
	}

	WaitForSingleObject(s_gunMutex, INFINITE);
	delete m_gun;
	m_gun = nullptr;
	ReleaseMutex(s_gunMutex);

	Server.IServerImpl::Shutdown();
}

void FLServerApp::OpenBandwidthLog()
{
	CloseBandwidthLog();

	if (m_settings.m_bandwidthLog[0] == 0)
	{
		return;
	}

	m_bandwidthLog = fopen(m_settings.m_bandwidthLog, "wt");
	if (m_bandwidthLog != nullptr)
	{
		fprintf(m_bandwidthLog, "Timestamp,Connection Count");
		for (int client = 1; client <= MAX_TRACKED_CLIENTS; ++client)
		{
			fprintf(m_bandwidthLog, ", Bytes Xmit %d, Bytes Recv %d, Packets Xmit %d, Packets Recv %d", client, client, client, client);
		}
		fprintf(m_bandwidthLog, "\n");
	}
}

void FLServerApp::CloseBandwidthLog()
{
	if (m_bandwidthLog != nullptr)
	{
		fclose(m_bandwidthLog);
		m_bandwidthLog = nullptr;
	}
}

// Once a second: per-connection transport counters for the -b log.
void FLServerApp::SampleBandwidth()
{
	static client_stats_t stats[MAX_TRACKED_CLIENTS];
	static client_stats_t previous[MAX_TRACKED_CLIENTS];

	int clients = GetNumClients();
	if (m_bandwidthLog == nullptr || clients == 0 || clients > MAX_TRACKED_CLIENTS)
	{
		return;
	}

	struct _timeb now;
	_ftime(&now);
	fprintf(m_bandwidthLog, "%d.%04d, %d", static_cast<int>(now.time), now.millitm, clients);

	GetClientStats(stats, &clients);
	for (int client = 0; client < MAX_TRACKED_CLIENTS; ++client)
	{
		fprintf(
			m_bandwidthLog,
			", %d, %d, %d, %d",
			stats[client].bytes_sent - previous[client].bytes_sent,
			stats[client].bytes_received - previous[client].bytes_received,
			stats[client].packets_sent - previous[client].packets_sent,
			stats[client].packets_received - previous[client].packets_received);
	}
	fprintf(m_bandwidthLog, "\n");
	fflush(m_bandwidthLog);

	memcpy(previous, stats, sizeof(previous));
}

// Console title: session name, player count and the average frame time.
void FLServerApp::UpdateTitle()
{
	int total = 0;
	ServerStats stats;

	EnterCriticalSection(&s_statsLock);
	for (int sample : s_loadSamples)
	{
		total += sample;
	}
	stats = s_stats;
	LeaveCriticalSection(&s_statsLock);

	wchar_t title[256];
	_snwprintf(
		title,
		256,
		L"LibertyServer - %s - Players: %d/%d - Load: %d msec",
		m_settings.m_serverName.c_str(),
		stats.players,
		m_settings.m_startup.maxPlayers,
		total / LOAD_SAMPLES);
	title[255] = 0;
	SetConsoleTitleW(title);
}

int FLServerApp::Run(int argc, wchar_t** argv)
{
	InstallServerLog();

	char module_path[MAX_PATH] = {};
	GetModuleFileNameA(nullptr, module_path, MAX_PATH);

	U32 major = 0;
	U32 minor = 0;
	U32 build = 0;
	if (DACOM_GetDllVersion(module_path, &major, &minor, &build) != GR_OK)
	{
		major = 1;
		minor = 0;
		build = 11;
	}
	SetVersion(major, minor, build);

	SetIsMPServer(true);

	m_settings.SetPort(0);
	m_settings.SetMaxPlayers(16);

	if (ParseCommandLine(argc, argv) == PARSE_EXIT)
	{
		RemoveServerLog();
		return 0;
	}
	ApplyFloatingPointMode(m_settings.m_fpuExceptions);

	char banner[128];
	sprintf(banner, "LibertyServer Version %d.%d Build %d", VersionMajor(), VersionMinor(), VersionBuild());
	LogStatus(banner);
	SetConsoleTitleA("LibertyServer");
	SetConsoleCtrlHandler(ConsoleCtrlHandler, TRUE);

	RegisterLoadingScreen(&s_loadingScreen);
	m_settings.SetIniPaths(module_path);
	m_settings.SetRemoteClientDll("RemoteClient.dll");

	LogStatus("Loading initial data...");

	int result = 1;
	const HRESULT com = CoInitialize(nullptr);

	if (!DALib::Startup(nullptr, "DACOMsrv.ini"))
	{
		ServerLogf(ErrorCode(ERR_GENERAL, SEV_ERROR), "Could not start the engine (DACOMsrv.ini).");
	}
	else
	{
		LoadIni(m_settings.m_iniPath);
		LoadIni(m_settings.m_localIniPath);

		if (ConfigureSession())
		{
			SetServerLogFunction(ServerLogf);

			if (Server.IServerImpl::Startup(m_settings.m_startup))
			{
				result = 0;
				if (WaitForSingleObject(s_stopEvent, 0) == WAIT_TIMEOUT)
				{
					StartWorkerThreads();
					OpenBandwidthLog();
					LogStatus("Press Ctrl+C to shut the server down.");

					while (WaitForSingleObject(s_stopEvent, 1000) == WAIT_TIMEOUT)
					{
						SampleBandwidth();
						UpdateTitle();
					}
				}
			}
			else
			{
				ServerLogf(ErrorCode(ERR_GENERAL, SEV_ERROR), "The server failed to start.");
			}

			Shutdown();
		}
	}

	DALib::CloseData();
	DALib::Shutdown(nullptr);
	CloseBandwidthLog();

	if (ComInitialized(com))
	{
		CoUninitialize();
	}

	LogStatus("Server stopped.");
	RemoveServerLog();
	SetEvent(s_exitedEvent);
	return result;
}
