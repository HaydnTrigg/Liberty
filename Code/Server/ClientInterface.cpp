#include <windows.h>

#include "ServerInternal.h"

/*
 * ClientInterface.cpp
 *
 * The client interface: the transport DLL the startup names (RPCLocal.dll in
 * single player, RemoteClient.dll on a multiplayer server), loaded at
 * Startup, its interfaces kept until Shutdown frees it.
 */

namespace
{
	HMODULE clientModule = nullptr;
	IClient* client = nullptr;
	IChatClient* chatClient = nullptr;
}

IClient* LoadClient(const char* dll)
{
	clientModule = LoadLibraryA(dll);
	if (clientModule != nullptr)
	{
		// (A DLL without the exports gives no interface; the original called
		// the missing function.)
		GetClientInterfaceProc getClient =
			reinterpret_cast<GetClientInterfaceProc>(GetProcAddress(clientModule, "GetClientInterface"));
		GetChatClientInterfaceProc getChatClient =
			reinterpret_cast<GetChatClientInterfaceProc>(GetProcAddress(clientModule, "GetChatClientInterface"));
		client = getClient != nullptr ? getClient() : nullptr;
		chatClient = getChatClient != nullptr ? getChatClient() : nullptr;
	}
	return client;
}

void FreeClient(IClient*)
{
	if (clientModule != nullptr)
	{
		FreeLibrary(clientModule);
		clientModule = nullptr;
		client = nullptr;
		chatClient = nullptr;
	}
}

IChatClient* GetChatClient()
{
	return chatClient;
}

IClient* GetClient()
{
	return client;
}
