#include <Windows.h>
#include <DACOM.h>

#include <stdarg.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>

#include <algorithm>
#include <vector>

#include <DALib/DPClientProxy.h>
#include <DALib/DPServer.h>
#include <Network/DAPacketFactory.h>
#include <Network/FLPacketServer.h>
#include <Network/Server/IClientImpl.h>
#include <Server/Server.h>

#include "RemoteClient.h"

/*
 * RemoteClient.cpp
 *
 * The DirectPlay side of RemoteClient.dll: the client object the server talks
 * to (IClientImpl with the transport functions), the session host and one
 * client proxy per player.
 *
 * Out: the stubs of IClientImpl fill a packet and call SendPacket, which
 * writes it into a buffer and hands that to the player's proxy. In: the
 * proxy's OnReceive reads the type word, creates the packet, reads it and
 * gives it to IClientImpl::HandlePacket, which calls the server.
 *
 * Client ids are 1 - 128, the index of the player's proxy in the table plus
 * one; a proxy gets its id when DirectPlay reports the player connected and
 * gives it back when the proxy is destroyed. The names of the three classes
 * are ours.
 */

// The players a session can hold.
constexpr unsigned int MAX_CLIENTS = 128;

// A packet is written into a buffer on the stack; one that does not fit gets
// a buffer of this size from the heap.
constexpr unsigned int SEND_BUFFER_SIZE = 10240;
constexpr unsigned int LARGE_SEND_BUFFER_SIZE = 102400;

// The server's end of the connection to one player.
class CRemoteClientProxy : public CDPClientProxy
{
public:
	~CRemoteClientProxy() override;

	void OnReceive(unsigned char* data, unsigned long size) override;
	void OnConnect(long result) override;
	void OnDisconnect() override;

	unsigned int id = 0;		// the client id; 0 until the player has connected
};

// The session host: creates a proxy of ours for every player that connects.
class CRemoteServer : public CDPServer
{
public:
	CDPClientProxy* CreateClientProxy() override;
};

// The client object: IClientImpl over DirectPlay.
class RemoteClientImpl final : public IClientImpl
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

	// The proxy of a client id; null if there is none.
	CDPClientProxy* GetClient(unsigned int client) const;

	// Gives the proxy the first free client id; 0 if all are taken.
	unsigned int AddClient(CDPClientProxy* proxy);
	void RemoveClient(unsigned int client);

	// Asks DirectPlay to end the connection of the client (it is reported
	// gone later, through the proxy's OnDisconnect).
	void DisconnectClient(unsigned int client);

	// A player has connected: it learns its client id, then the server
	// learns of it.
	void OnConnect(unsigned int client);

	int GetClientStats(client_stats_t* stats, int* count) const;

	CRemoteServer* server = nullptr;
	CDPClientProxy* clients[MAX_CLIENTS] = {};
	int numClients = 0;
};

extern "C" REMOTECLIENT_DEC RemoteClientImpl Client;

RemoteClientImpl Client;

// The server the packets of the players go to (Server.dll's).
IServer* g_pServer = &Server;
IChatServer* g_pChatServer = &Server;

//----------------------------------------------------------------------------
// The log
//----------------------------------------------------------------------------

// Without a log function of the host the messages go to the debugger, one
// per line.
static int __cdecl DefaultServerLog(ErrorCode, const char* format, ...)
{
	char text[512];
	va_list args;

	va_start(args, format);
	vsnprintf(text, sizeof(text), format, args);
	va_end(args);

	const size_t length = strlen(text);

	if ((length == 0 || text[length - 1] != '\n') && length < sizeof(text) - 1)
	{
		text[length] = '\n';
		text[length + 1] = 0;
	}

	OutputDebugStringA(text);
	return 0;
}

static DA_ERROR_HANDLER ServerLog = DefaultServerLog;

void SetServerLogFunction(int (__cdecl* log)(ErrorCode, const char*, ...))
{
	if (log != nullptr)
	{
		ServerLog = log;
	}
}

//----------------------------------------------------------------------------
// CRemoteClientProxy, CRemoteServer
//----------------------------------------------------------------------------

CRemoteClientProxy::~CRemoteClientProxy()
{
	Client.RemoveClient(id);
}

/*
 * A message holds a packet behind its 16 bit type word, (direction << 8) |
 * message. A packet the factory does not know or that cannot be read ends the
 * connection.
 *
 * As shipped: the loop that would take further packets from the message does
 * not move past the packet it has read, so whatever follows the first packet
 * is read again from the start of that packet's data. The game's client sends
 * one packet per message.
 */
void CRemoteClientProxy::OnReceive(unsigned char* data, unsigned long size)
{
	if (data == nullptr)
	{
		return;
	}

	int left = static_cast<int>(size);

	while (left > 0)
	{
		// (The shipped code reads a type word from a last single byte, and
		// the packet behind it without a limit.)
		if (left < 2)
		{
			Disconnect();
			return;
		}

		unsigned short header;
		memcpy(&header, data, sizeof(header));
		data += sizeof(header);
		left -= sizeof(header);

		CDAPacket* packet = nullptr;
		unsigned int read = 0;

		Client.factory->CreatePacket(header >> 8, header & 0xFF, &packet);

		if (packet == nullptr || packet->UnSerialize(data, left, &read) != PACKET_OK)
		{
			// (The shipped code keeps a packet that could not be read.)
			if (packet != nullptr)
			{
				packet->Release();
			}
			Disconnect();
			return;
		}

		Client.HandlePacket(id, packet);
		left -= read;
	}
}

void CRemoteClientProxy::OnConnect(long)
{
	if (id == 0)
	{
		id = Client.AddClient(this);
	}

	Client.OnConnect(id);
}

void CRemoteClientProxy::OnDisconnect()
{
	Client.CDPClientProxy__Disconnect(id);
}

CDPClientProxy* CRemoteServer::CreateClientProxy()
{
	return new CRemoteClientProxy;
}

//----------------------------------------------------------------------------
// RemoteClientImpl
//----------------------------------------------------------------------------

CDPClientProxy* RemoteClientImpl::GetClient(unsigned int client) const
{
	if (client > 0 && client <= MAX_CLIENTS)
	{
		return clients[client - 1];
	}

	return nullptr;
}

unsigned int RemoteClientImpl::AddClient(CDPClientProxy* proxy)
{
	for (unsigned int i = 0; i < MAX_CLIENTS; i++)
	{
		if (clients[i] == nullptr)
		{
			clients[i] = proxy;
			return i + 1;
		}
	}

	return 0;
}

void RemoteClientImpl::RemoveClient(unsigned int client)
{
	if (client > 0 && client <= MAX_CLIENTS)
	{
		clients[client - 1] = nullptr;
	}
}

void RemoteClientImpl::DisconnectClient(unsigned int client)
{
	if (CDPClientProxy* proxy = GetClient(client))
	{
		proxy->Disconnect();
	}
}

void RemoteClientImpl::OnConnect(unsigned int client)
{
	numClients++;

	if (CDAPConnectResponse* packet = NewPacket<CDAPConnectResponse>(factory, FLPACKET_SERVER_CONNECTRESPONSE))
	{
		packet->unknown20 = client;
		SendPacket(client, packet);
	}

	g_pServer->OnConnect(client);
}

int RemoteClientImpl::GetClientStats(client_stats_t* stats, int* count) const
{
	int n = 0;

	for (CDPClientProxy* proxy : clients)
	{
		DPN_CONNECTION_INFO info;

		if (proxy != nullptr && proxy->GetConnectionStats(&info))
		{
			stats[n].packets_received = info.dwPacketsReceivedGuaranteed;
			stats[n].packets_sent = info.dwPacketsSentGuaranteed;
			stats[n].bytes_received = info.dwBytesReceivedGuaranteed;
			stats[n].bytes_sent = info.dwBytesSentGuaranteed;
			stats[n].throughput = info.dwThroughputBPS;
			n++;
		}
	}

	*count = n;
	return n;
}

// Takes the packet over. A null packet disconnects the client: that is how
// Server.dll throws a player out of a multiplayer game.
void RemoteClientImpl::SendPacket(unsigned int client, CDAPacket* packet)
{
	if (CDPClientProxy* proxy = GetClient(client))
	{
		if (packet == nullptr)
		{
			proxy->Disconnect();
			return;
		}

		unsigned char buffer[SEND_BUFFER_SIZE];
		unsigned char* pos = buffer;
		unsigned int size = 0;

		if (packet->Serialize(&pos, sizeof(buffer), &size) == PACKET_OK)
		{
			proxy->Send(buffer, size);
		}
		else
		{
			// As shipped: a packet that does not fit this buffer either is
			// dropped.
			std::vector<unsigned char> large(LARGE_SEND_BUFFER_SIZE);

			pos = large.data();
			if (packet->Serialize(&pos, LARGE_SEND_BUFFER_SIZE, &size) == PACKET_OK)
			{
				proxy->Send(large.data(), size);
			}
		}
	}

	// (The shipped code releases a null packet for a client it does not
	// know.)
	if (packet != nullptr)
	{
		packet->Release();
	}
}

/*
 * Hosts the session on 'port' (0: DirectPlay's default) for 'max_players'
 * players. The session name and the password are set to defaults here; the
 * host program sets its own afterwards.
 *
 * As shipped: whether hosting worked does not change the result, only the
 * registration of the packets does.
 */
bool RemoteClientImpl::Startup(unsigned int max_players, unsigned int port)
{
	numClients = 0;

	server = new CRemoteServer;
	server->BeginHosting(port);
	server->SetSessionName(AsU16(L"Freelancer Default Session Name"));
	server->SetPassword(AsU16(L""));
	server->SetMaxPlayers(max_players);

	factory = GetPacketFactory();

	const char* failure = nullptr;

	if (RegisterCommonPackets(factory) != PACKET_OK)
	{
		failure = "CStartup: failed to register common packets";
	}
	else if (RegisterServerPackets(factory) != PACKET_OK)
	{
		failure = "CStartup: failed to register server packets";
	}
	else if (RegisterClientPackets(factory) != PACKET_OK)
	{
		failure = "CStartup: failed to register client packets";
	}
	else
	{
		return true;
	}

	ServerLog(ErrorCode(ERR_GENERAL, SEV_TRACE_1), "%s", failure);
	ServerLog(ErrorCode(ERR_GENERAL, SEV_TRACE_1), "CStartup: Could not initialize server sockets.");
	return false;
}

// As shipped: the proxies that are left are not destroyed.
void RemoteClientImpl::Shutdown()
{
	ServerLog(ErrorCode(ERR_GENERAL, SEV_TRACE_1), "CShutdown: shutdown remoteclient transmit layer");

	if (factory != nullptr)
	{
		factory->Release();
		factory = nullptr;
	}

	delete server;
	server = nullptr;
}

int RemoteClientImpl::DispatchMsgs()
{
	server->DispatchMsgs();
	return 1;
}

/*
 * The client is gone, or the server wants it gone: the connection is ended
 * and the server forgets the client.
 *
 * As shipped: when the server calls this, DirectPlay reports the client gone
 * afterwards and the proxy calls it a second time, so that the count of
 * clients goes down twice and the server is told twice. The shipped function
 * returns an undefined value (its callers ignore it).
 */
bool RemoteClientImpl::CDPClientProxy__Disconnect(unsigned int client)
{
	numClients--;

	DisconnectClient(client);
	g_pServer->DisConnect(client, static_cast<EFLConnection>(0));
	RemoveClient(client);

	return true;
}

unsigned int RemoteClientImpl::CDPClientProxy__GetSendQSize(unsigned int client)
{
	CDPClientProxy* const proxy = GetClient(client);
	return proxy != nullptr ? proxy->GetSendQSize() : 0;
}

unsigned int RemoteClientImpl::CDPClientProxy__GetSendQBytes(unsigned int client)
{
	CDPClientProxy* const proxy = GetClient(client);
	return proxy != nullptr ? proxy->GetSendQBytes() : 0;
}

double RemoteClientImpl::CDPClientProxy__GetLinkSaturation(unsigned int client)
{
	CDPClientProxy* const proxy = GetClient(client);
	return proxy != nullptr ? proxy->GetLinkSaturation() : 0.0;
}

//----------------------------------------------------------------------------
// Exports
//----------------------------------------------------------------------------

IClient* GetClientInterface()
{
	return &Client;
}

IChatClient* GetChatClientInterface()
{
	return &Client;
}

int GetNumClients()
{
	return Client.numClients;
}

int GetClientStats(client_stats_t* stats, int* count)
{
	return Client.GetClientStats(stats, count);
}

void ForceClientLogout(unsigned int client)
{
	Client.DisconnectClient(client);
}

// The session functions do nothing before Startup (the shipped ones that
// reach the session without a test crash then).

void SetRemoteClientSessionName(const unsigned short* name)
{
	if (Client.server != nullptr)
	{
		Client.server->SetSessionName(name);
	}
}

void SetRemoteClientPassword(const unsigned short* password)
{
	if (Client.server != nullptr)
	{
		Client.server->SetPassword(password);
	}
}

void SetRemoteClientResponseData(bool allow_pvp, bool allow_new_players, int version, const unsigned short* description, unsigned int server_id, const char* server_sig)
{
	if (Client.server == nullptr)
	{
		return;
	}

	// The text, then the description in UTF-16 in place of its terminator.
	// (The shipped code copies both without a bound.)
	char buffer[DPSERVER_MAX_ENUM_RESPONSE];
	const int written = snprintf(buffer, sizeof(buffer), "%d:%d:%d:%d:%s:", allow_pvp, allow_new_players, version, static_cast<int>(server_id), server_sig);
	const size_t length = std::min<size_t>(written > 0 ? written : 0, sizeof(buffer) - sizeof(unsigned short));
	const size_t room = (sizeof(buffer) - length) / sizeof(unsigned short) - 1;
	const size_t characters = std::min<size_t>(wcslen(AsWide(description)), room);
	const unsigned short terminator = 0;

	memcpy(buffer + length, description, characters * sizeof(unsigned short));
	memcpy(buffer + length + characters * sizeof(unsigned short), &terminator, sizeof(terminator));

	Client.server->SetEnumResponse(buffer, static_cast<unsigned long>(length + (characters + 1) * sizeof(unsigned short)));
}

void GetRemoteClientPort(std::vector<unsigned long>& ports)
{
	if (Client.server != nullptr)
	{
		Client.server->GetPort(ports);
	}
}
