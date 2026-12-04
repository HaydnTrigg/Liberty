#pragma once

#ifndef WATCHABLE_H
#define WATCHABLE_H

#include "Common.h"

/*
 * Watchable.h
 *
 * An object that BaseWatchers can watch (a weak pointer to it): it heads the
 * list of its watchers, and clears every one of them when it goes away
 * (unwatch, which answers how many there were). A copy is watched by the
 * watchers of the original (the head is copied); the list is changed through
 * const objects, hence mutable.
 */

struct BaseWatcher;

struct COMMON_DEC Watchable
{
	Watchable()
	{
		watchers = nullptr;
	}

	~Watchable()
	{
		unwatch();
	}

	unsigned int unwatch();

	mutable BaseWatcher* watchers;		// the newest watcher of this object
};

#endif // WATCHABLE_H
