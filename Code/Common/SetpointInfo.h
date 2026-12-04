#pragma once

#ifndef SETPOINTINFO_H
#define SETPOINTINFO_H

#include "Common.h"
#include "Csys.h"
#include "SetpointProperties.h"

/*
 * SetpointInfo.h
 *
 * A setpoint of a room's set script: its name (malloc'ed), where it is and
 * the properties its name encodes. It is not copyable (it frees the name).
 */

struct COMMON_DEC SetpointInfo
{
	SetpointInfo();
	~SetpointInfo();

	void clear();
	void destroy();

	SetpointInfo(const SetpointInfo&) = delete;
	SetpointInfo& operator=(const SetpointInfo&) = delete;

	char* name;
	Csys csys;							// identity when cleared
	SetpointProperties properties;
};

#endif // SETPOINTINFO_H
