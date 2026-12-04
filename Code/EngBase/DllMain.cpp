#include <Windows.h>
#include <DACOM.h>
#include "EngBase.h"

/*
 * DllMain.cpp
 *
 * Entry point for engbase.dll. The DLL hosts four DACOM components: the
 * Engine and three that the engine aggregates when the [Engine] section of
 * the DACOM profile names them - Animation, ChannelArchetype (created by the
 * animation system, one per channel) and Hardpoint. This entry point
 * registers them on attach and unregisters them on detach.
 *
 * The shipped engbase.dll only registered on attach (it did no detach
 * cleanup); the symmetric Shutdown_*() calls here follow the Liberty
 * convention.
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

BOOL DACOM_API DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
{
	unused(lpvReserved);

	switch (fdwReason)
	{
	case DLL_PROCESS_ATTACH:
		DisableThreadLibraryCalls(hinstDLL);

		Register_Animation();
		Register_ChannelArchetype();
		Register_Hardpoint();
		Register_Engine();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_Engine();
		Shutdown_Hardpoint();
		Shutdown_ChannelArchetype();
		Shutdown_Animation();
		break;
	}

	return TRUE;
}
