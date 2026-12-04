#include <windows.h>

#include <DACOM/DACOM.h>

#include "network/ServerConnect.h"

/*
 * network/ServerConnect.cpp
 *
 * The server interface DLL: loaded by name, its GetServerInterface /
 * GetChatServerInterface asked for the two interfaces, unloaded again.
 * RPCLocal's IServerImpl::Startup loads Server.dll the same way and reports a
 * failure with the same text.
 */

namespace
{
	HMODULE serverDll = NULL;
	IServer* server = nullptr;
	IChatServer* chatServer = nullptr;

	typedef IServer* (*GetServerInterfaceFn)();
	typedef IChatServer* (*GetChatServerInterfaceFn)();
}

IServer* ServerConnect::Connect(const char* dll)
{
	serverDll = LoadLibraryA(dll);
	if (serverDll)
	{
		server = reinterpret_cast<GetServerInterfaceFn>(GetProcAddress(serverDll, "GetServerInterface"))();
		chatServer = reinterpret_cast<GetChatServerInterfaceFn>(GetProcAddress(serverDll, "GetChatServerInterface"))();
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Connect - failed to LoadLibrary(%s)\n",
			__FILE__, __LINE__, dll);
	}

	return server;
}

IServer* ServerConnect::GetServer()
{
	return server;
}

IChatServer* ServerConnect::GetChatServer()
{
	return chatServer;
}

void ServerConnect::Disconnect(IServer*)
{
	if (serverDll)
	{
		FreeLibrary(serverDll);
		serverDll = NULL;
		chatServer = nullptr;
		server = nullptr;
	}
}
