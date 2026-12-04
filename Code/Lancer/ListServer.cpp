#include <string.h>

#include <string>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <Server/IServer.h>

#include "Interface/Intro.h"
#include "ListServer.h"
#include "LoginMgr.h"
#include "Main.h"
#include "Product.h"
#include "network/ServerConnect.h"
#include "nn/NN_Chat.h"
#include "nn/NN_GeneralDialogs.h"
#include "nn/Player.h"
#include "space/IClientImpl.h"

/*
 * ListServer.cpp
 *
 * Joining a server and logging in: the CLoginMgr object, the server DLL
 * loaded (network/ServerConnect: the local server for single player,
 * RemoteServer.dll on line) and started, the login settings of the game ini
 * file, joining and logging in with their failures reported, the client
 * interface's login handlers (they hand the packets to loginMgr) and
 * HandleConnectError, which RemoteServer.dll looks up in the exe to report a
 * failed connection.
 */

CLoginMgr loginMgr;

namespace
{
	// The single player server's DLL ([Freelancer] local_server).
	char localServerDll[32] = "Server.dll";

	// What the server is started with: one player, PvP and new players
	// allowed, the port DirectPlay listens on.
	const int STARTUP_MAX_PLAYERS = 1;
	const int STARTUP_PORT = 14041;

	// The server's DLL loaded and started with the executable's path, the
	// game ini file and the startup values.
	bool ListServer_Connect(const char* iniFile)
	{
		RefreshLoadingProgress();
		ListServer_Disconnect();
		RefreshLoadingProgress();
		if (SinglePlayer())
		{
			ServerConnect::Connect(localServerDll);
			SetMultiPlayer(false);
		}
		else
		{
			ServerConnect::Connect("RemoteServer.dll");
			SetMultiPlayer(true);
		}
		RefreshLoadingProgress();
		g_pServer = ServerConnect::GetServer();
		g_pChatServer = ServerConnect::GetChatServer();
		if (g_pServer == nullptr)
		{
			return false;
		}

		SStartupInfo info = {};
		GetModuleFileNameA(exeModule, info.clientDll, MAX_PATH);
		info.maxPlayers = STARTUP_MAX_PLAYERS;
		info.allowNewPlayers = true;
		info.allowPvp = true;
		info.multipleCharacters = true;
		strcpy(info.iniPath, iniFile);
		info.port = STARTUP_PORT;
		return g_pServer->Startup(info);
	}
}

void IClientImpl::nullsub(unsigned int client)
{
	serverConnected = true;
	loginMgr.OnConnected(client);
}

void IClientImpl::Send_FLPACKET_SERVER_LOGINRESPONSE(unsigned int client, FLPACKET_LOGINRESPONSE& info)
{
	loginMgr.OnLoginResponse(client, info);
}

void IClientImpl::Send_FLPACKET_SERVER_CHARACTERINFO(unsigned int client, FLPACKET_CHARACTERINFO& info)
{
	loginMgr.OnCharacterInfo(info);
}

void IClientImpl::Send_FLPACKET_SERVER_CHARSELECTVERIFIED(unsigned int client, FLPACKET_CHARSELECTVERIFIED& info)
{
	loginMgr.OnCharacterSelectVerified(info);
}

void ListServer_Disconnect()
{
	if (!Intro_IsReturnPending())
	{
		Chat_Reset();
		if (g_pServer)
		{
			loginMgr.Logout();
			g_pServer->Shutdown();
			ServerConnect::Disconnect(g_pServer);
			g_pServer = nullptr;
			g_pChatServer = nullptr;
		}
		clientID = 0;
	}
	Player_ResetLists();
	CleanUpDatabases();
}

void ListServer_LoadSettings(const CommandLine& commandLine, const char* file)
{
	GUID guid = {};
	bool hasGuid = false;
	INI_Reader ini;
	ini.open(file, false);
	while (ini.read_header())
	{
		if (ini.is_header(PRODUCT_NAME))
		{
			while (ini.read_value())
			{
				if (ini.is_value("local_server"))
				{
					TStringCopy(localServerDll, sizeof(localServerDll), ini.get_value_string());
				}
				else if (ini.is_value("AppGUID"))
				{
					ParseGUID(ini.get_value_string(), &guid);
					hasGuid = true;
				}
			}
		}
		else if (ini.is_header("ListServer"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("hostname"))
				{
					loginMgr.SetListServerHost(ini.get_value_string());
				}
				else if (ini.is_value("port"))
				{
					loginMgr.SetListServerPort(static_cast<int>(ini.get_value_float(0)));
				}
			}
		}
		else if (ini.is_header("Login"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("name"))
				{
					loginMgr.accountName = reinterpret_cast<const wchar_t*>(ini.get_value_wstring());
				}
				else if (ini.is_value("pwd"))
				{
					loginMgr.password = reinterpret_cast<const wchar_t*>(ini.get_value_wstring());
				}
				else if (ini.is_value("char"))
				{
					loginMgr.SetCharacterName(reinterpret_cast<const wchar_t*>(ini.get_value_wstring()));
				}
			}
		}
	}
	if (hasGuid)
	{
		loginMgr.SetApplicationGUID(guid);
	}
}

extern "C" LANCER_DEC void HandleConnectError(int error)
{
	connectErrorCode = error;
}

bool ListServer_Join(const char* iniFile)
{
	RefreshLoadingProgress();
	Player_Reset();
	if (ListServer_Connect(iniFile))
	{
		switch (loginMgr.JoinServer(true))
		{
		case ANSWER_RECEIVED:
			return true;
		case ANSWER_SESSION_FULL:
			NN_GeneralDialogs_ShowError(0x73E, true, nullptr);
			break;
		case ANSWER_INVALID_PASSWORD:
			NN_GeneralDialogs_ShowError(0x73F, true, nullptr);
			break;
		default:
			// No connection could be made.
			if (!serverConnectionLost)
			{
				NN_GeneralDialogs_ShowError(0x73D, true, nullptr);
			}
			break;
		}
	}
	ListServer_Disconnect();
	return false;
}

bool ListServer_Login()
{
	if (!g_pServer)
	{
		return false;
	}

	// Single player logs in once more as a new player when there is none yet.
	int result;
	if (SinglePlayer())
	{
		loginMgr.newPlayer = false;
		result = loginMgr.Login();
		if (result != ANSWER_RECEIVED && loginMgr.loginResponse == LOGIN_NO_PLAYER)
		{
			loginMgr.newPlayer = true;
			result = loginMgr.Login();
		}
	}
	else
	{
		result = loginMgr.Login();
	}

	if (result == ANSWER_RECEIVED)
	{
		Chat_Reset();
		return true;
	}

	// The reason reported, unless the wait was cancelled (the shipped Login
	// turned that into ANSWER_NONE too).
	if (result != ANSWER_CANCELLED)
	{
		switch (loginMgr.loginResponse)
		{
		case LOGIN_BANNED:
			NN_GeneralDialogs_ShowError(0x742, true, nullptr);
			break;
		case LOGIN_IN_USE:
			NN_GeneralDialogs_ShowError(0x753, true, nullptr);
			break;
		case LOGIN_LOCKED:
			NN_GeneralDialogs_ShowError(0x743, true, nullptr);
			break;
		default:
			// The account name or the password is not valid.
			if (!serverConnectionLost)
			{
				NN_GeneralDialogs_ShowError(0x739, true, nullptr);
			}
			break;
		}
	}
	ListServer_Disconnect();
	return false;
}

bool ListServer_JoinAndLogin(const char* iniFile)
{
	if (ListServer_Join(iniFile))
	{
		return ListServer_Login();
	}
	return false;
}
