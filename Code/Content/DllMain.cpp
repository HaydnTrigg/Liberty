#include <Windows.h>
#include <DACOM.h>

#include "ContentInternal.h"

/*
 * DllMain.cpp
 *
 * Entry point for Content.dll. The DLL hosts no DACOM component; Server.dll
 * reaches it through CreateInstance / DestroyInstance only. The entry point
 * turns off the thread notifications and keeps the module handle
 * (g_content_module: StoryLauncher finds the DLL's folder with it).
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
		g_content_module = hinstDLL;
		break;

	case DLL_PROCESS_DETACH:
		g_content_module = nullptr;
		break;
	}

	return TRUE;
}
