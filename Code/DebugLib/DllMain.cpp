#include <Windows.h>
#include <DACOM.h>
#include "DebugLib.h"
#include "DebugServer.h"
#include "DebugClient.h"
#include "GenericDebugMessage.h"
#include "HTTPServer.h"
#include "TimeRequestHandler.h"
#include "HTMLGenericTag.h"
#include "HTMLText.h"

/*
 * DllMain.cpp
 *
 * Entry point for debuglib.dll, Digital Anvil's remote debugging library.
 * The DLL hosts the DACOM components of a debug message server and client
 * (IDebug.h), of a small HTTP server (IHTTP.h) and of the HTML documents
 * such a server hands out (IHTML.h); this entry point starts Winsock up and
 * registers them on attach, and unregisters them on detach.
 *
 * As shipped, the components are only there when Winsock is: nothing is
 * registered when it does not start.
 *
 * The shipped debuglib.dll only registered on attach; the symmetric
 * Shutdown_ calls here follow the Liberty convention.
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

BOOL DACOM_API DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
{
	unused(lpvReserved);

	switch (fdwReason)
	{
	case DLL_PROCESS_ATTACH:
		{
			DisableThreadLibraryCalls(hinstDLL);

			WSADATA wsaData;
			int error = WSAStartup(MAKEWORD(1, 1), &wsaData);
			if (error != 0)
			{
				ReportSocketError(error);
				break;
			}

			GENERAL_TRACE_1(TEMPSTR("DebugLib: Socket Description \"%s\"\n", wsaData.szDescription));
			GENERAL_TRACE_1(TEMPSTR("DebugLib: Socket System Status \"%s\"\n", wsaData.szSystemStatus));

			Register_DebugServer();
			Register_DebugClient();
			Register_GenericDebugMessage();
			Register_HTTPServer();
			Register_TimeRequestHandler();
			Register_HTMLGenericTag();
			Register_HTMLText();
		}
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_HTMLText();
		Shutdown_HTMLGenericTag();
		Shutdown_TimeRequestHandler();
		Shutdown_HTTPServer();
		Shutdown_GenericDebugMessage();
		Shutdown_DebugClient();
		Shutdown_DebugServer();

		// As shipped, also when Winsock did not start.
		WSACleanup();
		break;
	}

	return TRUE;
}
