#include "BaseWatcher.h"
#include "Watchable.h"

/*
 * Watchable.cpp
 *
 * The out of line members of the weak pointers: Watchable::unwatch detaches
 * every watcher of an object, BaseWatcher::set_pointer moves a watcher from
 * the object it watches to another.
 */

// Returns how many watchers there were.
unsigned int Watchable::unwatch()
{
	unsigned int count = 0;
	BaseWatcher* watcher = watchers;
	while (watcher != nullptr)
	{
		BaseWatcher* const following = watcher->next;
		count++;
		watcher->watched = nullptr;
		watcher->next = nullptr;
		watcher = following;
	}
	watchers = nullptr;
	return count;
}

// The watcher is always in the list of the object it watches.
void BaseWatcher::set_pointer(const Watchable* watchable)
{
	if (watched != nullptr)
	{
		for (BaseWatcher** link = &watched->watchers; link != nullptr; link = &(*link)->next)
		{
			if (*link == this)
			{
				*link = next;
				next = nullptr;
				break;
			}
		}
	}
	if (watchable != nullptr)
	{
		next = watchable->watchers;
		watchable->watchers = this;
	}
	watched = watchable;
}
