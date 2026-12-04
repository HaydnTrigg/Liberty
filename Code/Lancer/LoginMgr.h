#pragma once

#ifndef LANCER_LOGINMGR_H
#define LANCER_LOGINMGR_H

#include <string>
#include <vector>

#include <Common/MetaList.h>
#include <Common/NewChar.h>
#include <DALib/DPClient.h>
#include <DALib/GunWrapper.h>
#include <Server/FLNetTypes.h>

#include "network/LoginList.h"

/*
 * LoginMgr.h
 *
 * CLoginMgr (LoginMgr.cpp; the one object, loginMgr, is ListServer.cpp's):
 * the multiplayer side of the client - the list server (GUN: its pages of
 * servers arrive through IGUNQueueHandler::Read), the DirectPlay connection to
 * a server (CDPClient: the host enumerations, the connection), the server
 * lists, the login (account and password, the stored logins of
 * network/LoginList.cpp), the account's characters and what a new character
 * can be made from. The class name and its bases are the shipped ones.
 *
 * The waits for the server's answers go through WaitForAnswer, which keeps
 * the game alive (Main_PumpMessages) while a dialog is up on line.
 */

class IServerFilter;

// A server of the server lists: from the list server's pages (Read), from a
// host that answered an enumeration (OnAddHost) or given by its address on
// the command line (AddServerAddress).
struct ServerInfo
{
	// The ping's two values that are not a time.
	static constexpr unsigned int PING_NO_ANSWER = 0xFFFFFFFF;
	static constexpr unsigned int PING_NOT_ASKED = 0xFFFFFFFE;

	std::wstring address;				// the host name or IP text the enumerations go to
	unsigned int ip = 0xFFFFFFFF;		// the address as a number
	unsigned int port = 0;				// 0: the ports below
	std::vector<unsigned long> ports;
	int unknown28 = 0;					// (1 for every server made; IsServerValid tests it)
	unsigned int ping = PING_NOT_ASKED;	// milliseconds
	unsigned long enumTime = 0;			// timeGetTime of the last enumeration sent or answer received
	unsigned int enumCount = 0;			// the enumerations sent
	int answerCount = 0;				// the enumerations it answered
	bool unknown3C = false;
	bool enumerating = false;			// an enumeration is out
	bool lan = false;					// it answered the local network's enumeration
	int unknown40 = 0;
	std::wstring name;
	std::wstring description;
	std::string key;					// the list server's key (with id, what identifies the server)
	std::string unknown74;
	unsigned int players = 0;
	unsigned int maxPlayers = 0;
	unsigned int version = 0;
	unsigned int id = 0;				// the key of the stored logins
	bool password = false;				// the server asks for a password
	bool allowNewPlayers = true;		// the server makes new accounts (else "Account creation is disabled on this server.")
	bool allowPvp = true;				// player versus player (the skull mark)
	int unknown98 = 0;					// (2 for every server made; IsServerValid tests it)
};

// The server can be joined.
bool IsServerValid(const ServerInfo* server);

// Waits until *answered is set, updating the server: at first up to
// noticeTime seconds (single player: up to timeout); on line then behind a
// dialog, with the messages pumped and the windows drawn, up to timeout
// seconds in all. 1 answered; 0 the server gone or the time up; 2 the dialog
// closed or WM_QUIT (on line back to the intro); 4 / 5 / 6 the connection's
// error (HandleConnectError's code). The values are WaitResult's.
int WaitForAnswer(bool* answered, float noticeTime, float timeout);

// The waits for the server's answers (the login's steps, the ship's creation
// and launch): the notice, then the dialog.
inline constexpr float ANSWER_NOTICE_TIME = 5.0f;
inline constexpr float ANSWER_TIMEOUT = 60.0f;

// WaitForAnswer's results.
enum WaitResult : int
{
	ANSWER_NONE = 0,					// the server gone or the time up
	ANSWER_RECEIVED = 1,
	ANSWER_CANCELLED = 2,				// the dialog closed or WM_QUIT
	ANSWER_SESSION_FULL = 4,			// DirectPlay's DPNERR_SESSIONFULL
	ANSWER_CONNECT_FAILED = 5,			// another connection error
	ANSWER_INVALID_PASSWORD = 6,		// DirectPlay's DPNERR_INVALIDPASSWORD
};

// CLoginMgr::CreateNewCharacter's result when the server made no character
// (the list had to be asked for again): the name is taken. As shipped it is
// ANSWER_SESSION_FULL's value.
enum
{
	CREATE_NAME_TAKEN = 4
};

// FLPACKET_LOGINRESPONSE's codes the client tells apart
// (CLoginMgr::loginResponse).
enum LoginResponse : unsigned char
{
	LOGIN_BANNED = 0,
	LOGIN_IN_USE = 1,
	LOGIN_NO_PLAYER = 2,				// single player: log in again as a new player
	LOGIN_ACCEPTED = 3,
	LOGIN_NONE = 5,						// no answer yet
	LOGIN_LOCKED = 7,					// the account is being edited by the server's administrator
};

class CLoginMgr : public Gun2::IGUNQueueHandler, public CDPClient
{
public:
	// No server yet, the single player account, the list server's default
	// address and port; the stored logins read.
	CLoginMgr();
	virtual ~CLoginMgr();

	// A page of the list server's server list: the next page asked for, its
	// servers added and their enumerations queued.
	HRESULT __stdcall Read(Gun2::GUNQueueMessage* message) override;

	// A host answered an enumeration: the server's record made from the
	// answer, the known server updated or a new one added.
	void OnAddHost(DPNMSG_ENUM_HOSTS_RESPONSE* response) override;

	// The server lists start over, the answers are forgotten (a page left with
	// cancel, the intro started, the shutdown).
	void Reset();

	// The account stored for the current server, with the time; the logins
	// saved.
	bool SaveLogin();
	std::wstring GetAccountName();
	std::wstring GetPassword();
	bool HasLogin(const ServerInfo* server);
	int GetLoginTime(const ServerInfo* server);

	// The server joined (a connected client logged out first when asked):
	// single player the local one, on line the server's address with its
	// password. WaitForAnswer's result (1: connected).
	int JoinServer(bool logoutFirst);

	// The server accepted the connection and gave the client its id.
	void OnConnected(unsigned int client);

	// The server to log in to; false for one that is not valid.
	bool SetServer(const ServerInfo* server);

	// (Single player) the server is the local one; false while connected.
	bool SetLocalServer();

	// The server told the client leaves; the login and the characters
	// forgotten.
	bool Logout();

	// The account logs in. WaitForAnswer's result, 0 when the server answered
	// but did not accept it (response 3).
	int Login();
	void OnLoginResponse(unsigned int client, FLPACKET_LOGINRESPONSE& info);

	// The account's characters asked for / one created / one deleted:
	// WaitForAnswer's results (CreateNewCharacter: CREATE_NAME_TAKEN when the
	// list had to be asked for again).
	int RequestCharacters();
	int CreateNewCharacter(const SCreateCharacterInfo& info);
	int DestroyCharacter(const CHARACTER_ID& id);
	void OnCharacterInfo(FLPACKET_CHARACTERINFO& info);

	CCharacterSet::CharacterInfo* GetCharacter(int index);
	CCharacterSet::CharacterInfo* FindCharacter(const CHARACTER_ID& id);
	CCharacterSet::CharacterInfo* FindCharacter(const wchar_t* name);		// nullptr: not in the list
	CCharacterSet::CharacterInfo* GetNewGameCharacter();		// the first one marked unknown200 (a new game's)
	CCharacterSet::CharacterInfo* GetAutosaveCharacter();		// the first one marked unknown201 (the autosave)

	int GetCharacterCount() const
	{
		return characters.count();
	}

	// What a new character can be made from: the new character database's
	// factions, in its order (filled before the characters are asked for).
	bool LoadNewCharacters();
	std::vector<NewChar::Faction>& GetNewCharacters();

	// The character called characterName plays (in single player "AutoSave"
	// is the autosave); false if there is none.
	bool SelectNamedCharacter();
	bool SelectCharacter(const CHARACTER_ID& id);
	// The server told which character plays; once it confirms, the player's
	// state is the character's. False without a character or a confirmation.
	bool SelectCharacter(CCharacterSet::CharacterInfo* character);
	// The last selection was answered with a refusal (not timed out).
	bool CharacterRefused() const
	{
		return characterAnswered && !characterVerified;
	}
	void OnCharacterSelectVerified(FLPACKET_CHARSELECTVERIFIED& info);
	void SetCharacterName(const wchar_t* name);

	void SetListServerHost(const char* host);
	void SetListServerPort(unsigned long port);
	bool OpenListServer();						// once; nothing without useListServer
	IGunConnection::ConnectStatus GetListServerStatus();
	void CloseListServer();

	// The host enumeration stopped, the lists emptied, the servers given by
	// their address queued for enumeration again.
	void ResetServerLists();

	ServerInfo* FindServer(unsigned int id);
	ServerInfo* FindServer(const std::string& key, unsigned int id);
	void SetApplicationGUID(GUID& guid);

	// The server list's first page asked for once the list server is
	// connected; false while it is not, or while a listing is under way.
	bool RequestServerList();

	// A server given by its address ("host:port"); false without an address.
	bool AddServerAddress(const char* address);

	// (Every frame of the server page) the list server's messages read, the
	// DirectPlay messages dispatched, the enumerations driven; true when the
	// lists have changed (at most once a second).
	bool UpdateServerLists();

	// The servers that pass the filter (NULL: all), sorted with the comparison
	// (NULL: as they are).
	void GetServerList(std::vector<ServerInfo*>& list, bool (*compare)(const ServerInfo* a, const ServerInfo* b),
		IServerFilter* filter);

	// The server logged in to.
	ServerInfo GetServer()
	{
		return server;
	}

	ServerInfo server;
	std::wstring serverPassword;				// IServer::Connect's password; none when empty
	std::vector<ServerInfo> servers;
	std::vector<ServerInfo> addressServers;		// given by their address (AddServerAddress)
	std::vector<ServerInfo> enumerations;		// the enumerations under way
	std::vector<ServerInfo> enumerationQueue;	// waiting to be sent again
	float unknown180 = 90.0f;
	bool connected = false;						// the server gave the client its id
	std::wstring accountName = L"SinglePlayer";
	std::wstring password;
	bool newPlayer = false;						// the login asks for a new player (single player's second try)
	float unknown1AC = 50000.0f;
	bool loginAnswered = false;
	unsigned char loginResponse = LOGIN_NONE;	// FLPACKET_LOGINRESPONSE's code (LoginResponse)
	OwnerList<CCharacterSet::CharacterInfo> characters;	// the account's characters
	unsigned int unknown1C8 = 0;
	unsigned int failedSaves = 0;				// the saves that failed since the last character list (FLPACKET_CHARACTERINFO's unknown14)
	float unknown1D0 = 3000.0f;
	bool charactersAnswered = false;
	std::vector<NewChar::Faction> newCharacters;
	wchar_t characterName[24] = {};				// the character to start on (the login settings, SetCharacterName)
	float unknown218 = 3000.0f;
	bool characterAnswered = false;				// the server answered the character selection
	bool characterVerified = false;				// and accepted it
	std::string listServerHost = "FLListServer2";
	unsigned long listServerPort = 28810;
	CGunWrapper* listServer = nullptr;
	bool listsChanged = false;
	int listPage = 0;							// the server list's next page (0: no listing under way)
	bool listServerDown = false;				// set when the server list was asked for while the list server was not connected (never read)
	LoginList logins;
	unsigned int enumerationCount = 0;			// the enumerations out (at most 5)

private:
	void QueueEnumeration(const ServerInfo& info);
	void AddServer(const ServerInfo& info);
	void DropQueuedEnumeration(const ServerInfo* server);
	void EndEnumeration(const ServerInfo* server);
	void UpdateEnumerations();
};

extern CLoginMgr loginMgr;

// OpenListServer opens the list server only while it is set (the intro sets
// it from the multiplayer choice).
extern bool useListServer;

// The servers of the local network are enumerated only while it is set.
extern bool enumerateLan;

// The connection's error code (HandleConnectError sets it, WaitForAnswer
// reads it).
extern int connectErrorCode;

// Exported: RemoteServer reports a failed connection through it.
extern "C" LANCER_DEC void HandleConnectError(int error);

#endif // LANCER_LOGINMGR_H
