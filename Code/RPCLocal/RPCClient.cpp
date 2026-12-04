#include "RPCLocal.h"

#include <Network/DAPacketFactory.h>
#include <Network/FLPacketServer.h>

#include "PacketQueue.h"

/*
 * RPCClient.cpp
 *
 * The client of the local transport, as Server.dll sees it. Every IClient call
 * of the server becomes a packet (FLClientStub.cpp of the server half) that
 * SendPacket puts into the queue of the game, which executes it in
 * IServerImpl::Update. The other way round, DispatchMsgs executes the packets
 * the game put into the queue of the server; IServerImpl::Update calls it
 * after it has delivered the server's.
 *
 * There is one client, the game. Whatever client id the server passes, the
 * packets go to the game, and the game's packets reach the server with the
 * client id 1.
 */

LocalClient Client;

// The game's client, which the client half calls with what the server sends.
IClient* g_pClient = nullptr;
IChatClient* g_pChatClient = nullptr;

// Loads the game's client from the module the game named in its startup
// information (the game itself) and starts it. The result is the game
// client's.
bool LocalClient::Startup(unsigned int max_players, unsigned int port)
{
	client = nullptr;
	IChatClient* chatClient = nullptr;

	module = LoadLibraryA(clientDll);
	if (module != nullptr)
	{
		const GetClientInterfaceProc getClient = reinterpret_cast<GetClientInterfaceProc>(GetProcAddress(module, "GetClientInterface"));
		const GetChatClientInterfaceProc getChatClient = reinterpret_cast<GetChatClientInterfaceProc>(GetProcAddress(module, "GetChatClientInterface"));

		client = getClient != nullptr ? getClient() : nullptr;
		chatClient = getChatClient != nullptr ? getChatClient() : nullptr;
	}

	if (client == nullptr)
	{
		return false;
	}

	g_pClient = client;
	g_pChatClient = chatClient;

	if (!client->Startup(max_players, port))
	{
		return false;
	}

	factory = GetPacketFactory();
	RegisterServerPackets(factory);
	RegisterCommonPackets(factory);
	return true;
}

// The packet factory stays: the server releases it when it shuts down after
// the client.
void LocalClient::Shutdown()
{
	if (client != nullptr)
	{
		client->Shutdown();
		client = nullptr;
	}

	if (module != nullptr)
	{
		FreeLibrary(module);
		module = nullptr;
	}
}

/*
 * Once the game has connected, the first call answers the connection: the
 * game learns its client id (1) from FLPACKET_SERVER_CONNECTRESPONSE. From
 * then on every call executes what the game has sent the server.
 *
 * As shipped: what the server sends before the connection is answered is
 * dropped, and after a disconnection the game's packets stay in the queue
 * until the shutdown.
 */
int LocalClient::DispatchMsgs()
{
	if (!started)
	{
		if (!connected)
		{
			return 1;
		}

		queue = GetConnection();
		started = true;

		if (factory != nullptr)
		{
			if (CDAPConnectResponse* packet = NewPacket<CDAPConnectResponse>(factory, FLPACKET_SERVER_CONNECTRESPONSE))
			{
				packet->unknown20 = 1;
				SendPacket(1, packet);
			}
		}
	}

	if (connected)
	{
		while (queue != nullptr)
		{
			CDAPacket* const packet = queue->PopForServer();
			if (packet == nullptr)
			{
				break;
			}
			HandlePacket(1, packet);
		}
	}

	return 1;
}

/*
 * Takes the packet over. A packet sent before the connection is answered is
 * released unsent (the shipped code leaks it). A null packet is how Server.dll
 * throws a player out of a multiplayer game; the local game is never thrown
 * out, so it is ignored (the shipped code queues it, and the null ends the
 * delivery of that Update early).
 */
void LocalClient::SendPacket(unsigned int, CDAPacket* packet)
{
	if (packet == nullptr)
	{
		return;
	}

	if (queue != nullptr)
	{
		queue->PushToClient(packet);
	}
	else
	{
		packet->Release();
	}
}

/*
 * As shipped: the game is not told, and it cannot connect again (the queues
 * are made by the first Connect only), so the server hears nothing more from
 * it. The result is always false.
 */
bool LocalClient::CDPClientProxy__Disconnect(unsigned int)
{
	started = false;
	connected = false;
	return false;
}

// There is no connection that could be slow: nothing waits to be sent.
unsigned int LocalClient::CDPClientProxy__GetSendQSize(unsigned int)
{
	return 0;
}

unsigned int LocalClient::CDPClientProxy__GetSendQBytes(unsigned int)
{
	return 0;
}

double LocalClient::CDPClientProxy__GetLinkSaturation(unsigned int)
{
	return 0.0;
}

void LocalClient::CloseConnection()
{
	queue = nullptr;
	factory = nullptr;
	started = false;
	connected = false;
}

//--------------------------------------------------------------------------//
// Exports
//--------------------------------------------------------------------------//

// Server.dll loads this DLL as its client DLL and asks for these.
extern "C" RPCLOCAL_DEC IClient* GetClientInterface()
{
	return &Client;
}

extern "C" RPCLOCAL_DEC IChatClient* GetChatClientInterface()
{
	return &Client;
}
