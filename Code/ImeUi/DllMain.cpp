#include <Windows.h>

/*
 * DllMain.cpp
 *
 * Entry point for imeui.dll. The DLL exports the IME aware input boxes
 * (IMEFocus.h, InputBox.h) as C++ classes; nothing has to be set up or
 * registered when it loads.
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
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
