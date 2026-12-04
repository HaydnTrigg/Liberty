#include "ClientDll.h"

#include <windows.h>

#include <Server/IClient.h>

/*
 * ClientDll.cpp
 *
 * Loading and unloading the client DLL.
 *
 * The shipped code also asks the DLL for its chat client, which nothing
 * uses, and calls both interface functions without testing whether the DLL
 * has them.
 */

static HMODULE clientDll = nullptr;

IClient* LoadClientDll(const char* name)
{
	clientDll = LoadLibraryA(name);
	if (clientDll == nullptr)
	{
		return nullptr;
	}

	const GetClientInterfaceProc getClient = reinterpret_cast<GetClientInterfaceProc>(GetProcAddress(clientDll, "GetClientInterface"));
	return getClient != nullptr ? getClient() : nullptr;
}

void FreeClientDll()
{
	if (clientDll != nullptr)
	{
		FreeLibrary(clientDll);
		clientDll = nullptr;
	}
}
