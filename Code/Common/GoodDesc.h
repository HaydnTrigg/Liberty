#pragma once

#ifndef GOODDESC_H
#define GOODDESC_H

#include <stddef.h>

#include "Common.h"

/*
 * GoodDesc.h
 *
 * One good of a trade offer (GoodDescList): the good's id and how many. It
 * lives on Common.dll's heap (its own operator new / delete). operator= is
 * the implicit one.
 */

struct COMMON_DEC GoodDesc
{
	GoodDesc() : id(0), count(-1), unknown08(1.0f), unknown0C(1.0f)
	{
	}

	static void operator delete(void* ptr);
	static void* operator new(size_t size);

	unsigned int id;
	int count;
	float unknown08;
	float unknown0C;
};

#endif // GOODDESC_H
