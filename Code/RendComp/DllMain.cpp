#include <Windows.h>
#include <DACOM.h>
#include "RendComp.h"

/*
 * DllMain.cpp
 *
 * Entry point for rendcomp.dll. The DLL hosts the RenderManager engine
 * component and the render components it drives (TriMesh, SphereMesh, VMesh,
 * with the VMeshLibrary and VMeshWire components registered alongside VMesh);
 * this entry point registers them on attach, in the order the shipped DLL
 * does, and unregisters them on detach.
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

		Register_RenderManager();
		Register_TriMesh();
		Register_SphereMesh();
		Register_VMesh();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_VMesh();
		Shutdown_SphereMesh();
		Shutdown_TriMesh();
		Shutdown_RenderManager();
		break;
	}

	return TRUE;
}
