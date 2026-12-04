#include <Windows.h>
#include <DACOM.h>
#include "LuaProfile.h"

/*
 * DllMain.cpp
 *
 * Entry point for luaprofile.dll. The DLL hosts the LuaProfile DACOM
 * component, a profile parser that reads Lua scripts; this entry point
 * registers it on attach and unregisters it on detach.
 *
 * The shipped luaprofile.dll only registered on attach (it did no detach
 * cleanup); the symmetric Shutdown_LuaProfile() here follows the Liberty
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

		Register_LuaProfile();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_LuaProfile();
		break;
	}

	return TRUE;
}
