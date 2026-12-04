#pragma once

#ifndef SERVER_H
#define SERVER_H

#include "IServer.h"

/*
 * Server.h
 *
 * Server.dll's globals: the server object and the hooks of the chat. The
 * classes Server.dll exports have headers of their own next to this one
 * (<Server/PlayerDB.h>, <Server/pub.h> ...); they all include this one for
 * SERVER_DEC.
 */

#ifndef SERVER_DEC
#define SERVER_DEC __declspec(dllimport)
#endif

// The server instance. Call its members qualified
// (Server.IServerImpl::Update()) to bind to the exports directly rather than
// through the vtable.
extern "C"
{
	SERVER_DEC extern IServerImpl Server;

	// The server's interfaces, for GetProcAddress (GetServerInterfaceProc,
	// GetChatServerInterfaceProc in <Server/IServer.h>).
	SERVER_DEC IServer* GetServerInterface();
	SERVER_DEC IChatServer* GetChatServerInterface();
}

// Hooks a host can set to see the chat: the text of a message (with the
// sender's name in front) and, for a private message between a player and
// the console, the player's client id; for system and local chat, the star
// system; for universe chat, the sender's client id.
SERVER_DEC extern void (*g_pPrivateChatHook)(unsigned short* text, int client);
SERVER_DEC extern void (*g_pSystemChatHook)(unsigned short* text, int system);
SERVER_DEC extern void (*g_pUniverseChatHook)(unsigned short* text, int client);

#endif // SERVER_H
