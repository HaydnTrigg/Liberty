#include <stdlib.h>
#include <string.h>

#include <map>
#include <memory>

#include "CacheString.h"
#include "Common.h"
#include "CommonInternal.h"
#include "ID_String.h"

/*
 * StringCache.cpp
 *
 * The string cache behind CacheString: one pool of 1.5 MB that is never
 * freed. Its first byte is the empty string every cleared CacheString points
 * at. Cached strings fill it from the bottom and are looked up without case,
 * so that equal names share one copy; unique ones get a copy of their own
 * from the top. A string that does not fit is reported and gets "".
 *
 * Also the out of line members of CacheString and ID_String.
 */

namespace
{
	char pool[0x180000];

	unsigned int pool_bottom = 1;					// the next cached string's place
	unsigned int pool_top = sizeof(pool);			// the end of the free part
	int cached_count = 1;							// "" counts
	int unique_count = 0;

	// The cached strings without case: each maps to its copy in the pool.
	struct StringLess
	{
		bool operator()(const char* a, const char* b) const
		{
			return _stricmp(a, b) < 0;
		}
	};

	using StringMap = std::map<const char*, char*, StringLess>;

	// Made with the first cached string; deleted by StringShutdown or at
	// exit.
	std::unique_ptr<StringMap> strings;

	bool fits(size_t length)
	{
		if (length + 1 > pool_top - pool_bottom)
		{
			COMMON_ERROR("StringCache overflow! (%d KB)", static_cast<int>(sizeof(pool) / 1024));
			return false;
		}
		return true;
	}
}

// The cached copy of a string ("" for a null or empty one); with 'unique' a
// copy of its own.
char* StringAlloc(const char* text, bool unique)
{
	if (text == nullptr || *text == '\0')
	{
		return pool;
	}

	const size_t length = strlen(text);
	if (unique)
	{
		if (!fits(length))
		{
			return pool;
		}
		pool_top -= static_cast<unsigned int>(length + 1);
		char* const copy = pool + pool_top;
		strcpy(copy, text);
		unique_count++;
		return copy;
	}

	if (strings == nullptr)
	{
		strings = std::make_unique<StringMap>();
	}
	const StringMap::iterator found = strings->find(text);
	if (found != strings->end())
	{
		return found->second;
	}

	if (!fits(length))
	{
		return pool;
	}
	char* const copy = pool + pool_bottom;
	strcpy(copy, text);
	(*strings)[copy] = copy;
	pool_bottom += static_cast<unsigned int>(length + 1);
	cached_count++;
	return copy;
}

// Forgets the cached strings (their copies stay in the pool).
void StringShutdown()
{
	strings.reset();
}

void CacheString::clear()
{
	value = pool;
}

void ID_String::clear()
{
	id = 0;
}

bool ID_String::IsEmpty() const
{
	return id == 0;
}

// "0x" and the id in hex, in one of four buffers used in turn.
const char* ID_String::get_string() const
{
	static char buffers[4][32];
	static int next = 0;
	char* const text = buffers[next++ & 3];
	text[0] = '0';
	text[1] = 'x';
	_itoa(static_cast<int>(id), text + 2, 16);
	return text;
}
