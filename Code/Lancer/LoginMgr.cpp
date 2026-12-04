// inet_addr is the shipped parser of address text (INADDR_NONE for anything
// but an IPv4 address).
#define _WINSOCK_DEPRECATED_NO_WARNINGS
#include <winsock2.h>

#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <wchar.h>

#include <algorithm>
#include <string>
#include <vector>

#include <Common/Common.h>
#include <Common/NewChar.h>
#include <Common/Reputation.h>
#include <Common/Timing.h>
#include <Core/LegacyCrt.h>
#include <Core/TempStr.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <Server/IServer.h>

#include "Interface/Intro.h"
#include "Interface/KeyMap.h"
#include "Interface/ServerFilter.h"
#include "Interface/Win3D.h"
#include "ListServer.h"
#include "LoginMgr.h"
#include "Main.h"
#include "PerfOptions.h"
#include "cmn/RenderMgr.h"
#include "cmn/Timing.h"
#include "network/ServerConnect.h"
#include "nn/NN_GeneralDialogs.h"
#include "nn/Player.h"

/*
 * LoginMgr.cpp
 *
 * CLoginMgr: the list server (gundll.dll through DALib's CGunWrapper), the
 * DirectPlay enumeration of the servers and the server lists, joining a
 * server, the login and the account's characters; and WaitForAnswer, the
 * wait for the server's answers.
 *
 * The servers come from three places: the list server's pages (Read), the
 * hosts that answer an enumeration (OnAddHost) and the addresses given on
 * the command line (AddServerAddress). A server that is known by its key and
 * id is enumerated to learn its ping and its state; at most five
 * enumerations are out at a time, an unanswered one is sent again up to five
 * times.
 */

bool useListServer = true;
bool enumerateLan = true;
int connectErrorCode = 0;

namespace
{
	// The connection errors HandleConnectError reports that WaitForAnswer
	// tells apart: DirectPlay's DPNERR_SESSIONFULL and DPNERR_INVALIDPASSWORD.
	const int CONNECT_SESSION_FULL = static_cast<int>(0x80158610);
	const int CONNECT_INVALID_PASSWORD = static_cast<int>(0x80158410);

	// The list server's messages: a page of the server list (the answer to
	// RequestList of SERVER_LIST_TYPE).
	const unsigned int GUN_SERVER_LIST_PAGE = 0x7204;
	const unsigned int SERVER_LIST_TYPE = 0x65;

	// The enumerations out at a time, the times an unanswered one is sent.
	const unsigned int MAX_ENUMERATIONS = 5;
	const unsigned int MAX_ENUMERATION_TRIES = 5;

	// A wait for an answer runs.
	bool waitingForAnswer = false;

	// When UpdateServerLists last told of a change.
	DWORD lastListChange = 0;

	// The field of the text up to the next ':' (cut off there); 'text' moves
	// past it. Null: there is no further ':'.
	char* NextField(char*& text)
	{
		char* end = strchr(text, ':');
		if (end == nullptr)
		{
			return nullptr;
		}
		*end = 0;
		char* field = text;
		text = end + 1;
		return field;
	}

	// The same server: by its key and id, or by its address and port.
	bool SameServer(const ServerInfo& a, const ServerInfo& b)
	{
		return (a.key.length() && a.key == b.key && a.id == b.id) ||
			(a.port && a.address == b.address && a.port == b.port);
	}

	// The address text as a number (INADDR_NONE: not an IPv4 address).
	unsigned int AddressToIP(const std::wstring& address)
	{
		char text[128];
		sprintf(text, "%S", address.c_str());
		return ntohl(inet_addr(text));
	}

	// A faction copied to the end of the list (the context).
	bool AddFaction(unsigned int id, const NewChar::Faction* faction, void* context)
	{
		static_cast<std::vector<NewChar::Faction>*>(context)->push_back(*faction);
		return true;
	}
}

int WaitForAnswer(bool* answered, float noticeTime, float timeout)
{
	waitingForAnswer = true;
	int result = ANSWER_RECEIVED;
	connectErrorCode = 0;
	const double start = Timing::read();

	// First a short wait behind a notice (single player: the whole wait).
	if (!SinglePlayer())
	{
		NN_GeneralDialogs_OpenBlocking();
	}
	while (!*answered && !serverConnectionLost && !connectErrorCode && g_pServer)
	{
		g_pServer->Update();
		if (Timing::read() - start > (SinglePlayer() ? timeout : noticeTime))
		{
			break;
		}
	}
	if (!SinglePlayer())
	{
		NN_GeneralDialogs_CloseBlocking();
	}

	// On line then behind a dialog the player can close ("taking longer than
	// expected"), the game alive.
	if (!SinglePlayer() && !*answered && !serverConnectionLost && !connectErrorCode)
	{
		NN_GeneralDialogs_OpenNetworkOperation(0x736);
		while (!*answered && !serverConnectionLost && !connectErrorCode)
		{
			int exitCode;
			if (!NN_GeneralDialogs_IsNetworkOperationOpen() || !Main_PumpMessages(&exitCode))
			{
				result = ANSWER_CANCELLED;
				break;
			}
			if (!g_pServer)
			{
				result = ANSWER_NONE;
				break;
			}
			g_pServer->Update();
			if (Timing::read() - start > timeout)
			{
				result = ANSWER_NONE;
				break;
			}
			Win3D_Update(Timing_GetDelta());
			if (RenderMgr_BeginScene())
			{
				Win3D_Draw();
				RenderMgr_EndScene();
				RenderMgr_SwapBuffers();
			}
		}
		NN_GeneralDialogs_CloseNetworkOperation();
	}

	if (serverConnectionLost)
	{
		result = ANSWER_NONE;
	}
	if (connectErrorCode)
	{
		if (connectErrorCode == CONNECT_INVALID_PASSWORD)
		{
			result = ANSWER_INVALID_PASSWORD;
		}
		else if (connectErrorCode == CONNECT_SESSION_FULL)
		{
			result = ANSWER_SESSION_FULL;
		}
		else
		{
			result = ANSWER_CONNECT_FAILED;
		}
	}
	else if (result == ANSWER_CANCELLED && !SinglePlayer() && !Intro_InServerSelect())
	{
		// Back to the intro's server page.
		ListServer_Disconnect();
		Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
		KeyMap_SendEvent(USER_EXIT_GAME, false);
	}
	waitingForAnswer = false;
	return result;
}

bool IsServerValid(const ServerInfo* server)
{
	return server->unknown28 && server->unknown98;
}

CLoginMgr::CLoginMgr()
{
	logins.Load();
}

CLoginMgr::~CLoginMgr()
{
	Reset();
}

void CLoginMgr::Reset()
{
	ResetServerLists();
	loginAnswered = false;
	charactersAnswered = false;
	characterAnswered = false;
	characterVerified = false;
}

bool CLoginMgr::SaveLogin()
{
	logins.Get(server.id);
	logins.current = server.id;
	logins.SetAccount(accountName);
	logins.SetTime(static_cast<int>(time(nullptr)));
	return logins.Save();
}

std::wstring CLoginMgr::GetAccountName()
{
	return accountName;
}

std::wstring CLoginMgr::GetPassword()
{
	return password;
}

bool CLoginMgr::HasLogin(const ServerInfo* info)
{
	return logins.Has(info->id);
}

int CLoginMgr::GetLoginTime(const ServerInfo* info)
{
	return logins.GetTime(info->id);
}

int CLoginMgr::JoinServer(bool logoutFirst)
{
	if (logoutFirst && connected)
	{
		Logout();
	}
	connected = false;

	// Single player the local server; on line the DirectPlay address of the
	// server, with its port or its ports.
	char address[1024];
	if (SinglePlayer())
	{
		GENERAL_NOTICE("Starting single player game.\n");
		SetLocalServer();
		strcpy(address, "localpass");
	}
	else
	{
		GENERAL_NOTICE(TEMPSTR("MP Connect: Server %S, IP %S\n", server.name.c_str(), server.address.c_str()));
		char* end = address + sprintf(address, "tcpip, %S:", server.address.c_str());
		if (server.port == 0)
		{
			for (size_t i = 0; i < server.ports.size(); i++)
			{
				if (i > 0)
				{
					*end++ = ',';
				}
				end += sprintf(end, "%u", static_cast<unsigned int>(server.ports[i]));
			}
		}
		else
		{
			sprintf(end, "%u", server.port);
		}
	}

	unsigned short* passwordText = nullptr;
	if (serverPassword.length())
	{
		passwordText = reinterpret_cast<unsigned short*>(serverPassword.data());
	}
	g_pServer->Connect(address, passwordText);
	return WaitForAnswer(&connected, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
}

void CLoginMgr::OnConnected(unsigned int client)
{
	clientID = client;
	connected = true;
}

bool CLoginMgr::SetServer(const ServerInfo* info)
{
	if (!IsServerValid(info))
	{
		return false;
	}
	server = *info;
	return true;
}

bool CLoginMgr::SetLocalServer()
{
	if (connected)
	{
		return false;
	}

	server.address = L"localpass";
	server.ip = 0xFFFFFFFF;
	server.unknown28 = 1;
	server.ping = 0;
	server.players = 0;
	server.maxPlayers = 1;
	server.unknown98 = 2;
	server.version = clientVersion;
	server.name = L"";
	server.description = L"";
	server.unknown74 = "";
	ResetServerLists();
	return true;
}

bool CLoginMgr::Logout()
{
	if (clientID)
	{
		g_pServer->DisConnect(clientID, static_cast<EFLConnection>(0));
		serverConnectionLost = false;
		serverConnected = false;
		connected = false;
		loginAnswered = false;
		charactersAnswered = false;
		characters.free();
		characterAnswered = false;
		characterVerified = false;
	}
	return true;
}

int CLoginMgr::Login()
{
	if (!connected)
	{
		return ANSWER_NONE;
	}

	// The account and the password are cut to 39 and 15 characters.
	SLoginInfo info = {};
	loginAnswered = false;
	info.unknownC0 = newPlayer;
	wcsncpy(reinterpret_cast<wchar_t*>(info.account), accountName.c_str(), 40);
	wcsncpy(reinterpret_cast<wchar_t*>(info.unknownA0), password.c_str(), 16);
	info.account[39] = 0;
	info.unknownA0[15] = 0;
	g_pServer->Login(info, clientID);

	int result = WaitForAnswer(&loginAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
	if (result != ANSWER_RECEIVED)
	{
		return result;
	}
	if (loginResponse != LOGIN_ACCEPTED)
	{
		return ANSWER_NONE;
	}

	// On line the login is stored; single player asks for the difficulty
	// (none with the -g switch).
	if (!SinglePlayer())
	{
		SaveLogin();
	}
	else if (g_pServer)
	{
		if (commandLineG)
		{
			g_pServer->ReqDifficultyScale(0.0f, clientID);
		}
		else
		{
			g_pServer->ReqDifficultyScale(PerfOptions::GetEnumOption(PerfOptions::DIFFICULTY_SCALE), clientID);
		}
	}
	return result;
}

void CLoginMgr::OnLoginResponse(unsigned int, FLPACKET_LOGINRESPONSE& info)
{
	loginResponse = info.unknown00;
	loginAnswered = true;
}

int CLoginMgr::RequestCharacters()
{
	if (g_pServer == nullptr)
	{
		return ANSWER_NONE;
	}

	charactersAnswered = false;
	characters.free();
	g_pServer->CharacterInfoReq(clientID, false);
	return WaitForAnswer(&charactersAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
}

int CLoginMgr::CreateNewCharacter(const SCreateCharacterInfo& info)
{
	if (g_pServer == nullptr)
	{
		return ANSWER_NONE;
	}

	charactersAnswered = false;
	characters.free();
	g_pServer->CreateNewCharacter(info, clientID);

	// An answer without characters: the list is asked for again.
	int result = WaitForAnswer(&charactersAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
	if (charactersAnswered && characters.get_head() == nullptr)
	{
		result = RequestCharacters();
		if (result == ANSWER_RECEIVED)
		{
			result = CREATE_NAME_TAKEN;
		}
	}
	return result;
}

int CLoginMgr::DestroyCharacter(const CHARACTER_ID& id)
{
	if (g_pServer == nullptr)
	{
		return ANSWER_NONE;
	}

	charactersAnswered = false;
	characters.free();
	g_pServer->DestroyCharacter(id, clientID);
	return WaitForAnswer(&charactersAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
}

void CLoginMgr::OnCharacterInfo(FLPACKET_CHARACTERINFO& info)
{
	charactersAnswered = true;

	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
	while (info.characters.traverse(node))
	{
		CCharacterSet::CharacterInfo* character = new CCharacterSet::CharacterInfo;
		*character = *node->data;
		characters.append(character);
	}

	failedSaves = info.unknown14;
}

CCharacterSet::CharacterInfo* CLoginMgr::GetCharacter(int index)
{
	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
	for (int i = 0; characters.traverse(node); i++)
	{
		if (i == index)
		{
			return node->data;
		}
	}
	return nullptr;
}

CCharacterSet::CharacterInfo* CLoginMgr::FindCharacter(const CHARACTER_ID& id)
{
	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
	while (characters.traverse(node))
	{
		if (node->data->id == id)
		{
			return node->data;
		}
	}
	return nullptr;
}

CCharacterSet::CharacterInfo* CLoginMgr::FindCharacter(const wchar_t* name)
{
	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
	while (characters.traverse(node))
	{
		if (wcscmp(reinterpret_cast<const wchar_t*>(node->data->name.c_str()), name) == 0)
		{
			return node->data;
		}
	}
	return nullptr;
}

CCharacterSet::CharacterInfo* CLoginMgr::GetNewGameCharacter()
{
	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
	while (characters.traverse(node))
	{
		if (node->data->unknown200)
		{
			return node->data;
		}
	}
	return nullptr;
}

CCharacterSet::CharacterInfo* CLoginMgr::GetAutosaveCharacter()
{
	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
	while (characters.traverse(node))
	{
		if (node->data->unknown201)
		{
			return node->data;
		}
	}
	return nullptr;
}

bool CLoginMgr::LoadNewCharacters()
{
	newCharacters.clear();
	NewChar::TheDB->enumerate_factions(AddFaction, &newCharacters);
	return true;
}

std::vector<NewChar::Faction>& CLoginMgr::GetNewCharacters()
{
	return newCharacters;
}

bool CLoginMgr::SelectNamedCharacter()
{
	// On line the first character of the name. In single player "AutoSave"
	// is the autosave; another name prefers a character that is not the
	// autosave.
	CCharacterSet::CharacterInfo* found = nullptr;
	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
	while (characters.traverse(node))
	{
		CCharacterSet::CharacterInfo* character = node->data;
		const wchar_t* name = reinterpret_cast<const wchar_t*>(character->name.c_str());
		if (!SinglePlayer())
		{
			if (_wcsicmp(name, characterName) == 0)
			{
				found = character;
				break;
			}
		}
		else if (_wcsicmp(characterName, L"AutoSave") == 0)
		{
			if (character->unknown201)
			{
				found = character;
				break;
			}
		}
		else if (_wcsicmp(name, characterName) == 0)
		{
			if (found == nullptr || (found->unknown201 && !character->unknown201))
			{
				found = character;
			}
		}
	}

	if (found)
	{
		return SelectCharacter(found);
	}
	return false;
}

bool CLoginMgr::SelectCharacter(const CHARACTER_ID& id)
{
	return SelectCharacter(FindCharacter(id));
}

bool CLoginMgr::SelectCharacter(CCharacterSet::CharacterInfo* character)
{
	if (character == nullptr)
	{
		return false;
	}

	characterAnswered = false;
	characterVerified = false;
	g_pServer->CharacterSelect(character->id, clientID);
	WaitForAnswer(&characterAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
	if (!characterVerified)
	{
		return false;
	}

	// The two costumes are handed over crosswise, as shipped (one of the
	// two pairs of names may be the wrong way round).
	Player_SetVoice(character->unknown26C);
	Player_SetHullStatus(character->unknown244);
	Player_SetShipArch(character->unknown230);
	Player_SetCollisionGroups(character->collisionGroups);
	Player_SetEquipment(character->equipment);
	Player_SetCash(character->unknown234, true);
	Player_SetBaseCostume(character->commCostume);
	Player_SetCommCostume(character->costume);
	if (!IsNullID(character->unknown264))
	{
		Player_SetSystem(0);
		Player_SetBase(character->unknown264);
	}
	else
	{
		Player_SetBase(0);
		Player_SetSystem(character->unknown260);
	}
	Player_SetLocation(character->unknown268);
	wcsncpy(reinterpret_cast<wchar_t*>(playerName), reinterpret_cast<const wchar_t*>(character->name.c_str()), 24);
	playerName[23] = 0;
	return true;
}

void CLoginMgr::OnCharacterSelectVerified(FLPACKET_CHARSELECTVERIFIED& info)
{
	characterAnswered = true;
	if (!info.accepted)
	{
		return;
	}
	characterVerified = true;
	Player_SetReputation(info.unknown00);
	if (!SinglePlayer())
	{
		Reputation::Vibe::SetClientID(info.unknown00, clientID);
	}
	gameTime = info.unknown08;
}

void CLoginMgr::SetCharacterName(const wchar_t* name)
{
	// The name is cut to the buffer's 23 characters.
	wcsncpy(characterName, name, 24);
	characterName[23] = 0;
}

void CLoginMgr::SetListServerHost(const char* host)
{
	listServerHost = host;
}

void CLoginMgr::SetListServerPort(unsigned long port)
{
	listServerPort = port;
}

bool CLoginMgr::OpenListServer()
{
	if (useListServer && listServer == nullptr)
	{
		GUID guid = DALib::APPLICATION_GUID;
		listServer = new CGunWrapper("..\\exe\\gundll.dll", guid, listServerHost.c_str(), listServerPort, nullptr);
		listPage = 0;
	}
	return true;
}

IGunConnection::ConnectStatus CLoginMgr::GetListServerStatus()
{
	if (listServer)
	{
		return listServer->GetStatus();
	}
	return IGunConnection::STATUS_LOST;
}

void CLoginMgr::CloseListServer()
{
	if (listServer)
	{
		delete listServer;
		listServer = nullptr;
	}
}

void CLoginMgr::ResetServerLists()
{
	CancelEnums();
	servers.clear();
	enumerations.clear();
	enumerationQueue.clear();
	enumerationCount = 0;

	for (ServerInfo& info : addressServers)
	{
		info.enumerating = false;
		enumerations.push_back(info);
	}
}

ServerInfo* CLoginMgr::FindServer(unsigned int id)
{
	for (ServerInfo& info : servers)
	{
		if (info.id == id)
		{
			return &info;
		}
	}
	return nullptr;
}

ServerInfo* CLoginMgr::FindServer(const std::string& key, unsigned int id)
{
	for (ServerInfo& info : servers)
	{
		if (info.key == key && info.id == id)
		{
			return &info;
		}
	}
	return nullptr;
}

void CLoginMgr::SetApplicationGUID(GUID& guid)
{
	SetGUID(guid);
}

void CLoginMgr::QueueEnumeration(const ServerInfo& info)
{
	ServerInfo* known = info.key.length() ? FindServer(info.key, info.id) : nullptr;
	if (known && !known->lan)
	{
		enumerations.push_back(info);
	}
}

void CLoginMgr::AddServer(const ServerInfo& info)
{
	if (!IsServerValid(&info))
	{
		return;
	}
	for (const ServerInfo& other : servers)
	{
		if (other.id == info.id && other.key == info.key)
		{
			return;
		}
	}
	servers.push_back(info);
	listsChanged = true;
}

void CLoginMgr::DropQueuedEnumeration(const ServerInfo* info)
{
	for (auto it = enumerationQueue.begin(); it != enumerationQueue.end(); ++it)
	{
		if (SameServer(*it, *info))
		{
			enumerationQueue.erase(it);
			return;
		}
	}
}

void CLoginMgr::EndEnumeration(const ServerInfo* info)
{
	for (auto it = enumerations.begin(); it != enumerations.end(); ++it)
	{
		if (it->enumerating && SameServer(*it, *info))
		{
			enumerations.erase(it);
			enumerationCount--;
			return;
		}
	}
}

HRESULT __stdcall CLoginMgr::Read(Gun2::GUNQueueMessage* message)
{
	const Gun2::GUNMessageData* reply = message->data;
	if (reply->type != GUN_SERVER_LIST_PAGE)
	{
		return S_OK;
	}

	Gun2::GUNServer** list = nullptr;
	unsigned int count = 0;
	if (reply->success)
	{
		list = reply->servers;
		count = reply->count;
	}

	// The next page is asked for while the pages have servers.
	if (count > 0)
	{
		listServer->GetBrowser()->RequestList(SERVER_LIST_TYPE, listPage++, nullptr, nullptr, nullptr);
	}
	else
	{
		listPage = 0;
	}

	for (unsigned int i = 0; i < count; i++)
	{
		const Gun2::GUNServer* entry = list[i];
		ServerInfo info;
		info.unknown28 = 1;
		info.ping = ServerInfo::PING_NOT_ASKED;
		info.players = 0;
		info.maxPlayers = 1;
		info.unknown98 = 2;
		info.name = reinterpret_cast<const wchar_t*>(entry->name);
		info.description = reinterpret_cast<const wchar_t*>(entry->description);
		info.version = _wtoi(reinterpret_cast<const wchar_t*>(entry->version));
		info.address = reinterpret_cast<const wchar_t*>(entry->address);
		info.ip = AddressToIP(info.address);

		// The data: "ports:max players:password:pvp:new players:key:id",
		// the ports comma-separated. An entry without all of them is not
		// added.
		char text[1024];
		wcstombs(text, reinterpret_cast<const wchar_t*>(entry->data), sizeof(text) - 1);
		text[sizeof(text) - 1] = 0;
		char* rest = text;
		char* ports = NextField(rest);
		if (ports == nullptr)
		{
			continue;
		}
		char* comma;
		while ((comma = strrchr(ports, ',')) != nullptr)
		{
			*comma = 0;
			info.ports.push_back(atoi(comma + 1));
		}
		info.ports.push_back(atoi(ports));

		const char* maxPlayers = NextField(rest);
		if (maxPlayers == nullptr)
		{
			continue;
		}
		info.maxPlayers = atoi(maxPlayers);

		const char* passwordFlag = NextField(rest);
		if (passwordFlag == nullptr)
		{
			continue;
		}
		info.password = atoi(passwordFlag) != 0;

		const char* flag96 = NextField(rest);
		if (flag96 == nullptr)
		{
			continue;
		}
		info.allowPvp = atoi(flag96) != 0;

		const char* flag95 = NextField(rest);
		if (flag95 == nullptr)
		{
			continue;
		}
		info.allowNewPlayers = atoi(flag95) != 0;

		const char* key = NextField(rest);
		if (key == nullptr)
		{
			continue;
		}
		info.key = key;
		info.id = LegacyAtoi(rest);
		if (info.id != 0xFFFFFFFF)
		{
			AddServer(info);
			QueueEnumeration(info);
		}
	}

	return S_OK;
}

bool CLoginMgr::RequestServerList()
{
	if (listServer && listServer->GetBrowser() && listServer->GetStatus() == IGunConnection::STATUS_CONNECTED)
	{
		listServerDown = false;
		if (listPage == 0)
		{
			listServer->GetBrowser()->RequestList(SERVER_LIST_TYPE, 0, nullptr, nullptr, nullptr);
			listPage++;
			return true;
		}
		return false;
	}

	listServerDown = true;
	return false;
}

void CLoginMgr::UpdateEnumerations()
{
	if (enumerateLan && !m_hEnumHosts)
	{
		EnumerateHosts();
	}

	const DWORD now = timeGetTime();

	// A server of the local network that has not answered for 5 seconds has
	// no ping; after 30 seconds it is dropped.
	for (auto it = servers.begin(); it != servers.end();)
	{
		const DWORD elapsed = now - it->enumTime;
		if (it->lan && elapsed > 5000)
		{
			it->ping = ServerInfo::PING_NO_ANSWER;
			listsChanged = true;
			if (elapsed > 30000)
			{
				it = servers.erase(it);
				continue;
			}
		}
		++it;
	}

	if (listPage)
	{
		return;
	}

	// An enumeration unanswered for a second is queued to be sent again, or
	// after five tries its server marked as not answering.
	for (auto it = enumerations.begin(); it != enumerations.end();)
	{
		if (!it->enumerating || now - it->enumTime < 1000)
		{
			++it;
			continue;
		}

		if (it->enumCount < MAX_ENUMERATION_TRIES)
		{
			it->enumerating = false;
			enumerationQueue.push_back(*it);
		}
		else
		{
			ServerInfo* known = it->key.length() ? FindServer(it->key, it->id) : nullptr;
			if (known)
			{
				known->ping = ServerInfo::PING_NO_ANSWER;
				listsChanged = true;
			}
		}
		it = enumerations.erase(it);
		enumerationCount--;
	}

	if (enumerationCount >= MAX_ENUMERATIONS)
	{
		return;
	}

	// Nothing under way: the queue is sent again.
	if (enumerations.empty() && !enumerationQueue.empty())
	{
		for (ServerInfo& queued : enumerationQueue)
		{
			queued.enumerating = false;
			enumerations.push_back(queued);
			ServerInfo* known = queued.key.length() ? FindServer(queued.key, queued.id) : nullptr;
			if (known)
			{
				known->ping = ServerInfo::PING_NOT_ASKED;
				listsChanged = true;
			}
		}
		enumerationQueue.clear();
	}

	for (ServerInfo& next : enumerations)
	{
		if (next.enumerating)
		{
			continue;
		}

		bool enumerated = false;
		for (unsigned long port : next.ports)
		{
			if (EnumerateHost(reinterpret_cast<const unsigned short*>(next.address.c_str()), port, 2, 0, 0))
			{
				enumerated = true;
			}
		}
		if (enumerated)
		{
			enumerationCount++;
			next.enumerating = true;
		}
		next.enumTime = timeGetTime();
		next.enumCount++;
		if (enumerationCount >= MAX_ENUMERATIONS)
		{
			return;
		}
	}
}

bool CLoginMgr::AddServerAddress(const char* address)
{
	if (!address)
	{
		return false;
	}

	// An address without a port adds nothing.
	std::string host = address;
	const size_t colon = host.rfind(':');
	if (colon != std::string::npos)
	{
		const int port = atoi(host.c_str() + colon + 1);
		host.resize(colon);

		wchar_t name[1024];
		mbstowcs(name, host.c_str(), 1023);
		name[1023] = 0;

		ServerInfo info;
		info.address = name;
		info.ip = ntohl(inet_addr(host.c_str()));
		info.ports.push_back(port);
		addressServers.push_back(info);
	}
	return true;
}

bool CLoginMgr::UpdateServerLists()
{
	if (listServer && listServer->GetConnection())
	{
		listServer->GetConnection()->DispatchQueue(this);
		listServer->Update();
	}
	DispatchMsgs(INFINITE);
	UpdateEnumerations();

	if (listsChanged && timeGetTime() - lastListChange >= 1000)
	{
		listsChanged = false;
		lastListChange = timeGetTime();
		return true;
	}
	return false;
}

void CLoginMgr::GetServerList(std::vector<ServerInfo*>& list, bool (*compare)(const ServerInfo* a, const ServerInfo* b),
	IServerFilter* filter)
{
	list.clear();
	list.reserve(servers.size());
	for (ServerInfo& info : servers)
	{
		if (!filter || filter->matches(&info))
		{
			list.push_back(&info);
		}
	}

	if (compare)
	{
		std::sort(list.begin(), list.end(), compare);
	}
}

void CLoginMgr::OnAddHost(DPNMSG_ENUM_HOSTS_RESPONSE* response)
{
	const DPN_APPLICATION_DESC* desc = response->pApplicationDescription;
	ServerInfo info;
	info.port = 0;
	info.unknown28 = 1;
	info.ping = response->dwRoundTripLatencyMS;
	info.players = desc->dwCurrentPlayers ? desc->dwCurrentPlayers - 1 : 0;
	info.maxPlayers = desc->dwMaxPlayers - 1;
	info.unknown98 = 2;
	info.enumTime = timeGetTime();
	info.version = 0;
	if (!response->pvUserContext)
	{
		info.lan = true;
	}
	info.name = reinterpret_cast<const wchar_t*>(desc->pwszSessionName);

	wchar_t hostname[1024];
	DWORD size = sizeof(hostname);
	DWORD type = DPNA_DATATYPE_STRING;
	response->pAddressSender->GetComponentByName(DPNA_KEY_HOSTNAME, hostname, &size, &type);
	info.address = hostname;
	info.ip = AddressToIP(info.address);

	// Liberty: an answer whose sender's address is no IPv4 address (an IPv6
	// host) is ignored; the shipped client went on with an address that is
	// not one.
	if (info.ip == INADDR_NONE)
	{
		return;
	}

	DWORD port = 0;
	size = sizeof(port);
	response->pAddressSender->GetComponentByName(DPNA_KEY_PORT, &port, &size, &type);
	info.port = port;
	info.password = (desc->dwFlags & DPNSESSION_REQUIREPASSWORD) != 0;

	// The game's answer: "pvp:new players:version:id:key:" (narrow), then
	// the description (wide). An answer without all of them is ignored.
	char* data = static_cast<char*>(response->pvResponseData);
	if (data)
	{
		const char* flag96 = NextField(data);
		if (flag96 == nullptr)
		{
			return;
		}
		info.allowPvp = atoi(flag96) != 0;

		const char* flag95 = NextField(data);
		if (flag95 == nullptr)
		{
			return;
		}
		info.allowNewPlayers = atoi(flag95) != 0;

		const char* version = NextField(data);
		if (version == nullptr)
		{
			return;
		}
		info.version = atoi(version);

		const char* id = NextField(data);
		if (id == nullptr)
		{
			return;
		}
		info.id = LegacyAtoi(id);

		const char* key = NextField(data);
		if (key == nullptr)
		{
			return;
		}
		info.key = key;
		info.description = reinterpret_cast<const wchar_t*>(data);
	}

	if (info.id == 0xFFFFFFFF)
	{
		return;
	}

	EndEnumeration(&info);
	DropQueuedEnumeration(&info);

	ServerInfo* known = FindServer(info.key, info.id);
	if (known == nullptr)
	{
		AddServer(info);
		return;
	}

	known->allowPvp = info.allowPvp;
	known->allowNewPlayers = info.allowNewPlayers;
	known->password = info.password;
	known->description = info.description;
	known->name = info.name;
	known->players = info.players;
	known->maxPlayers = info.maxPlayers;
	known->answerCount++;
	known->ping = info.ping < known->ping ? info.ping : known->ping;
	known->unknown40 = 0;
	known->enumTime = info.enumTime;
	known->version = info.version;
	known->lan = info.lan;
	listsChanged = true;
	known->enumerating = false;
}
