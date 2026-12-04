#pragma once

#ifndef MPCRITSEC_H
#define MPCRITSEC_H

#include <windows.h>

#include "Common.h"

/*
 * MPCritSec.h
 *
 * A critical section that is used only in a multiplayer game: lock() does
 * nothing in single player. It is created on the first lock and deleted by
 * the destructor.
 */

struct COMMON_DEC MPCritSec
{
	MPCritSec();
	~MPCritSec();

	void lock();
	void unlock();

	CRITICAL_SECTION section;
	bool initialized;
};

#endif // MPCRITSEC_H
