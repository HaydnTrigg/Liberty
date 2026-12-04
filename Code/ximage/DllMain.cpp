#include <Windows.h>
#include <DACOM.h>
#include "BigImage.h"

/*
 * DllMain.cpp
 *
 * Entry point for ximage.dll. The DLL hosts the BigImage DACOM component;
 * this entry point registers it on attach and unregisters it on detach.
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

		Register_BigImage();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_BigImage();
		break;
	}

	return TRUE;
}
