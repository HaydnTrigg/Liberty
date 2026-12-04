#include <Windows.h>

/*
 * DllMain.cpp
 *
 * Entry point for RPCLocal.dll. The DLL hosts no DACOM component: its server
 * and client objects (RPCServer.cpp, RPCClient.cpp) are globals that the game
 * and Server.dll take through the interface functions, so the entry point has
 * nothing to set up.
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
