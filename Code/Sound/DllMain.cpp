#include <Windows.h>
#include <DACOM.h>
#include "SoundCommon.h"
#include "SoundMan.h"
#include "SoundStreamer.h"

/*
 * DllMain.cpp
 *
 * Entry point for Sound.dll. The DLL hosts three DACOM components: the shared
 * audio engine (SoundCommon, ISoundCommon), the SoundManager (3D sound
 * effects) and the SoundStreamer (streamed music); this entry point registers
 * them on attach and unregisters them (in reverse order) on detach.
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

		Register_SoundCommon();
		Register_SoundManager();
		Register_SoundStreamer();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_SoundStreamer();
		Shutdown_SoundManager();
		Shutdown_SoundCommon();
		break;
	}

	return TRUE;
}
