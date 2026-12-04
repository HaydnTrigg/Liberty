#pragma once

#ifndef DALIB_INTERNAL_H
#define DALIB_INTERNAL_H

#include <windows.h>

#include "DALib.h"

/*
 * Internal.h
 *
 * What the units of DALib.dll share among themselves.
 */

// The module handle of DALib.dll (DllMain.cpp).
extern HINSTANCE g_hInstance;

// Reports a warning (DALIB_WARNING_...) to the application and returns its
// answer: whether to go on. A program that installed no CriticalWarningFn,
// like the dedicated server, is taken to go on. (The shipped code calls the
// handler without looking, which is a call through NULL there.)
inline bool ReportCriticalWarning(unsigned int id)
{
	return CriticalWarningFn != nullptr ? CriticalWarningFn(id, nullptr) : true;
}

#endif // DALIB_INTERNAL_H
