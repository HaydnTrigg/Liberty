#include "FLServer.h"

#include <float.h>
#include <stdio.h>

/*
 * Support.cpp
 *
 * Version number, the message of the day and the floating point mode.
 */

//-----------------------------------------------------------------------------
// Version
//-----------------------------------------------------------------------------

static int s_version = 0;

void SetVersion(unsigned int major, unsigned int minor, unsigned int build)
{
	s_version = static_cast<int>((build & 0xFFFF) | ((((major & 0xFF) << 8) | (minor & 0xFF)) << 16));
}

int VersionPacked()
{
	return s_version;
}

int VersionMajor()
{
	return (s_version >> 24) & 0xFF;
}

int VersionMinor()
{
	return (s_version >> 16) & 0xFF;
}

int VersionBuild()
{
	return s_version & 0xFFFF;
}

//-----------------------------------------------------------------------------
// Message of the day
//-----------------------------------------------------------------------------

static std::wstring s_motd;

static const char* const MOTD_FILE = "motd.dat";
enum { MOTD_MAX_CHARS = 5120 };

void LoadMotd()
{
	char path[1024] = {};
	Players.MakeLocalUserPath(path, MOTD_FILE);

	FILE* file = fopen(path, "rb");
	if (file != nullptr)
	{
		static wchar_t buffer[MOTD_MAX_CHARS + 1];
		memset(buffer, 0, sizeof(buffer));
		fread(buffer, MOTD_MAX_CHARS * sizeof(wchar_t), 1, file);
		fclose(file);

		s_motd = buffer;
		Players.SetMOTD(s_motd);
	}
}

//-----------------------------------------------------------------------------
// Floating point
//-----------------------------------------------------------------------------

void ApplyFloatingPointMode(bool exceptions)
{
	if (exceptions)
	{
		// Unmask invalid-operation, divide-by-zero and overflow.
		_clearfp();
		const unsigned int control = _controlfp(0, 0);
		_control87(control & 0xFFFFFFE3, 0x8001F);
	}
	else
	{
#if defined(_M_IX86)
		// All exceptions masked, 53-bit precision, round to nearest.
		_control87(0x9001F, 0xFFFFF);
#else
		// The same without the x87's precision and infinity control, which
		// x64 does not have (the CRT asserts on them).
		_control87(_MCW_EM, _MCW_EM | _MCW_RC);
#endif
	}
}
