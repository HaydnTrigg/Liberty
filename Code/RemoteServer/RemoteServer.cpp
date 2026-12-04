#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <iterator>

#include <Common/Common.h>
#include <DALib/DPClient.h>
#include <Network/Client/ServerStub.h>
#include <Network/DAPacketFactory.h>

#include "ClientDll.h"

/*
 * RemoteServer.cpp
 *
 * remoteserver.dll: the server of a multiplayer game as the game client
 * sees it. GetServerInterface() hands Freelancer.exe an IServerImpl (the
 * client half of the network transports, <Network/Client/ServerStub.h>)
 * whose packets travel to the server over a DirectPlay connection (DALib's
 * CDPClient); what arrives from there is unpacked and handed to
 * IServerImpl::HandlePacket, which calls the client object Freelancer.exe
 * exports.
 *
 * The shipped DLL imports the exe's "Client" and "HandleConnectError" from
 * FreeLancer.exe. Liberty's exe has another name, so they are looked up in
 * the process's exe module instead.
 *
 * Where this differs from the shipped DLL:
 *   - Received packets that cannot be read are released (the shipped loop
 *     leaks them).
 *   - The calls that need the connection or the client DLL do nothing
 *     without them (before Startup, after Shutdown, or when the client DLL
 *     could not be loaded); the shipped ones call through a null or stale
 *     pointer.
 *   - A connect address shorter than its "tcpip, " prefix yields an empty
 *     host name; the shipped code reads past the end of it.
 */

// The connect address is "tcpip, <host>:<port>[,<port> ...]"; the ports are
// tried from the last to the first.
static const char ADDRESS_PREFIX[] = "tcpip, ";

// The largest packet that is sent; a bigger one is dropped (as shipped).
static const unsigned int MAX_PACKET_SIZE = 0x2800;

//--------------------------------------------------------------------------//
// The client in Freelancer.exe
//--------------------------------------------------------------------------//

// Freelancer.exe's client object, exported as "Client": its IClient and its
// IChatClient, in this order.
struct ExeClient : public IClient, public IChatClient
{
};

static ExeClient* const exeClient = reinterpret_cast<ExeClient*>(GetProcAddress(GetModuleHandleA(nullptr), "Client"));

IClient* g_pClient = exeClient;
IChatClient* g_pChatClient = exeClient;

// Tells the player why the connection to the server failed (Freelancer.exe).
static void HandleConnectError(long result)
{
	typedef void (*HandleConnectErrorProc)(long result);
	const HandleConnectErrorProc handle = reinterpret_cast<HandleConnectErrorProc>(GetProcAddress(GetModuleHandleA(nullptr), "HandleConnectError"));
	if (handle != nullptr)
	{
		handle(result);
	}
}

//--------------------------------------------------------------------------//
// The server
//--------------------------------------------------------------------------//

// IServerImpl over a DirectPlay connection.
class CRemoteServer : public IServerImpl
{
public:
	bool Startup(const SStartupInfo& info) override;
	void Shutdown() override;
	int Update() override;
	void ElapseTime(float seconds) override;
	void SetActiveConnection(EFLConnection connection) override;
	bool SwapConnections(EFLConnection a, EFLConnection b) override;
	void Connect(const char* address, unsigned short* password) override;
	void DisConnect(unsigned int client, EFLConnection connection) override;
	void PushToServer(CDAPacket* packet) override;

	// Unpacks what came from the server.
	void Receive(unsigned char* data, unsigned int size);

	// The connection to the server is gone (it dropped, or the game left):
	// tells the client DLL's client (client id 0).
	void Disconnected();

private:
	CDPClient* connection = nullptr;
	IClient* client = nullptr;				// of the client DLL
	int activeConnection = 0;
};

// The connection to the server.
class CRemoteConnection : public CDPClient
{
public:
	void OnReceive(unsigned char* data, unsigned long size) override;
	void OnConnect(long result) override;
	void OnDisconnect() override;
};

extern "C" REMOTESERVER_DEC CRemoteServer Server;

CRemoteServer Server;

void CRemoteConnection::OnReceive(unsigned char* data, unsigned long size)
{
	if (data != nullptr)
	{
		Server.Receive(data, size);
	}
}

void CRemoteConnection::OnConnect(long result)
{
	if (result != 0)
	{
		HandleConnectError(result);
	}
}

void CRemoteConnection::OnDisconnect()
{
	Server.Disconnected();
}

// Loads the client DLL, starts its client and creates the connection and the
// packet factory. As shipped, the result is the client's: a factory that
// cannot be had or filled does not make Startup fail.
bool CRemoteServer::Startup(const SStartupInfo& info)
{
	client = LoadClientDll(info.clientDll);
	if (client == nullptr)
	{
		return false;
	}

	const bool started = client->Startup(info.maxPlayers, info.port);
	connection = new CRemoteConnection;
	if (started)
	{
		factory = GetPacketFactory();
		if (factory != nullptr)
		{
			RegisterClientPackets(factory);
			RegisterCommonPackets(factory);
			RegisterServerPackets(factory);
		}
	}
	return started;
}

void CRemoteServer::Shutdown()
{
	if (client != nullptr)
	{
		client->Shutdown();
		client = nullptr;
	}

	delete connection;
	connection = nullptr;

	if (factory != nullptr)
	{
		factory->Release();
		factory = nullptr;
	}

	FreeClientDll();
}

// Lets the server thread run while the connection's events are dispatched.
int CRemoteServer::Update()
{
	GiveServerRunPermission();
	if (connection != nullptr)
	{
		connection->DispatchMsgs(100);
	}
	WaitForClientRunPermission();
	return 1;
}

void CRemoteServer::ElapseTime(float)
{
}

void CRemoteServer::SetActiveConnection(EFLConnection active)
{
	if (active < 2)
	{
		activeConnection = active;
	}
}

bool CRemoteServer::SwapConnections(EFLConnection, EFLConnection)
{
	return false;
}

// Adds a connect attempt per port of the address and starts the first.
void CRemoteServer::Connect(const char* address, unsigned short* password)
{
	if (connection == nullptr)
	{
		return;
	}

	GUID guid = DALib::APPLICATION_GUID;
	connection->SetGUID(guid);

	char* const copy = _strdup(address);
	char* const colon = strrchr(copy, ':');
	if (colon != nullptr)
	{
		*colon = 0;
		const char* const host = copy + (std::min)(strlen(ADDRESS_PREFIX), strlen(copy));
		char* const ports = colon + 1;

		wchar_t url[1024];
		for (char* next = strrchr(ports, ','); next != nullptr; next = strrchr(ports, ','))
		{
			*next++ = 0;
			swprintf(url, std::size(url), L"x-directplay:/hostname=%S;port=%d", host, static_cast<unsigned short>(atoi(next)));
			connection->AddConnectAttempt(AsU16(url), password);
		}
		swprintf(url, std::size(url), L"x-directplay:/hostname=%S;port=%d", host, static_cast<unsigned short>(atoi(ports)));
		connection->AddConnectAttempt(AsU16(url), password);
	}

	connection->ProcessConnectAttempt();
	free(copy);
}

void CRemoteServer::DisConnect(unsigned int, EFLConnection)
{
	Disconnected();
}

void CRemoteServer::Disconnected()
{
	if (client != nullptr)
	{
		client->CDPClientProxy__Disconnect(0);
	}
}

void CRemoteServer::PushToServer(CDAPacket* packet)
{
	unsigned char buffer[MAX_PACKET_SIZE];
	unsigned char* pos = buffer;
	unsigned int written;
	if (connection != nullptr && packet->Serialize(&pos, sizeof(buffer), &written) == PACKET_OK)
	{
		connection->Send(buffer, written);
	}
	packet->Release();
}

// A message holds packets one after the other, each behind its type word.
// As shipped, a packet that cannot be created or read is passed over by its
// type word only: the next type word is looked for right behind it.
void CRemoteServer::Receive(unsigned char* data, unsigned int size)
{
	unsigned char* pos = data;
	unsigned int left = size;
	while (left >= 2)
	{
		unsigned short header;
		memcpy(&header, pos, sizeof(header));
		pos += 2;
		left -= 2;

		CDAPacket* packet;
		if (factory == nullptr || factory->CreatePacket(header >> 8, header & 0xFF, &packet) != PACKET_OK)
		{
			continue;
		}

		unsigned int read;
		if (packet->UnSerialize(pos, left, &read) != PACKET_OK)
		{
			packet->Release();
			continue;
		}
		pos += read;
		left -= read;
		HandlePacket(packet);
	}
}

//--------------------------------------------------------------------------//
// IServerImpl's transport members do nothing here; CRemoteServer has the
// real ones.
//--------------------------------------------------------------------------//

bool IServerImpl::Startup(const SStartupInfo&)
{
	return false;
}

void IServerImpl::Shutdown()
{
}

int IServerImpl::Update()
{
	return 1;
}

void IServerImpl::ElapseTime(float)
{
}

void IServerImpl::SetActiveConnection(EFLConnection)
{
}

bool IServerImpl::SwapConnections(EFLConnection, EFLConnection)
{
	return true;
}

void IServerImpl::Connect(const char*, unsigned short*)
{
}

void IServerImpl::DisConnect(unsigned int, EFLConnection)
{
}

void IServerImpl::OnConnect(unsigned int)
{
}

void IServerImpl::PushToServer(CDAPacket*)
{
}

void IServerImpl::DumpPacketStats(const char* file_name)
{
	GetPacketFactory()->DumpStats(file_name);
}

//--------------------------------------------------------------------------//
// Exports
//--------------------------------------------------------------------------//

extern "C" REMOTESERVER_DEC IServer* GetServerInterface()
{
	return &Server;
}

extern "C" REMOTESERVER_DEC IChatServer* GetChatServerInterface()
{
	return &Server;
}
