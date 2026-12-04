#include <Windows.h>
#include <DACOM.h>
#include "RenderPipeline.h"

/*
 * DllMain.cpp
 *
 * Entry point for RP9.dll. The DLL hosts the RenderPipeline9 DACOM
 * component (the Direct3D 9 render pipeline); this entry point registers it
 * on attach and unregisters it on detach.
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

		Register_RenderPipeline9();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_RenderPipeline9();
		break;
	}

	return TRUE;
}
