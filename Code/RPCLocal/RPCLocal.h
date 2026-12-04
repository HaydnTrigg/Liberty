#pragma once

#ifndef RPCLOCAL_H
#define RPCLOCAL_H

#include <windows.h>

#include <Network/Client/ServerStub.h>
#include <Network/Server/IClientImpl.h>

/*
 * RPCLocal.h
 *
 * RPCLocal.dll is the transport of a single player game: the game and the
 * server (Server.dll) run in one process and talk through two packet queues
 * (PacketQueue.h). The packets are never written into a buffer; the objects
 * themselves travel.
 *
 * The game loads the DLL (local_server in the [Freelancer] section of its INI
 * file) and takes Server, the client half of the transports
 * (<Network/Client/ServerStub.h>), for its server. IServerImpl::Startup loads
 * Server.dll and starts it with this DLL as its client DLL, so that the server
 * takes Client, the server half (<Network/Server/IClientImpl.h>), for its
 * client; Client::Startup in turn loads the game's own client from the module
 * the game's startup information names. Both halves are compiled into this
 * DLL.
 *
 * What the sources of the DLL share. Everything is used from the game's
 * thread.
 */

#ifndef RPCLOCAL_DEC
#define RPCLOCAL_DEC __declspec(dllimport)
#endif

class CPacketQueue;

// The client object Server.dll talks to.
class LocalClient final : public IClientImpl
{
public:
	// IClient: the transport
	void SendPacket(unsigned int client, CDAPacket* packet) override;
	bool Startup(unsigned int max_players, unsigned int port) override;
	void Shutdown() override;
	int DispatchMsgs() override;
	bool CDPClientProxy__Disconnect(unsigned int client) override;
	unsigned int CDPClientProxy__GetSendQSize(unsigned int client) override;
	unsigned int CDPClientProxy__GetSendQBytes(unsigned int client) override;
	double CDPClientProxy__GetLinkSaturation(unsigned int client) override;

	// The server has shut down and destroyed the queues and the packet
	// factory: the client forgets them and the connection.
	void CloseConnection();

	char clientDll[MAX_PATH] = {};		// the game's module (SStartupInfo::clientDll of the game's Startup)
	bool connected = false;				// the game has connected and not disconnected since

private:
	HMODULE module = nullptr;			// the game's module, loaded by Startup
	IClient* client = nullptr;			// the game's client
	bool started = false;				// the connection has been answered
	CPacketQueue* queue = nullptr;		// the queues, taken when the connection is answered
};

// The objects the interface functions hand out; exported by these names as
// well.
extern "C" RPCLOCAL_DEC LocalClient Client;
extern "C" RPCLOCAL_DEC IServerImpl Server;

// The queues of the game's connection; null before the game has connected
// and after the shutdown (RPCServer.cpp).
CPacketQueue* GetConnection();

#endif // RPCLOCAL_H
