#include <Windows.h>
#include <DACOM.h>
#include "Deformable2.h"

/*
 * DllMain.cpp
 *
 * Entry point for deformable2.dll. The DLL hosts the Deformable engine
 * component (and the EyeMaterial component, which Deformable registers when
 * the engine initializes it); this entry point registers it on attach and
 * unregisters both on detach.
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

		Register_Deformable();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_Deformable();
		break;
	}

	return TRUE;
}
