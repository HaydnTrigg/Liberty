#include <windows.h>

#include <DACOM.h>

/*
 * DllMain.cpp
 *
 * Entry point for Server.dll. The DLL hosts no DACOM component; the server
 * object (IServer.cpp) is made by the static initialisers and started by its
 * host through IServer::Startup.
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

BOOL DACOM_API DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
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
