#include <stdarg.h>
#include <stdio.h>
#include <string.h>

#include <Windows.h>

#include "Common.h"
#include "ErrorHandler.h"
#include "File.h"
#include "INI_Reader.h"
#include "TString.h"

/*
 * ErrorHandler.cpp
 *
 * Common.dll's error logs. activate() puts error_hook in DACOM's FDUMP: it
 * counts the warnings and errors and writes every report to the logs that
 * take it - those of the report's kind (or of every kind, -1) whose level is
 * at least the report's severity. A log writes to a file, or stands for the
 * text or the window output ("$Text" / "$Window"). Only logs that have an
 * output are kept; window logs go last, the others first.
 *
 * The message handler activate() is given is kept but never called by
 * Common.dll.
 */

namespace
{
	// One log: the reports of one kind (all with -1) up to a severity level.
	struct ErrorLog
	{
		ErrorLog(const char* name, int log_kind, unsigned int log_level, bool log_text, bool log_window)
		{
			open(name, log_kind, log_level, log_text, log_window);
		}

		~ErrorLog()
		{
			file.close();
		}

		void open(const char* name, int log_kind, unsigned int log_level, bool log_text, bool log_window)
		{
			kind = log_kind;
			level = log_level;
			text = log_text;
			window = log_window;
			file.close();

			if (name != nullptr)
			{
				if (*name == '$')
				{
					if (_stricmp(name, "$Text") == 0)
					{
						text = true;
					}
					else if (_stricmp(name, "$Window") == 0)
					{
						window = true;
					}
				}
				else if (*name != '\0' && file.set_name(name))
				{
					file.fp = fopen(file.name, "wb");
					if (file.fp != nullptr)
					{
						file.get_info();
					}
				}
			}
			update();
		}

		// Whether the log takes reports: enabled and with an output.
		bool update()
		{
			return active = enabled && (text || window || file.is_open());
		}

		// Writes a report, ended by a newline.
		void print(const char* report)
		{
			char line[0x200];
			const size_t length = strlen(report);
			if (length > 0 && report[length - 1] != '\n' && length + 1 < sizeof(line))
			{
				memcpy(line, report, length);
				line[length] = '\n';
				line[length + 1] = '\0';
				report = line;
			}
			if (file.is_open())
			{
				fwrite(report, 1, strlen(report), file.fp);
				fflush(file.fp);
			}
		}

		ErrorLog* next = nullptr;
		bool enabled = true;
		int kind = -1;					// the ErrorKind logged; -1 all
		unsigned int level = 100;		// the least important severity logged
		bool active = false;			// enabled and with an output
		bool text = false;
		bool window = false;
		File file;
	};

	// The logs in the order they get the reports.
	ErrorLog* logs_head = nullptr;
	ErrorLog* logs_tail = nullptr;

	int warning_count = 0;
	int error_count = 0;
	DA_ERROR_HANDLER old_handler = nullptr;

	// The default message handler: a message box with Abort / Retry / Ignore,
	// with the stop icon unless 'no_icon' is set.
	int message_box(const char* text, const char* caption, bool no_icon)
	{
		UINT type = MB_ABORTRETRYIGNORE;
		if (!no_icon)
		{
			type |= MB_ICONSTOP;
		}
		return MessageBoxA(nullptr, text, caption, type);
	}

	int (*message_handler)(const char*, const char*, bool) = message_box;

	// FDUMP while the logs are active.
	int __cdecl error_hook(ErrorCode code, const char* format, ...)
	{
		const unsigned int severity = code.severity;
		if (severity == SEV_WARNING)
		{
			warning_count++;
		}
		else if (severity == SEV_ERROR)
		{
			error_count++;
		}

		char text[0x400];
		for (ErrorLog* log = logs_head; log != nullptr; log = log->next)
		{
			if (!log->active || (log->kind != -1 && code.kind != log->kind) || severity > log->level)
			{
				continue;
			}

			va_list args;
			va_start(args, format);
			vsnprintf(text, sizeof(text), format, args);
			va_end(args);

			if (log->text && severity <= SEV_WARNING)
			{
				_strupr(text);
			}
			log->print(text);
		}
		return 0;
	}
}

// FDUMP goes through error_hook, the counters start again, and the logs of
// the file's [Error] block are made: "log = name[, kind[, level]]" (kind -1:
// all kinds; level 100 when not given).
void ErrorHandler::activate(const char* file_name, int (*handler)(const char*, const char*, bool))
{
	old_handler = FDUMP;
	FDUMP = error_hook;
	if (handler != nullptr)
	{
		message_handler = handler;
	}
	warning_count = 0;
	error_count = 0;

	INI_Reader ini;
	if (!ini.open(file_name, false))
	{
		return;
	}
	while (ini.read_header())
	{
		if (!ini.is_header("Error"))
		{
			continue;
		}
		while (ini.read_value())
		{
			if (ini.is_value("log"))
			{
				int kind = -1;
				int level = 100;
				TString<128> name(ini.get_value_string(0));
				if (!ini.is_value_empty(1))
				{
					kind = static_cast<int>(ini.get_value_float(1));
				}
				if (!ini.is_value_empty(2))
				{
					level = static_cast<int>(ini.get_value_float(2));
				}
				new_log(name, kind, level, false, false);
			}
		}
	}
}

// FDUMP back as it was, the logs closed.
void ErrorHandler::deactivate()
{
	FDUMP = old_handler;
	old_handler = nullptr;
	log_disable(0x52);

	ErrorLog* log = logs_head;
	while (log != nullptr)
	{
		ErrorLog* const next = log->next;
		delete log;
		log = next;
	}
	logs_head = nullptr;
	logs_tail = nullptr;
}

// A new log, kept only when it has an output (null otherwise); window logs go
// last, the others first.
void* ErrorHandler::new_log(const char* name, int kind, int level, bool text, bool window)
{
	ErrorLog* log = new ErrorLog(name, kind, level, text, window);
	if (!log->update())
	{
		delete log;
		return nullptr;
	}

	if (log->window)
	{
		if (logs_tail != nullptr)
		{
			logs_tail->next = log;
		}
		else
		{
			logs_head = log;
		}
		logs_tail = log;
	}
	else
	{
		log->next = logs_head;
		logs_head = log;
		if (logs_tail == nullptr)
		{
			logs_tail = log;
		}
	}
	return log;
}

void ErrorHandler::log_enable(int kind)
{
	for (ErrorLog* log = logs_head; log != nullptr; log = log->next)
	{
		if (kind == -1 || log->kind == kind)
		{
			log->enabled = true;
			log->update();
		}
	}
}

void ErrorHandler::log_disable(int kind)
{
	for (ErrorLog* log = logs_head; log != nullptr; log = log->next)
	{
		if (kind == -1 || log->kind == kind)
		{
			log->enabled = false;
			log->active = false;
		}
	}
}

// Whether the first log of that kind takes reports.
bool ErrorHandler::is_log_enabled(int kind)
{
	for (ErrorLog* log = logs_head; log != nullptr; log = log->next)
	{
		if (log->kind == kind)
		{
			return log->update();
		}
	}
	return false;
}

// A line for the logs of that kind (all with -1), formatted once.
void ErrorHandler::log_comment(int kind, const char* format, ...)
{
	char text[0x100];
	text[0] = '\0';
	for (ErrorLog* log = logs_head; log != nullptr; log = log->next)
	{
		if ((kind != -1 && log->kind != kind) || !log->update())
		{
			continue;
		}
		if (text[0] == '\0')
		{
			va_list args;
			va_start(args, format);
			vsnprintf(text, sizeof(text), format, args);
			va_end(args);
		}
		log->print(text);
	}
}

// Reports the system's message for a Windows error code: 'format' takes the
// file, the line and the message.
void ErrorHandler::log_last_error(const char* file, int line, SeverityLevel severity, char* format, unsigned long error)
{
	char* message = nullptr;
	FormatMessageA(FORMAT_MESSAGE_ALLOCATE_BUFFER | FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, nullptr,
		error, MAKELANGID(LANG_NEUTRAL, SUBLANG_DEFAULT), reinterpret_cast<char*>(&message), 0, nullptr);
	(*FDUMP)(ErrorCode(ERR_GENERAL, severity), format, file, line, message);
	LocalFree(message);
}
