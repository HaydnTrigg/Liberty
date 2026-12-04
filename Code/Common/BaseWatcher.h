#pragma once

#ifndef BASEWATCHER_H
#define BASEWATCHER_H

#include "Common.h"
#include "Watchable.h"

/*
 * BaseWatcher.h
 *
 * A weak pointer to a Watchable: the watched object and the next watcher of
 * the same object (the object's list is singly linked from
 * Watchable::watchers; set_pointer unlinks a watcher from its old object and
 * links it in front of the new one's list). When the object goes away it
 * clears its watchers, so a watcher reads null from then on.
 *
 * Watcher<T> watches an object of type T: its Watchable part is found by the
 * conversion, so T is any class with a Watchable base (IObjRW, CSimple,
 * CLoot ...). A copy is a new watcher of the same object. It is a header
 * template; nothing of it is exported.
 */

struct COMMON_DEC BaseWatcher
{
	BaseWatcher()
	{
		watched = nullptr;
		next = nullptr;
	}

	~BaseWatcher()
	{
		set(nullptr);
	}

	void set(const Watchable* watchable)
	{
		if (watchable != watched)
		{
			set_pointer(watchable);
		}
	}

	void clear()
	{
		set(nullptr);
	}

protected:
	// Links this watcher into the list of 'watchable' (out of the old one's).
	void set_pointer(const Watchable* watchable);

public:
	const Watchable* watched;		// the watched object (null once it went away)
	BaseWatcher* next;				// the next watcher of the same object
};

template <class T>
struct Watcher : public BaseWatcher
{
	Watcher(T* object = nullptr)
	{
		set(object);
	}

	Watcher(const Watcher& other)
	{
		set(other.get());
	}

	Watcher& operator=(T* object)
	{
		set(object);
		return *this;
	}

	Watcher& operator=(const Watcher& other)
	{
		return *this = other.get();
	}

	void set(T* object)
	{
		BaseWatcher::set(object);
	}

	T* get() const
	{
		return static_cast<T*>(const_cast<Watchable*>(watched));
	}
};

#endif // BASEWATCHER_H
