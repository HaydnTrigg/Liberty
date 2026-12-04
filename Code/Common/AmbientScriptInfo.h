#pragma once

#ifndef AMBIENTSCRIPTINFO_H
#define AMBIENTSCRIPTINFO_H

#include "Common.h"

/*
 * AmbientScriptInfo.h
 *
 * An ambient script of a room: the script's name (malloc'ed) between two
 * values. The destructor destroys; it is not copyable (it frees the name).
 */

class AmbientScriptInfo
{
public:
	COMMON_DEC AmbientScriptInfo();
	COMMON_DEC ~AmbientScriptInfo();
	AmbientScriptInfo(const AmbientScriptInfo&) = delete;
	AmbientScriptInfo& operator=(const AmbientScriptInfo&) = delete;

	COMMON_DEC void clear();
	COMMON_DEC void destroy();

	unsigned int type;					// 1 ambient, 2 traffic, 3 once
	char* name;							// the script
	unsigned int priority;				// the id of its performance slider setting (0: none)
};

#endif // AMBIENTSCRIPTINFO_H
