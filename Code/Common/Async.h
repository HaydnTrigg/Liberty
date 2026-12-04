#pragma once

#ifndef ASYNC_H
#define ASYNC_H

#include <stddef.h>

#include "Common.h"

/*
 * Async.h
 *
 * The asynchronous work queue. This version runs every action at once, in
 * the caller's thread: AddWork runs the action, then deletes it (autoDelete)
 * or signals its event, which the caller may wait for with
 * SafeWaitForSingleObject. Startup / Shutdown count the users.
 */

namespace Async
{
	struct COMMON_DEC Action
	{
		Action(bool auto_delete = false) : autoDelete(auto_delete), event(nullptr)
		{
		}

		// The work.
		virtual void run() = 0;

		// Closes the event.
		virtual ~Action();

		static void* operator new(size_t size);
		static void operator delete(void* ptr);

		// const: Action has no assignment (none is exported).
		const bool autoDelete;		// AddWork deletes the action when it is done
		void* event;				// else AddWork creates an event and signals it when done
	};

	COMMON_DEC bool AddWork(Action* action);
	COMMON_DEC void DumpWorkQueue();
	COMMON_DEC void Shutdown();
	COMMON_DEC void Startup();
	COMMON_DEC int WorkQueueSize();
}

#endif // ASYNC_H
