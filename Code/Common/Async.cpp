#include <stdlib.h>

#include <Windows.h>

#include "Async.h"
#include "Common.h"

/*
 * Async.cpp
 *
 * The asynchronous work queue. This version runs every action at once, in
 * the caller's thread: AddWork does the work, then deletes an auto-delete
 * action or signals the action's event (which the caller waits for with
 * SafeWaitForSingleObject).
 */

namespace
{
	// Startup / Shutdown count the users.
	int async_users = 0;
}

// Waits for the object while it dispatches the thread's messages;
// WAIT_TIMEOUT when WM_QUIT arrives.
unsigned long SafeWaitForSingleObject(void* handle, unsigned long milliseconds)
{
	DWORD result;
	do
	{
		MSG msg;
		while (PeekMessageA(&msg, nullptr, 0, 0, PM_REMOVE))
		{
			if (msg.message == WM_QUIT)
			{
				return WAIT_TIMEOUT;
			}
			DispatchMessageA(&msg);
		}
		result = MsgWaitForMultipleObjects(1, &handle, FALSE, milliseconds, QS_ALLINPUT);
	}
	while (result == WAIT_OBJECT_0 + 1);
	return result;
}

Async::Action::~Action()
{
	if (event != nullptr)
	{
		CloseHandle(event);
	}
}

void* Async::Action::operator new(size_t size)
{
	return malloc(size);
}

void Async::Action::operator delete(void* ptr)
{
	free(ptr);
}

bool Async::AddWork(Action* action)
{
	if (!action->autoDelete)
	{
		action->event = CreateEventA(nullptr, FALSE, FALSE, nullptr);
	}
	action->run();
	if (action->autoDelete)
	{
		delete action;
	}
	else
	{
		SetEvent(action->event);
	}
	return true;
}

void Async::Startup()
{
	async_users++;
}

void Async::Shutdown()
{
	async_users--;
}

// The queue is always empty.
void Async::DumpWorkQueue()
{
}

int Async::WorkQueueSize()
{
	return 0;
}
