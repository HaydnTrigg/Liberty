#include <Windows.h>
#include <DACOM.h>
#include "Thorn.h"

/*
 * DllMain.cpp
 *
 * Entry point for thorn.dll. The DLL hosts the script engine component
 * ("IScriptEngine") and the components its scripts are made of: the
 * parameter curves and the motion paths. This entry point registers them on
 * attach and unregisters them on detach.
 *
 * The shipped thorn.dll registered in this order and only closed its Lua
 * state on detach; the symmetric unregistration here follows the Liberty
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

		Register_ScriptEngine();
		Register_ParamCurve();
		Register_SplinePath();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_SplinePath();
		Shutdown_ParamCurve();
		Shutdown_ScriptEngine();
		break;
	}

	return TRUE;
}
