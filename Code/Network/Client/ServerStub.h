#pragma once

#ifndef SERVERSTUB_H
#define SERVERSTUB_H

#include <Server/IClient.h>
#include <Server/IServer.h>

/*
 * ServerStub.h
 *
 * The client half of the network transports: IServerImpl as the client's
 * stand-in for the server. FLServerStub.cpp puts every IServer call into a
 * packet and hands it to PushToServer; FLClientPacketHandler.cpp
 * (IServerImpl::HandlePacket) turns each packet that comes from the server
 * into the IClient call it stands for.
 *
 * RPCLocal.dll and RemoteServer.dll compile these files in. Each of them
 * defines what depends on the transport:
 *   - g_pClient / g_pChatClient, the client the handler calls;
 *   - the transport members of IServerImpl: Startup, Shutdown, Update,
 *     ElapseTime, SetActiveConnection, SwapConnections, Connect, DisConnect,
 *     OnConnect, PushToServer, DumpPacketStats (the DLL's own server class
 *     overrides them), and it sets IServerImpl::factory to the packet factory
 *     with all packet classes registered before the first call.
 *
 * The client is the only player the handler knows: it calls it with the
 * client id 1.
 */

extern IClient* g_pClient;
extern IChatClient* g_pChatClient;

#endif // SERVERSTUB_H
