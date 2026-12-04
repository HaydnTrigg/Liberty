#pragma once

#ifndef LANCER_NETWORK_SERVERCONNECT_H
#define LANCER_NETWORK_SERVERCONNECT_H

/*
 * network/ServerConnect.h
 *
 * The server interface DLL (network/ServerConnect.cpp): ListServer.cpp loads
 * the local server's DLL for a single player game and RemoteServer.dll for a
 * multiplayer one, and takes their IServer / IChatServer from here
 * (GetServerInterface / GetChatServerInterface). While connected, g_pServer
 * and g_pChatServer are what the client talks to.
 */

class IServer;
class IChatServer;

namespace ServerConnect
{
	// Loads the DLL and takes its interfaces; the server interface, NULL when
	// the DLL does not load.
	IServer* Connect(const char* dll);

	IServer* GetServer();
	IChatServer* GetChatServer();

	// Unloads the DLL (the argument is not used).
	void Disconnect(IServer* server);
}

// The server the client talks to (NULL: none). Defined by main.cpp.
extern IServer* g_pServer;
extern IChatServer* g_pChatServer;

#endif // LANCER_NETWORK_SERVERCONNECT_H
