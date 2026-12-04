#include "FLServer.h"

#include <stdarg.h>
#include <stdio.h>

/*
 * ServerLog.cpp
 *
 * ServerLogf, the error handler the server installs both as DACOM's FDUMP and
 * as RemoteClient's log sink. Messages go to the console; warnings, errors
 * and chat lines are highlighted the way the original log window did.
 */

// Console colours. COLOR_DEFAULT leaves the console's own colour alone.
static const WORD COLOR_DEFAULT = 0;
static const WORD COLOR_WARNING = FOREGROUND_RED | FOREGROUND_GREEN | FOREGROUND_INTENSITY;
static const WORD COLOR_ERROR = FOREGROUND_RED | FOREGROUND_INTENSITY;
static const WORD COLOR_CHAT = FOREGROUND_GREEN | FOREGROUND_BLUE | FOREGROUND_INTENSITY;

// Errors and fatal errors are also appended to this file.
static const char* const ERROR_LOG_FILE = "c:\\fl-server-errors.log";

static HANDLE s_logMutex = CreateMutexA(nullptr, FALSE, nullptr);
static DA_ERROR_HANDLER s_previousHandler = nullptr;
static int s_errorLine = 1;

// From here on engine diagnostics go through ServerLogf.
void InstallServerLog()
{
	WaitForSingleObject(s_logMutex, INFINITE);
	s_previousHandler = FDUMP;
	FDUMP = ServerLogf;
	ReleaseMutex(s_logMutex);
}

void RemoveServerLog()
{
	WaitForSingleObject(s_logMutex, INFINITE);
	if (FDUMP == ServerLogf)
	{
		FDUMP = s_previousHandler;
	}
	ReleaseMutex(s_logMutex);
}

static void WriteConsoleLine(const char* text, size_t length, WORD color)
{
	HANDLE output = GetStdHandle(STD_OUTPUT_HANDLE);

	CONSOLE_SCREEN_BUFFER_INFO info;
	if (output != INVALID_HANDLE_VALUE && GetConsoleScreenBufferInfo(output, &info))
	{
		DWORD written = 0;
		if (color != COLOR_DEFAULT)
		{
			SetConsoleTextAttribute(output, color);
		}
		WriteConsoleA(output, text, static_cast<DWORD>(length), &written, nullptr);
		if (color != COLOR_DEFAULT)
		{
			SetConsoleTextAttribute(output, info.wAttributes);
		}
	}
	else
	{
		// Redirected to a file or pipe: plain text.
		fwrite(text, 1, length, stdout);
		fflush(stdout);
	}
}

/*
 * Shows a message when its severity is within the configured level and its
 * error kind is one the console listens to (fatal errors are always shown).
 * Errors additionally go to the error log file, and everything shown is
 * mirrored to the -l log file when one is open.
 */
int __cdecl ServerLogf(ErrorCode code, const char* format, ...)
{
	static char message[0x404];

	WaitForSingleObject(s_logMutex, INFINITE);

	const int severity = static_cast<int>(code.internal << (32 - ERR_SEV_BITS)) >> (32 - ERR_SEV_BITS);
	const int kind = static_cast<int>(code.internal) >> ERR_SEV_BITS;

	bool show = g_app != nullptr && severity <= g_app->m_settings.m_logLevel;
	if (show && severity != SEV_FATAL)
	{
		show = false;
		for (int listened : g_app->m_settings.m_logKinds)
		{
			if (listened == kind)
			{
				show = true;
				break;
			}
		}
	}

	if (!show)
	{
		ReleaseMutex(s_logMutex);
		return 0;
	}

	va_list arguments;
	va_start(arguments, format);
	_vsnprintf(message, 0x400, format, arguments);
	va_end(arguments);
	message[0x400] = 0;

	size_t length = strlen(message);
	if ((length == 0 || message[length - 1] != '\n') && length < 0x400)
	{
		message[length++] = '\n';
		message[length] = 0;
	}

	OutputDebugStringA(message);

	WORD color = COLOR_DEFAULT;
	if (severity == SEV_WARNING)
	{
		color = COLOR_WARNING;
	}
	if (severity <= SEV_ERROR)
	{
		color = COLOR_ERROR;
	}
	if (message[5] == '>')
	{
		// "name> text": a chat line
		color = COLOR_CHAT;
	}
	WriteConsoleLine(message, length, color);

	if (g_app->m_settings.m_logFileOpen)
	{
		g_app->m_settings.WriteLog(message, static_cast<int>(length));
	}

	ReleaseMutex(s_logMutex);

	if (severity <= SEV_ERROR)
	{
		FILE* file = fopen(ERROR_LOG_FILE, "a+");
		if (file != nullptr)
		{
			if (s_errorLine == 1)
			{
				fprintf(file, "****** New Log (Version %d.%d Build %d) ******\r\n", VersionMajor(), VersionMinor(), VersionBuild());
			}
			fprintf(file, "%6x: %s\r\n", s_errorLine++, message);
			fclose(file);
		}
	}

	return 0;
}
