#include <Windows.h>

/*
 * DllMain.cpp
 *
 * Entry point for RemoteServer.dll. The DLL hosts no DACOM component; its
 * server object ("Server", RemoteServer.cpp) is constructed with the DLL and
 * handed out by GetServerInterface().
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
{
	(void)lpvReserved;

	switch (fdwReason)
	{
	case DLL_PROCESS_ATTACH:
		DisableThreadLibraryCalls(hinstDLL);
		break;
	}

	return TRUE;
}
