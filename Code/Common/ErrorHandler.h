#pragma once

#ifndef ERRORHANDLER_H
#define ERRORHANDLER_H

#include <DACOM/DACOM.h>

#include "Common.h"

/*
 * ErrorHandler.h
 *
 * Common.dll's handler of DACOM's error reports: activate() hooks FDUMP,
 * counts warnings and errors, shows them through a message handler and
 * writes them to the logs listed in the [Error] block of an ini file
 * ("log = name[, kind[, level]]"). Logs have a kind (-1: all kinds) and a
 * level and can be switched on and off by kind.
 */

namespace ErrorHandler
{
	// 'handler' shows a message (text, caption, no icon); null keeps the
	// message box.
	COMMON_DEC void activate(const char* file_name, int (*handler)(const char*, const char*, bool));
	COMMON_DEC void deactivate();

	COMMON_DEC void* new_log(const char* name, int kind, int level, bool text, bool window);
	COMMON_DEC void log_enable(int kind);
	COMMON_DEC void log_disable(int kind);
	COMMON_DEC bool is_log_enabled(int kind);

	// A line for the logs of that kind (-1: all).
	COMMON_DEC void log_comment(int kind, const char* format, ...);

	// Reports the system's message for a Windows error code.
	COMMON_DEC void log_last_error(const char* file, int line, SeverityLevel severity, char* format, unsigned long error);
}

#endif // ERRORHANDLER_H
