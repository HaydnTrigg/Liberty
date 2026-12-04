#pragma once

#ifndef REMOTECLIENT_H
#define REMOTECLIENT_H

#include <vector>

/*
 * RemoteClient.h
 *
 * RemoteClient.dll, the server's end of a multiplayer game: it hosts a
 * DirectPlay session (DALib's CDPServer) and presents every player that
 * connects to Server.dll as a client of the IClient interface
 * (<Server/IClient.h>); what the players send goes to the server object
 * Server.dll exports.
 *
 * Server.dll loads the DLL by the name in SStartupInfo::clientDll and takes
 * the interfaces from GetClientInterface() / GetChatClientInterface() (the
 * object is exported as "Client" as well). The other functions are for the
 * host program (FLServer): the description of the session, its ports, the
 * connection counters and the log.
 */

#ifndef REMOTECLIENT_DEC
#define REMOTECLIENT_DEC __declspec(dllimport)
#endif

struct ErrorCode;
class IClient;
struct IChatClient;

// The transport counters of one connection (GetClientStats).
struct client_stats_t
{
	unsigned char unknown00[0x60];
	float latency;				// the round trip in seconds (nothing fills it in)
	int bytes_sent;
	int bytes_received;
	int packets_sent;
	int packets_received;
	int throughput;				// bytes per second
};

extern "C"
{
	REMOTECLIENT_DEC IClient* GetClientInterface();
	REMOTECLIENT_DEC IChatClient* GetChatClientInterface();
}

// Where the library's messages go (startup and shutdown of the transport);
// a null function keeps the current one. Without one they go to the
// debugger.
REMOTECLIENT_DEC void SetServerLogFunction(int (__cdecl* log)(ErrorCode, const char*, ...));

// The session as the players see it. An empty password is none.
REMOTECLIENT_DEC void SetRemoteClientSessionName(const unsigned short* name);
REMOTECLIENT_DEC void SetRemoteClientPassword(const unsigned short* password);

// What a game that looks for servers gets back from this one: the text
// "pvp:new players:version:server id:signature:" with the numbers in decimal,
// followed by the description in UTF-16.
REMOTECLIENT_DEC void SetRemoteClientResponseData(bool allow_pvp, bool allow_new_players, int version, const unsigned short* description, unsigned int server_id, const char* server_sig);

// Appends the port of every address the session is hosted on.
REMOTECLIENT_DEC void GetRemoteClientPort(std::vector<unsigned long>& ports);

// Fills one entry per connected player, in the order of their client ids;
// *count and the result are the number of entries.
REMOTECLIENT_DEC int GetClientStats(client_stats_t* stats, int* count);
REMOTECLIENT_DEC int GetNumClients();

// Ends the connection of a player.
REMOTECLIENT_DEC void ForceClientLogout(unsigned int client);

#endif // REMOTECLIENT_H
