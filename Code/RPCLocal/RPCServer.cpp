#include "RPCLocal.h"

#include <string.h>

#include <DACOM.h>

#include <Common/Common.h>
#include <Network/DAPacketFactory.h>

#include "PacketQueue.h"

/*
 * RPCServer.cpp
 *
 * The server of the local transport, as the game sees it: IServerImpl with the
 * members that depend on the transport. Every IServer call of the game becomes
 * a packet (FLServerStub.cpp of the client half) that PushToServer puts into
 * the queue of the server; Update executes the packets the server sent the
 * game and then lets the client object execute the game's.
 *
 * Startup loads Server.dll and starts the real server; the queues exist from
 * the game's first Connect to the Shutdown. The game shuts the server down and
 * unloads this DLL before it starts another game.
 *
 * Where this differs from the shipped DLL:
 *   - The shutdown resets the client object as well. The shipped one leaves
 *     the client, and the function the queues are made by, holding the
 *     destroyed queues, which a second start without unloading the DLL would
 *     use.
 *   - The calls that need Server.dll or the queues do nothing without them
 *     (Server.dll could not be loaded, Update before Connect ...); the shipped
 *     ones call through a null pointer. A packet that cannot be queued is
 *     released; the shipped code leaks it.
 */

IServerImpl Server;

// The real server, which the server half calls with what the game sends.
IServer* g_pServer = nullptr;
IChatServer* g_pChatServer = nullptr;

static HMODULE serverDll = nullptr;
static IServer* server = nullptr;			// Server.dll's, from the start of Startup
static CPacketQueue* queue = nullptr;

CPacketQueue* GetConnection()
{
	return queue;
}

// The module of this DLL.
static HMODULE ThisModule()
{
	HMODULE module = nullptr;
	GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, reinterpret_cast<LPCSTR>(&Server), &module);
	return module;
}

/*
 * Loads Server.dll and starts the server with the game's startup information,
 * but with this DLL as the client DLL: the server's client is Client, which
 * loads the game's client from the module the information names. The result
 * is the server's.
 */
bool IServerImpl::Startup(const SStartupInfo& info)
{
	strncpy(Client.clientDll, info.clientDll, sizeof(Client.clientDll) - 1);

	server = nullptr;

	serverDll = LoadLibraryA("server.dll");
	if (serverDll == nullptr)
	{
		GENERAL_ERROR(TEMPSTR("Connect - failed to LoadLibrary(%s)\n", "server.dll"));
		return false;
	}

	const GetServerInterfaceProc getServer = reinterpret_cast<GetServerInterfaceProc>(GetProcAddress(serverDll, "GetServerInterface"));
	const GetChatServerInterfaceProc getChatServer = reinterpret_cast<GetChatServerInterfaceProc>(GetProcAddress(serverDll, "GetChatServerInterface"));

	server = getServer != nullptr ? getServer() : nullptr;
	IChatServer* const chatServer = getChatServer != nullptr ? getChatServer() : nullptr;

	if (server == nullptr)
	{
		return false;
	}

	SStartupInfo local = info;
	GetModuleFileNameA(ThisModule(), local.clientDll, sizeof(local.clientDll));

	if (!server->Startup(local))
	{
		return false;
	}

	g_pServer = server;
	g_pChatServer = chatServer;

	factory = GetPacketFactory();
	RegisterClientPackets(factory);
	RegisterCommonPackets(factory);
	return true;
}

/*
 * Shuts the server down (it shuts its client down, Client, which shuts the
 * game's down), unloads Server.dll and destroys the queues with the packets
 * nobody took out and the packet factory.
 *
 * As shipped: before the game has connected there is nothing to shut down;
 * Server.dll stays loaded and running.
 */
void IServerImpl::Shutdown()
{
	if (queue == nullptr)
	{
		return;
	}

	if (server != nullptr)
	{
		server->Shutdown();
		server = nullptr;
	}

	g_pServer = nullptr;
	g_pChatServer = nullptr;

	if (serverDll != nullptr)
	{
		FreeLibrary(serverDll);
		serverDll = nullptr;
	}

	delete queue;
	queue = nullptr;

	if (factory != nullptr)
	{
		factory->Release();
		factory = nullptr;
	}

	Client.CloseConnection();
}

/*
 * Executes what the server has sent the game, then lets the server execute
 * what the game has sent it. The run permissions are the game's protocol for
 * a server that runs on a thread of its own; this one runs in between.
 */
int IServerImpl::Update()
{
	GiveServerRunPermission();

	while (queue != nullptr)
	{
		CDAPacket* const packet = queue->PopForClient();
		if (packet == nullptr)
		{
			break;
		}
		HandlePacket(packet);
	}

	WaitForClientRunPermission();

	Client.DispatchMsgs();
	return 1;
}

// The server's time runs with the game's.
void IServerImpl::ElapseTime(float seconds)
{
	if (server != nullptr)
	{
		server->ElapseTime(seconds);
	}
}

void IServerImpl::SetActiveConnection(EFLConnection)
{
}

bool IServerImpl::SwapConnections(EFLConnection, EFLConnection)
{
	return true;
}

/*
 * The first call makes the queues and connects the game; the client object
 * answers the connection when the server runs next (Update).
 *
 * As shipped: a Connect after DisConnect does not connect the game again.
 */
void IServerImpl::Connect(const char* address, unsigned short* password)
{
	if (queue == nullptr)
	{
		queue = new CPacketQueue;
		Client.connected = true;
	}

	if (server != nullptr)
	{
		server->Connect(address, password);
	}
}

// From now on the server executes nothing the game sends it.
void IServerImpl::DisConnect(unsigned int client, EFLConnection connection)
{
	if (server != nullptr)
	{
		server->DisConnect(client, connection);
	}

	Client.connected = false;
}

void IServerImpl::OnConnect(unsigned int)
{
}

// Takes the packet over.
void IServerImpl::PushToServer(CDAPacket* packet)
{
	if (packet == nullptr)
	{
		return;
	}

	if (queue != nullptr)
	{
		queue->PushToServer(packet);
	}
	else
	{
		packet->Release();
	}
}

void IServerImpl::DumpPacketStats(const char* file_name)
{
	GetPacketFactory()->DumpStats(file_name);
}

//--------------------------------------------------------------------------//
// Exports
//--------------------------------------------------------------------------//

// The game loads this DLL as its local server and asks for these.
extern "C" RPCLOCAL_DEC IServer* GetServerInterface()
{
	return &Server;
}

extern "C" RPCLOCAL_DEC IChatServer* GetChatServerInterface()
{
	return &Server;
}
