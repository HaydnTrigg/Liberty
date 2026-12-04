#pragma once

#ifndef SCANLIST_H
#define SCANLIST_H

#include <x86math/3dMath.h>

#include "BaseWatcher.h"
#include "Common.h"
#include "IObjRW.h"

/*
 * ScanList.h
 *
 * The objects a scanner sees (IObjInspect::get_scanlist): up to 256
 * watched objects. add_in_range adds the objects of a database (of the
 * object types given) within a range that the filter takes.
 */

struct IObjDB;

struct COMMON_DEC ScanList
{
	// Decides which objects add_in_range takes (CEScanner implements it).
	struct __declspec(novtable) Filter
	{
		virtual bool add_obj(IObjRW* obj) = 0;
	};

	ScanList();

	bool add(IObjRW* obj);
	int add_in_range(const Vector& position, float range, IObjDB* objects, unsigned int types, Filter* filter);
	void remove(IObjRW* obj);

	// Empties the list.
	void reset();

	Watcher<IObjRW> list[256];
	int count;
	int room;
};

#endif // SCANLIST_H
