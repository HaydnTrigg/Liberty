#include "FLServer.h"

#include <shellapi.h>

/*
 * WinMain.cpp
 *
 * Entry point of the dedicated server (LibertyServer.exe), a console program;
 * see FLServer.h.
 */

// Marks this as a Liberty-built module.
extern "C" __declspec(dllexport) void Liberty() {}

int main()
{
	// Session names may be Unicode, so take the arguments in UTF-16.
	int argc = 0;
	wchar_t** argv = CommandLineToArgvW(GetCommandLineW(), &argc);

	FLServerApp app;
	const int result = app.Run(argc, argv);

	LocalFree(argv);
	return result;
}
