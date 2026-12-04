#include <windows.h>

/*
 * WinMain.cpp
 *
 * Liberty's entry around the game's WinMain (main.cpp). The client is built
 * as a console program, so that FDUMP's reports go to the console: main()
 * makes the process DPI aware (the window's size is the display mode's, in
 * pixels) and calls WinMain with what the C runtime would have given it.
 */

// Liberty's marker: the module is a Liberty build.
extern "C" LANCER_DEC void Liberty()
{
}

namespace
{
	// The command line after the program's name (quoted or up to the first
	// blank), as the C runtime hands it to WinMain.
	char* SkipProgramName(char* line)
	{
		bool quoted = false;
		while (*line && (quoted || (*line != ' ' && *line != '\t')))
		{
			if (*line == '"')
			{
				quoted = !quoted;
			}
			line++;
		}
		while (*line == ' ' || *line == '\t')
		{
			line++;
		}
		return line;
	}
}

int main()
{
	SetProcessDPIAware();
	return WinMain(GetModuleHandleA(NULL), NULL, SkipProgramName(GetCommandLineA()), SW_SHOWDEFAULT);
}
