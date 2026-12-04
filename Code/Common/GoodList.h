#pragma once

#ifndef GOODLIST_H
#define GOODLIST_H

#include "Common.h"

/*
 * GoodList.h
 *
 * The goods by archetype, id and nickname (the global good list; see
 * GoodInfoList.h for the object).
 */

struct GoodInfo;

namespace GoodList
{
	COMMON_DEC const GoodInfo* find_by_archetype(unsigned int id);
	COMMON_DEC const GoodInfo* find_by_id(unsigned int id);
	COMMON_DEC const GoodInfo* find_by_nickname(const char* name);
}

#endif // GOODLIST_H
