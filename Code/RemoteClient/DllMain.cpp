#include <Windows.h>
#include <DACOM.h>

/*
 * DllMain.cpp
 *
 * Entry point for RemoteClient.dll. The DLL hosts no DACOM component: its
 * client object is a global that Server.dll takes through
 * GetClientInterface(), so the entry point has nothing to set up.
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
