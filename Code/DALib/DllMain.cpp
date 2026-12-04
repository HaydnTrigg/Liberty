#include <Windows.h>
#include <DACOM.h>
#include "Internal.h"

/*
 * DllMain.cpp
 *
 * Entry point for DALib.dll. The DLL hosts no DACOM component; the entry
 * point only remembers the module handle, which DALib::Startup() needs to
 * find DACOM.INI next to the DLL.
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

HINSTANCE g_hInstance = nullptr;

BOOL DACOM_API DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
{
	(void)lpvReserved;

	switch (fdwReason)
	{
	case DLL_PROCESS_ATTACH:
		g_hInstance = hinstDLL;
		DisableThreadLibraryCalls(hinstDLL);
		break;
	}

	return TRUE;
}
